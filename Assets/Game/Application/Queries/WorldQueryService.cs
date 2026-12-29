using System;
using System.Collections.Generic;
using Nindoryu.Core.Common;
using Nindoryu.Core.GameTime;
using Nindoryu.Domain.Characters;
using Nindoryu.Domain.Clans;
using Nindoryu.Domain.Configs;
using Nindoryu.Domain.Diplomacy;
using Nindoryu.Domain.Events;
using Nindoryu.Domain.Missions;
using Nindoryu.Domain.NinjaArts;
using Nindoryu.Domain.Player;
using Nindoryu.Domain.Relationships;
using Nindoryu.Domain.Rogue;
using Nindoryu.Domain.Villages;
using Nindoryu.Domain.World;

namespace Nindoryu.Application.Queries
{
    /// <summary>
    /// 只读世界查询服务：统一向 Presentation/UI 与自动化测试返回与领域层解耦的快照 DTO，严禁泄露可变领域集合。
    /// </summary>
    public sealed class WorldQueryService
    {
        private readonly WorldState _world;
        private readonly GlobalBalanceConfig _balance;
        private readonly SkillCatalog _skills;
        private readonly MissionCatalog _missions;
        private readonly WorldEventCatalog _events;
        private readonly BloodlineCatalog _bloodlines;
        private readonly SummonCatalog _summons;

        public WorldQueryService(
            WorldState world,
            GlobalBalanceConfig balance,
            SkillCatalog skills,
            MissionCatalog missions,
            WorldEventCatalog events,
            BloodlineCatalog bloodlines = null,
            SummonCatalog summons = null)
        {
            _world = world ?? throw new ArgumentNullException(nameof(world));
            _balance = balance ?? throw new ArgumentNullException(nameof(balance));
            _skills = skills;
            _missions = missions;
            _events = events;
            _bloodlines = bloodlines;
            _summons = summons;
        }

        public CharacterSheetDto GetCharacterSheet(EntityId characterId)
        {
            if (!_world.Characters.TryGetValue(characterId, out CharacterRecord ch))
            {
                return null;
            }

            int ageYears = ComputeAgeYears(ch.BirthDay);
            LifeStage lifeStage = LifeStageRules.ResolveStage(ageYears);
            StatBonus bloodlineBonus = BloodlineSystem.GetActiveStatBonus(ch, _bloodlines);
            DerivedCombatStats derived = CharacterStatCalculator.Calculate(ch.Attributes, _balance, bloodlineBonus);
            double skillQuality = SkillLearningService.ComputeCharacterSkillQualityScore(ch, _skills, _balance);
            PowerEvaluation power = PowerRatingCalculator.Evaluate(ch, _balance, skillQuality);
            EntityId activeMissionId = _world.Index.GetActiveMissionForCharacter(ch.Id);
            EntityId spouseId = _world.Index.GetAliveSpouse(_world, ch.Id);
            IReadOnlyList<EntityId> childIdsRaw = _world.Index.GetChildren(ch.Id);
            List<EntityId> childIds = new List<EntityId>(childIdsRaw);

            CharacterBloodlineState blState = ch.Bloodline ?? new CharacterBloodlineState();
            BloodlineConfig blCfg = null;
            if (_bloodlines != null) _bloodlines.TryGet(blState.BloodlineId, out blCfg);

            List<PersonalityTrait> traits = new List<PersonalityTrait>(ch.Personality.Traits);
            traits.Sort();

            List<SkillEntryDto> skills = new List<SkillEntryDto>(ch.LearnedSkills.Count);
            for (int i = 0; i < ch.LearnedSkills.Count; i++)
            {
                CharacterSkillState st = ch.LearnedSkills[i];
                SkillConfig cfg = null;
                if (_skills != null) _skills.TryGet(st.SkillId, out cfg);
                skills.Add(new SkillEntryDto
                {
                    SkillId = st.SkillId,
                    Name = cfg != null ? cfg.Name : st.SkillId,
                    Description = cfg != null ? (cfg.Description ?? string.Empty) : string.Empty,
                    SkillType = cfg != null ? cfg.SkillType : SkillType.Ninjutsu,
                    Element = cfg != null ? cfg.Element : ChakraElement.None,
                    Rank = cfg != null ? cfg.Rank : SkillRank.E,
                    Level = st.Level,
                    Proficiency = st.Proficiency,
                    ChakraCost = cfg != null ? cfg.ChakraCost : 0,
                    Cooldown = cfg != null ? cfg.Cooldown : 0,
                    MinRange = cfg != null ? cfg.MinRange : 0,
                    MaxRange = cfg != null ? cfg.MaxRange : 1,
                    AreaShape = cfg != null ? cfg.AreaShape : AreaShape.Single
                });
            }
            skills.Sort((a, b) => string.CompareOrdinal(a.SkillId, b.SkillId));

            List<TrainingTaskDto> trainingQueue = new List<TrainingTaskDto>(ch.TrainingQueue.Count);
            for (int i = 0; i < ch.TrainingQueue.Count; i++)
            {
                TrainingTask t = ch.TrainingQueue[i];
                trainingQueue.Add(new TrainingTaskDto
                {
                    Type = t.Type,
                    Intensity = t.Intensity,
                    RemainingDays = t.RemainingDays,
                    MentorId = t.MentorId,
                    MentorName = ResolveCharacterName(t.MentorId),
                    TargetSkillId = t.TargetSkillId ?? string.Empty
                });
            }

            IReadOnlyList<RelationshipRecord> relRecords = _world.Index.GetCharacterRelationships(_world, ch.Id);
            List<RelationshipEntryDto> relationships = new List<RelationshipEntryDto>(relRecords.Count);
            for (int i = 0; i < relRecords.Count; i++)
            {
                RelationshipRecord r = relRecords[i];
                EntityId otherId = r.GetOther(ch.Id);
                relationships.Add(new RelationshipEntryDto
                {
                    OtherCharacterId = otherId,
                    OtherCharacterName = ResolveCharacterName(otherId),
                    Kind = r.Kind,
                    Affinity = r.Affinity,
                    IsMentor = r.MentorId.IsValid && r.MentorId == otherId,
                    IsStudent = r.MentorId.IsValid && r.MentorId == ch.Id,
                    LastInteractionDay = r.LastInteractionDay
                });
            }

            List<BiographyEntryDto> biography = new List<BiographyEntryDto>(ch.Biography.Count);
            for (int i = 0; i < ch.Biography.Count; i++)
            {
                BiographyEntry entry = ch.Biography[i];
                biography.Add(new BiographyEntryDto
                {
                    OccurredDay = entry.OccurredDay,
                    OccurredDate = new GameDate(entry.OccurredDay),
                    Category = entry.Category ?? string.Empty,
                    Summary = entry.Summary ?? string.Empty,
                    RelatedEntityId = entry.RelatedEntityId
                });
            }

            return new CharacterSheetDto
            {
                Id = ch.Id,
                Name = ch.Name,
                IsAlive = ch.IsAlive,
                AgeYears = ageYears,
                LifeStage = lifeStage,
                SocialRole = ch.SocialRole,
                NinjaRank = ch.NinjaRank,

                ClanId = ch.ClanId,
                ClanName = ResolveClanName(ch.ClanId),
                ClanRole = ch.ClanRole,
                ClanFaction = ch.ClanFaction,
                ClanLoyalty = ch.ClanLoyalty,
                VillageId = ch.VillageId,
                VillageName = ResolveVillageName(ch.VillageId),
                RegionId = ch.RegionId,
                RegionName = ResolveRegionName(ch.RegionId),
                OrganizationId = ch.OrganizationId,
                OrganizationName = ResolveOrganizationName(ch.OrganizationId),
                IsRogue = ch.IsRogue,
                Bounty = ch.Bounty,
                SummonContractId = ch.SummonContractId ?? string.Empty,
                SummonContractName = ResolveSummonName(ch.SummonContractId),

                Body = ch.Attributes.Body,
                Agility = ch.Attributes.Agility,
                Mind = ch.Attributes.Mind,
                Perception = ch.Attributes.Perception,
                ChakraPool = ch.Attributes.ChakraPool,
                ChakraControl = ch.Attributes.ChakraControl,
                AttributeSum = ch.Attributes.Sum,

                TalentAverageScore = ch.Talents.AverageScore,
                TalentGrade = ch.Talents.GetOverallGrade(_balance),
                PrimaryElement = ch.ChakraAffinities.PrimaryElement,
                BodyPotential = ch.Talents.BodyPotential,
                ChakraPotential = ch.Talents.ChakraPotential,
                NinjutsuPotential = ch.Talents.NinjutsuPotential,
                TaijutsuPotential = ch.Talents.TaijutsuPotential,
                GenjutsuPotential = ch.Talents.GenjutsuPotential,
                CombatPotential = ch.Talents.CombatPotential,

                BloodlineId = blState.BloodlineId ?? BloodlineCatalog.CommonBloodlineId,
                BloodlineName = blCfg != null ? blCfg.Name : (blState.BloodlineId ?? BloodlineCatalog.CommonBloodlineId),
                BloodlineTier = blCfg != null ? blCfg.Tier : BloodlineTier.Common,
                BloodlinePurity = blState.Purity,
                IsBloodlineAwakened = blState.IsAwakened,
                RecessiveBloodlineId = blState.RecessiveBloodlineId ?? string.Empty,

                FatherId = ch.FatherId,
                FatherName = ResolveCharacterName(ch.FatherId),
                MotherId = ch.MotherId,
                MotherName = ResolveCharacterName(ch.MotherId),
                SpouseId = spouseId,
                SpouseName = ResolveCharacterName(spouseId),
                Generation = ch.Generation,
                ChildrenIds = childIds.AsReadOnly(),
                DeathDay = ch.DeathDay,
                CauseOfDeath = ch.CauseOfDeath ?? string.Empty,

                MaxHp = derived.MaxHp,
                MaxChakra = derived.MaxChakra,
                ChakraRegenPerTurn = derived.ChakraRegenPerTurn,
                PhysicalAttack = derived.PhysicalAttack,
                NinjutsuAttack = derived.NinjutsuAttack,
                PhysicalDefense = derived.PhysicalDefense,
                NinjutsuDefense = derived.NinjutsuDefense,
                Accuracy = derived.Accuracy,
                Evasion = derived.Evasion,
                CritChance = derived.CritChance,
                ActionSpeed = derived.ActionSpeed,
                MoveRange = derived.MoveRange,

                PowerScore = power.Score,
                PowerRank = power.Rank,
                CombatExperience = ch.CombatExperience,
                Wealth = ch.Wealth,
                TrainingProgress = ch.TrainingProgress,

                Fatigue = ch.Condition.Fatigue,
                InjurySeverity = ch.Condition.InjurySeverity,
                InjuryLevel = ch.Condition.InjuryLevel,
                Morale = ch.Condition.Morale,
                CanTrain = ch.Condition.CanTrain(_balance),
                IsOnMission = activeMissionId.IsValid,
                ActiveMissionId = activeMissionId,

                Traits = traits.AsReadOnly(),
                Bravery = ch.Personality.Bravery,
                Ambition = ch.Personality.Ambition,
                Loyalty = ch.Personality.Loyalty,
                Sociability = ch.Personality.Sociability,

                Skills = skills.AsReadOnly(),
                TrainingQueue = trainingQueue.AsReadOnly(),
                Relationships = relationships.AsReadOnly(),
                Biography = biography.AsReadOnly()
            };
        }

        public ClanDashboardDto GetClanDashboard(EntityId clanId)
        {
            if (!_world.Clans.TryGetValue(clanId, out ClanRecord clan))
            {
                return null;
            }

            IReadOnlyList<EntityId> memberIds = _world.Index.GetClanMembers(clanId);
            List<CharacterBriefDto> members = new List<CharacterBriefDto>(memberIds.Count);
            int aliveCount = 0;
            int idleHealthyCount = 0;
            int elderCount = 0;
            int challengerCount = 0;
            double totalPower = 0.0;

            for (int i = 0; i < memberIds.Count; i++)
            {
                if (!_world.Characters.TryGetValue(memberIds[i], out CharacterRecord ch)) continue;

                int ageYears = ComputeAgeYears(ch.BirthDay);
                double skillQuality = SkillLearningService.ComputeCharacterSkillQualityScore(ch, _skills, _balance);
                PowerEvaluation power = PowerRatingCalculator.Evaluate(ch, _balance, skillQuality);
                EntityId activeMissionId = _world.Index.GetActiveMissionForCharacter(ch.Id);
                bool canTrain = ch.Condition.CanTrain(_balance);

                if (ch.IsAlive)
                {
                    aliveCount++;
                    totalPower += power.Score;
                    if (ch.ClanRole == ClanRole.Elder) elderCount++;
                    if (ch.ClanFaction == ClanFactionType.Challenger) challengerCount++;
                    if (!activeMissionId.IsValid && canTrain && ch.Condition.Fatigue < _balance.FatigueWarningThreshold)
                    {
                        idleHealthyCount++;
                    }
                }

                members.Add(new CharacterBriefDto
                {
                    Id = ch.Id,
                    Name = ch.Name,
                    AgeYears = ageYears,
                    LifeStage = LifeStageRules.ResolveStage(ageYears),
                    NinjaRank = ch.NinjaRank,
                    PowerRank = power.Rank,
                    PowerScore = power.Score,
                    Fatigue = ch.Condition.Fatigue,
                    InjurySeverity = ch.Condition.InjurySeverity,
                    InjuryLevel = ch.Condition.InjuryLevel,
                    IsAlive = ch.IsAlive,
                    IsOnMission = activeMissionId.IsValid,
                    ActiveMissionId = activeMissionId,
                    TrainingQueueCount = ch.TrainingQueue.Count,
                    CanTrain = canTrain,
                    ClanRole = ch.ClanRole,
                    ClanFaction = ch.ClanFaction,
                    ClanLoyalty = ch.ClanLoyalty
                });
            }

            int activeMissionCount = 0;
            int pendingBattleCount = 0;
            List<EntityId> missionIds = WorldState.SortedKeys(_world.Missions);
            for (int i = 0; i < missionIds.Count; i++)
            {
                MissionRecord m = _world.Missions[missionIds[i]];
                if (m.AssignedClanId != clanId) continue;
                if (m.Status == MissionStatus.InProgress) activeMissionCount++;
                else if (m.Status == MissionStatus.PendingBattle)
                {
                    activeMissionCount++;
                    pendingBattleCount++;
                }
            }

            return new ClanDashboardDto
            {
                ClanId = clan.Id,
                ClanName = clan.Name,
                VillageId = clan.VillageId,
                VillageName = ResolveVillageName(clan.VillageId),
                LeaderCharacterId = clan.LeaderCharacterId,
                LeaderName = ResolveCharacterName(clan.LeaderCharacterId),
                HeirCharacterId = clan.HeirCharacterId,
                HeirName = ResolveCharacterName(clan.HeirCharacterId),
                FounderBloodlineId = clan.FounderBloodlineId ?? BloodlineCatalog.CommonBloodlineId,
                FounderBloodlineName = ResolveBloodlineName(clan.FounderBloodlineId),
                SuccessionLaw = clan.SuccessionLaw,
                Stability = clan.Stability,
                ElderCount = elderCount,
                ChallengerCount = challengerCount,
                Wealth = clan.Wealth,
                Reputation = clan.Reputation,
                MemberCount = members.Count,
                AliveMemberCount = aliveCount,
                IdleHealthyMemberCount = idleHealthyCount,
                ActiveMissionCount = activeMissionCount,
                PendingBattleCount = pendingBattleCount,
                TotalPowerScore = totalPower,
                Members = members.AsReadOnly()
            };
        }

        public IReadOnlyList<MissionBoardItemDto> GetVillageMissionBoard(EntityId villageId, bool includeHistorical = false)
        {
            IReadOnlyList<EntityId> ids = _world.Index.GetVillageMissions(villageId);
            List<MissionBoardItemDto> result = new List<MissionBoardItemDto>(ids.Count);
            for (int i = 0; i < ids.Count; i++)
            {
                if (!_world.Missions.TryGetValue(ids[i], out MissionRecord m)) continue;
                if (!includeHistorical &&
                    (m.Status == MissionStatus.Completed || m.Status == MissionStatus.Failed || m.Status == MissionStatus.Expired))
                {
                    continue;
                }
                result.Add(MapMission(m));
            }
            return result.AsReadOnly();
        }

        public IReadOnlyList<MissionBoardItemDto> GetPendingBattleMissions()
        {
            List<EntityId> missionIds = WorldState.SortedKeys(_world.Missions);
            List<MissionBoardItemDto> result = new List<MissionBoardItemDto>();
            for (int i = 0; i < missionIds.Count; i++)
            {
                MissionRecord m = _world.Missions[missionIds[i]];
                if (m.Status == MissionStatus.PendingBattle)
                {
                    result.Add(MapMission(m));
                }
            }
            return result.AsReadOnly();
        }

        public IReadOnlyList<PendingWorldEventDto> GetUnresolvedEvents()
        {
            List<EntityId> eventIds = WorldState.SortedKeys(_world.ActiveEvents);
            List<PendingWorldEventDto> result = new List<PendingWorldEventDto>();
            for (int i = 0; i < eventIds.Count; i++)
            {
                ActiveWorldEventRecord ev = _world.ActiveEvents[eventIds[i]];
                if (ev.IsResolved) continue;

                string description = string.Empty;
                List<EventOptionDto> options = new List<EventOptionDto>();
                if (_events != null && _events.TryGet(ev.TemplateId, out WorldEventTemplateConfig tpl))
                {
                    description = tpl.Description;
                    for (int o = 0; o < tpl.Options.Count; o++)
                    {
                        EventOptionConfig opt = tpl.Options[o];
                        options.Add(new EventOptionDto
                        {
                            OptionId = opt.OptionId,
                            Label = opt.Label,
                            Description = opt.Description,
                            ClanWealthDelta = opt.ClanWealthDelta,
                            VillageTreasuryDelta = opt.VillageTreasuryDelta,
                            RegionSecurityDelta = opt.RegionSecurityDelta,
                            ClanReputationDelta = opt.ClanReputationDelta,
                            CharacterMoraleDelta = opt.CharacterMoraleDelta,
                            HasFollowUp = !string.IsNullOrEmpty(opt.FollowUpTemplateId),
                            FollowUpDelayDays = opt.FollowUpDelayDays
                        });
                    }
                }

                result.Add(new PendingWorldEventDto
                {
                    EventId = ev.Id,
                    TemplateId = ev.TemplateId,
                    Title = ev.Title,
                    Description = description,
                    TriggeredDay = ev.TriggeredDay,
                    TriggeredDate = new GameDate(ev.TriggeredDay),
                    RegionId = ev.RegionId,
                    RegionName = ResolveRegionName(ev.RegionId),
                    VillageId = ev.VillageId,
                    VillageName = ResolveVillageName(ev.VillageId),
                    ClanId = ev.ClanId,
                    ClanName = ResolveClanName(ev.ClanId),
                    CharacterId = ev.CharacterId,
                    CharacterName = ResolveCharacterName(ev.CharacterId),
                    Options = options.AsReadOnly()
                });
            }

            return result.AsReadOnly();
        }

        public IReadOnlyList<HistoryEntryDto> GetRecentHistory(int maxCount = 30)
        {
            if (maxCount <= 0 || _world.HistoryLog.Count == 0)
            {
                return Array.AsReadOnly(new HistoryEntryDto[0]);
            }

            int take = Math.Min(maxCount, _world.HistoryLog.Count);
            List<HistoryEntryDto> result = new List<HistoryEntryDto>(take);
            for (int i = _world.HistoryLog.Count - 1; i >= _world.HistoryLog.Count - take; i--)
            {
                HistoryRecord h = _world.HistoryLog[i];
                result.Add(new HistoryEntryDto
                {
                    Id = h.Id,
                    OccurredDay = h.OccurredDay,
                    OccurredDate = new GameDate(h.OccurredDay),
                    Category = h.Category ?? string.Empty,
                    Summary = h.Summary ?? string.Empty,
                    PrimaryEntityId = h.PrimaryEntityId,
                    SecondaryEntityId = h.SecondaryEntityId
                });
            }

            return result.AsReadOnly();
        }

        private MissionBoardItemDto MapMission(MissionRecord m)
        {
            int minSquad = 1;
            int maxSquad = 4;
            if (_missions != null && _missions.TryGet(m.TemplateId, out MissionTemplateConfig tpl))
            {
                minSquad = tpl.MinSquadSize;
                maxSquad = tpl.MaxSquadSize;
            }

            List<EntityId> squadIds = new List<EntityId>(m.AssignedCharacterIds);
            List<string> squadNames = new List<string>(squadIds.Count);
            for (int i = 0; i < squadIds.Count; i++)
            {
                squadNames.Add(ResolveCharacterName(squadIds[i]));
            }

            return new MissionBoardItemDto
            {
                MissionId = m.Id,
                TemplateId = m.TemplateId,
                Title = m.Title,
                Type = m.Type,
                Rank = m.Rank,
                Status = m.Status,
                ResolutionMode = m.ResolutionMode,
                IssuerVillageId = m.IssuerVillageId,
                IssuerVillageName = ResolveVillageName(m.IssuerVillageId),
                TargetRegionId = m.TargetRegionId,
                TargetRegionName = ResolveRegionName(m.TargetRegionId),
                AssignedClanId = m.AssignedClanId,
                AssignedClanName = ResolveClanName(m.AssignedClanId),
                AssignedCharacterIds = squadIds.AsReadOnly(),
                AssignedCharacterNames = squadNames.AsReadOnly(),
                MinSquadSize = minSquad,
                MaxSquadSize = maxSquad,
                PostedDay = m.PostedDay,
                ExpiryDay = m.ExpiryDay,
                StartDay = m.StartDay,
                RemainingDays = m.RemainingDays,
                RequiresBattle = m.RequiresBattle,
                EnemyCount = m.EnemyCount,
                EnemyBaseAttribute = m.EnemyBaseAttribute,
                WealthReward = m.WealthReward,
                ReputationReward = m.ReputationReward,
                CombatExpReward = m.CombatExpReward,
                FatigueCost = m.FatigueCost,
                OutcomeSummary = m.OutcomeSummary ?? string.Empty
            };
        }

        public ClanBloodlineArchiveDto GetClanBloodlineArchive(EntityId clanId)
        {
            if (!_world.Clans.TryGetValue(clanId, out ClanRecord clan))
            {
                return null;
            }

            IReadOnlyList<EntityId> memberIds = _world.Index.GetClanMembers(clanId);
            Dictionary<string, BloodlineCountDto> counts = new Dictionary<string, BloodlineCountDto>(StringComparer.Ordinal);
            int aliveCount = 0;
            int deceasedCount = 0;
            int awakenedCount = 0;
            int maxGeneration = 1;

            for (int i = 0; i < memberIds.Count; i++)
            {
                if (!_world.Characters.TryGetValue(memberIds[i], out CharacterRecord ch)) continue;
                if (ch.IsAlive) aliveCount++;
                else deceasedCount++;
                if (ch.Generation > maxGeneration) maxGeneration = ch.Generation;

                CharacterBloodlineState bl = ch.Bloodline ?? new CharacterBloodlineState();
                string blId = string.IsNullOrEmpty(bl.BloodlineId) ? BloodlineCatalog.CommonBloodlineId : bl.BloodlineId;
                if (!counts.TryGetValue(blId, out BloodlineCountDto entry))
                {
                    BloodlineConfig cfg = null;
                    if (_bloodlines != null) _bloodlines.TryGet(blId, out cfg);
                    entry = new BloodlineCountDto
                    {
                        BloodlineId = blId,
                        BloodlineName = cfg != null ? cfg.Name : blId,
                        Tier = cfg != null ? cfg.Tier : BloodlineTier.Common
                    };
                    counts[blId] = entry;
                }

                entry.TotalCount++;
                if (bl.IsAwakened)
                {
                    entry.AwakenedCount++;
                    awakenedCount++;
                }
            }

            List<BloodlineCountDto> distribution = new List<BloodlineCountDto>(counts.Values);
            distribution.Sort((a, b) => string.CompareOrdinal(a.BloodlineId, b.BloodlineId));

            return new ClanBloodlineArchiveDto
            {
                ClanId = clan.Id,
                ClanName = clan.Name,
                FounderBloodlineId = clan.FounderBloodlineId ?? BloodlineCatalog.CommonBloodlineId,
                FounderBloodlineName = ResolveBloodlineName(clan.FounderBloodlineId),
                AliveCount = aliveCount,
                DeceasedCount = deceasedCount,
                AwakenedCount = awakenedCount,
                MaxGeneration = maxGeneration,
                Distribution = distribution.AsReadOnly()
            };
        }

        public ClanPoliticsDto GetClanPolitics(EntityId clanId)
        {
            if (!_world.Clans.TryGetValue(clanId, out ClanRecord clan))
            {
                return null;
            }

            IReadOnlyList<EntityId> memberIds = _world.Index.GetClanMembers(clanId);
            List<CharacterBriefDto> elders = new List<CharacterBriefDto>();
            Dictionary<ClanFactionType, ClanFactionSummaryDto> factionMap = new Dictionary<ClanFactionType, ClanFactionSummaryDto>();
            int challengerCount = 0;

            for (int i = 0; i < memberIds.Count; i++)
            {
                if (!_world.Characters.TryGetValue(memberIds[i], out CharacterRecord ch) || !ch.IsAlive) continue;

                int ageYears = ComputeAgeYears(ch.BirthDay);
                double skillQuality = SkillLearningService.ComputeCharacterSkillQualityScore(ch, _skills, _balance);
                PowerEvaluation power = PowerRatingCalculator.Evaluate(ch, _balance, skillQuality);

                if (ch.ClanFaction == ClanFactionType.Challenger) challengerCount++;

                if (!factionMap.TryGetValue(ch.ClanFaction, out ClanFactionSummaryDto summary))
                {
                    summary = new ClanFactionSummaryDto
                    {
                        Faction = ch.ClanFaction,
                        DisplayName = ch.ClanFaction.ToDisplayName()
                    };
                    factionMap[ch.ClanFaction] = summary;
                }
                summary.MemberCount++;
                summary.TotalPowerScore += power.Score;

                if (ch.ClanRole == ClanRole.Elder)
                {
                    EntityId activeMissionId = _world.Index.GetActiveMissionForCharacter(ch.Id);
                    elders.Add(new CharacterBriefDto
                    {
                        Id = ch.Id,
                        Name = ch.Name,
                        AgeYears = ageYears,
                        LifeStage = LifeStageRules.ResolveStage(ageYears),
                        NinjaRank = ch.NinjaRank,
                        PowerRank = power.Rank,
                        PowerScore = power.Score,
                        Fatigue = ch.Condition.Fatigue,
                        InjurySeverity = ch.Condition.InjurySeverity,
                        InjuryLevel = ch.Condition.InjuryLevel,
                        IsAlive = ch.IsAlive,
                        IsOnMission = activeMissionId.IsValid,
                        ActiveMissionId = activeMissionId,
                        TrainingQueueCount = ch.TrainingQueue.Count,
                        CanTrain = ch.Condition.CanTrain(_balance),
                        ClanRole = ch.ClanRole,
                        ClanFaction = ch.ClanFaction,
                        ClanLoyalty = ch.ClanLoyalty
                    });
                }
            }

            List<ClanFactionSummaryDto> factions = new List<ClanFactionSummaryDto>(factionMap.Values);
            factions.Sort((a, b) => ((int)a.Faction).CompareTo((int)b.Faction));

            return new ClanPoliticsDto
            {
                ClanId = clan.Id,
                ClanName = clan.Name,
                SuccessionLaw = clan.SuccessionLaw,
                SuccessionLawName = clan.SuccessionLaw.ToDisplayName(),
                Stability = clan.Stability,
                IsAtCoupRisk = clan.Stability < _balance.CoupStabilityThreshold && challengerCount > 0,
                LastCouncilDay = clan.LastCouncilDay,
                LeaderCharacterId = clan.LeaderCharacterId,
                LeaderName = ResolveCharacterName(clan.LeaderCharacterId),
                HeirCharacterId = clan.HeirCharacterId,
                HeirName = ResolveCharacterName(clan.HeirCharacterId),
                Elders = elders.AsReadOnly(),
                Factions = factions.AsReadOnly()
            };
        }

        public VillageDashboardDto GetVillageDashboard(EntityId villageId, int maxLedgerMonths = 12)
        {
            if (!_world.Villages.TryGetValue(villageId, out VillageRecord village))
            {
                return null;
            }

            village.EnsureDepartments();
            List<VillageDepartmentDto> depts = new List<VillageDepartmentDto>(village.Departments.Count);
            for (int i = 0; i < village.Departments.Count; i++)
            {
                VillageDepartmentState d = village.Departments[i];
                depts.Add(new VillageDepartmentDto
                {
                    DepartmentType = d.DepartmentType,
                    DisplayName = d.DepartmentType.ToDisplayName(),
                    HeadCharacterId = d.HeadCharacterId,
                    HeadName = ResolveCharacterName(d.HeadCharacterId),
                    Level = d.Level,
                    EfficiencyPercent = d.EfficiencyPercent,
                    Progress = d.Progress,
                    NextUpgradeCost = d.Level >= _balance.MaxDepartmentLevel ? 0L : _balance.DepartmentUpgradeBaseCost * d.Level
                });
            }

            List<VillageLedgerEntry> ledgerSrc = village.MonthlyLedger ?? new List<VillageLedgerEntry>();
            int take = maxLedgerMonths <= 0 ? 0 : Math.Min(maxLedgerMonths, ledgerSrc.Count);
            List<VillageLedgerEntryDto> recentLedger = new List<VillageLedgerEntryDto>(take);
            for (int i = ledgerSrc.Count - 1; i >= ledgerSrc.Count - take; i--)
            {
                VillageLedgerEntry e = ledgerSrc[i];
                recentLedger.Add(new VillageLedgerEntryDto
                {
                    RecordedDay = e.RecordedDay,
                    Year = e.Year,
                    Month = e.Month,
                    TaxIncome = e.TaxIncome,
                    TradeIncome = e.TradeIncome,
                    SalaryExpense = e.SalaryExpense,
                    DepartmentUpkeepExpense = e.DepartmentUpkeepExpense,
                    NetBalance = e.NetBalance,
                    EndingTreasury = e.EndingTreasury,
                    UnpaidSalariesCount = e.UnpaidSalariesCount
                });
            }

            IReadOnlyList<EntityId> residents = _world.Index.GetVillageResidents(village.Id);
            int aliveResidents = 0;
            for (int i = 0; i < residents.Count; i++)
            {
                if (_world.Characters.TryGetValue(residents[i], out CharacterRecord ch) && ch.IsAlive)
                {
                    aliveResidents++;
                }
            }

            return new VillageDashboardDto
            {
                VillageId = village.Id,
                VillageName = village.Name,
                RegionId = village.RegionId,
                RegionName = ResolveRegionName(village.RegionId),
                LeaderCharacterId = village.LeaderCharacterId,
                LeaderName = ResolveCharacterName(village.LeaderCharacterId),
                Treasury = village.Treasury,
                Security = village.Security,
                TaxRatePermille = village.TaxRatePermille,
                ResearchPoints = village.ResearchPoints,
                IntelligencePoints = village.IntelligencePoints,
                ClanCount = _world.Index.GetVillageClans(village.Id).Count,
                AliveResidentCount = aliveResidents,
                FacilityTrainingBonus = VillageEconomySystem.GetVillageFacilityTrainingBonus(_world, village.Id, _balance),
                Departments = depts.AsReadOnly(),
                RecentLedger = recentLedger.AsReadOnly(),
                PopulationPool = MapPopulationPool(village.PopulationPool)
            };
        }

        public WorldLodSummaryDto GetWorldLodSummary()
        {
            int tier1 = 0;
            int tier2 = 0;
            foreach (CharacterRecord ch in _world.Characters.Values)
            {
                if (!ch.IsAlive) continue;
                if (ch.SimulationTier == SimulationTier.Tier1Full) tier1++;
                else tier2++;
            }

            int tier3 = 0;
            foreach (VillageRecord v in _world.Villages.Values)
            {
                if (v.PopulationPool != null) tier3 += v.PopulationPool.TotalReserveNinjas;
            }

            long civilians = 0;
            foreach (RegionRecord r in _world.Regions.Values)
            {
                civilians += r.CivilianPopulation;
            }

            EntityId focusVillage = EntityId.None;
            if (_world.PlayerProfile.ControlledCharacterId.IsValid &&
                _world.Characters.TryGetValue(_world.PlayerProfile.ControlledCharacterId, out CharacterRecord hero))
            {
                focusVillage = hero.VillageId;
            }

            return new WorldLodSummaryDto
            {
                FocusVillageId = focusVillage,
                Tier1CharacterCount = tier1,
                Tier2CharacterCount = tier2,
                Tier3ReserveCount = tier3,
                TotalAliveNinjaPopulation = tier1 + tier2 + tier3,
                TotalCivilianPopulation = civilians
            };
        }

        private static VillagePopulationPoolDto MapPopulationPool(VillagePopulationPool pool)
        {
            VillagePopulationPool p = pool ?? new VillagePopulationPool();
            return new VillagePopulationPoolDto
            {
                AcademyStudents = p.AcademyStudents,
                ReserveGenin = p.ReserveGenin,
                ReserveChunin = p.ReserveChunin,
                ReserveJonin = p.ReserveJonin,
                TotalReserveNinjas = p.TotalReserveNinjas,
                AverageReadiness = p.AverageReadiness
            };
        }

        public PlayerDashboardDto GetPlayerDashboard()
        {
            PlayerProfile profile = _world.PlayerProfile;
            List<PermissionEntryDto> permissions = new List<PermissionEntryDto>(profile.Permissions.Count);
            EntityId managedClanId = EntityId.None;
            EntityId managedVillageId = EntityId.None;
            int activeDelegations = 0;

            for (int i = 0; i < profile.Permissions.Count; i++)
            {
                ManagementPermission p = profile.Permissions[i];
                if (p.IsDelegatedToNpc) activeDelegations++;
                if (!managedClanId.IsValid && p.Scope == PermissionScope.ClanManagement)
                {
                    managedClanId = p.TargetEntityId;
                }
                if (!managedVillageId.IsValid &&
                    (p.Scope == PermissionScope.VillageAdministration || p.Scope == PermissionScope.VillageFull))
                {
                    managedVillageId = p.TargetEntityId;
                }

                permissions.Add(new PermissionEntryDto
                {
                    TargetEntityId = p.TargetEntityId,
                    Scope = p.Scope,
                    IsDelegatedToNpc = p.IsDelegatedToNpc,
                    DelegateCharacterId = p.DelegateCharacterId,
                    DelegateName = ResolveCharacterName(p.DelegateCharacterId)
                });
            }

            return new PlayerDashboardDto
            {
                CurrentViewMode = profile.CurrentViewMode,
                ControlledCharacterId = profile.ControlledCharacterId,
                ControlledCharacterName = ResolveCharacterName(profile.ControlledCharacterId),
                SelectedEntityId = profile.SelectedEntityId,
                CanAccessPersonalView = profile.ControlledCharacterId.IsValid,
                CanAccessClanView = managedClanId.IsValid,
                ManagedClanId = managedClanId,
                CanAccessVillageView = managedVillageId.IsValid,
                ManagedVillageId = managedVillageId,
                ActiveDelegationCount = activeDelegations,
                Permissions = permissions.AsReadOnly()
            };
        }

        public WorldMapDto GetWorldMap()
        {
            List<EntityId> countryIds = WorldState.SortedKeys(_world.Countries);
            List<CountrySummaryDto> countries = new List<CountrySummaryDto>(countryIds.Count);
            for (int i = 0; i < countryIds.Count; i++)
            {
                countries.Add(BuildCountrySummary(_world.Countries[countryIds[i]]));
            }

            List<EntityId> regionIds = WorldState.SortedKeys(_world.Regions);
            List<RegionMapNodeDto> regions = new List<RegionMapNodeDto>(regionIds.Count);
            for (int i = 0; i < regionIds.Count; i++)
            {
                RegionRecord r = _world.Regions[regionIds[i]];
                regions.Add(new RegionMapNodeDto
                {
                    RegionId = r.Id,
                    Name = r.Name,
                    MapX = r.MapX,
                    MapY = r.MapY,
                    Terrain = r.Terrain,
                    Climate = r.Climate,
                    PrimaryResource = r.PrimaryResource,
                    ResourceRichness = r.ResourceRichness,
                    StrategicValue = r.StrategicValue,
                    TrafficQuality = r.TrafficQuality,
                    CivilianPopulation = r.CivilianPopulation,
                    Security = r.Security,
                    CountryId = r.CountryId,
                    CountryName = ResolveCountryName(r.CountryId),
                    OwnerVillageId = r.OwnerVillageId,
                    OwnerVillageName = ResolveVillageName(r.OwnerVillageId)
                });
            }

            List<string> linkKeys = new List<string>(_world.RegionLinks.Keys);
            linkKeys.Sort(StringComparer.Ordinal);
            List<RegionLinkDto> links = new List<RegionLinkDto>(linkKeys.Count);
            for (int i = 0; i < linkKeys.Count; i++)
            {
                RegionLinkRecord lk = _world.RegionLinks[linkKeys[i]];
                links.Add(new RegionLinkDto
                {
                    PairKey = lk.PairKey,
                    RegionAId = lk.RegionAId,
                    RegionBId = lk.RegionBId,
                    Distance = lk.Distance,
                    RoadTier = lk.RoadTier,
                    IsSeaRoute = lk.IsSeaRoute
                });
            }

            return new WorldMapDto
            {
                WorldId = _world.WorldId,
                WorldName = _world.WorldName,
                IsConnected = WorldMapTopology.IsGraphConnected(_world),
                Countries = countries.AsReadOnly(),
                Regions = regions.AsReadOnly(),
                Links = links.AsReadOnly()
            };
        }

        public CountrySummaryDto GetCountrySummary(EntityId countryId)
        {
            if (!_world.Countries.TryGetValue(countryId, out CountryRecord country))
            {
                return null;
            }
            return BuildCountrySummary(country);
        }

        public WorldRouteDto FindRegionRoute(EntityId fromRegionId, EntityId toRegionId)
        {
            WorldRouteResult result = WorldMapTopology.FindShortestRoute(_world, fromRegionId, toRegionId);
            return new WorldRouteDto
            {
                IsReachable = result.IsReachable,
                RegionPath = new List<EntityId>(result.RegionPath).AsReadOnly(),
                TotalTravelCost = result.TotalTravelCost,
                EstimatedTravelDays = result.EstimatedTravelDays,
                CrossesNationalBorder = result.CrossesNationalBorder
            };
        }

        private CountrySummaryDto BuildCountrySummary(CountryRecord c)
        {
            List<EntityId> borders = new List<EntityId>(WorldMapTopology.GetBorderRegions(_world, c.Id));
            List<EntityId> neighborCountries = new List<EntityId>(WorldMapTopology.GetNeighborCountryIds(_world, c.Id));
            return new CountrySummaryDto
            {
                CountryId = c.Id,
                Name = c.Name,
                CapitalRegionId = c.CapitalRegionId,
                CapitalRegionName = ResolveRegionName(c.CapitalRegionId),
                PrimaryVillageId = c.PrimaryVillageId,
                PrimaryVillageName = ResolveVillageName(c.PrimaryVillageId),
                Treasury = c.Treasury,
                Prosperity = c.Prosperity,
                MilitaryPower = c.MilitaryPower,
                RegionCount = _world.Index.GetCountryRegions(c.Id).Count,
                VillageCount = _world.Index.GetCountryVillages(c.Id).Count,
                BorderRegionIds = borders.AsReadOnly(),
                NeighborCountryIds = neighborCountries.AsReadOnly()
            };
        }

        public VillageDiplomacyDto GetVillageDiplomacy(EntityId villageId)
        {
            if (!_world.Villages.TryGetValue(villageId, out VillageRecord village))
            {
                return null;
            }

            List<string> keys = new List<string>(_world.Diplomacy.Keys);
            keys.Sort(StringComparer.Ordinal);
            List<DiplomaticRelationDto> rels = new List<DiplomaticRelationDto>();
            for (int i = 0; i < keys.Count; i++)
            {
                DiplomaticRelationRecord rec = _world.Diplomacy[keys[i]];
                EntityId otherId = rec.GetOther(villageId);
                if (!otherId.IsValid) continue;

                rels.Add(new DiplomaticRelationDto
                {
                    PairKey = rec.PairKey,
                    OtherVillageId = otherId,
                    OtherVillageName = ResolveVillageName(otherId),
                    Stance = rec.Stance,
                    StanceName = rec.Stance.ToDisplayName(),
                    RelationScore = rec.RelationScore,
                    TruceUntilDay = rec.TruceUntilDay,
                    LastChangedDay = rec.LastChangedDay
                });
            }

            List<WarSummaryDto> activeWars = new List<WarSummaryDto>();
            List<EntityId> warIds = WorldState.SortedKeys(_world.Wars);
            for (int i = 0; i < warIds.Count; i++)
            {
                WarRecord war = _world.Wars[warIds[i]];
                if (!war.IsActive) continue;
                if (war.AttackerVillageId != villageId && war.DefenderVillageId != villageId) continue;
                activeWars.Add(MapWarSummary(war));
            }

            return new VillageDiplomacyDto
            {
                VillageId = village.Id,
                VillageName = village.Name,
                MilitaryStrength = DiplomacySystem.ComputeVillageMilitaryStrength(_world, villageId, _balance),
                IsAtWar = activeWars.Count > 0,
                Relations = rels.AsReadOnly(),
                ActiveWars = activeWars.AsReadOnly()
            };
        }

        public IReadOnlyList<WarSummaryDto> GetActiveWars()
        {
            List<EntityId> warIds = WorldState.SortedKeys(_world.Wars);
            List<WarSummaryDto> list = new List<WarSummaryDto>();
            for (int i = 0; i < warIds.Count; i++)
            {
                WarRecord war = _world.Wars[warIds[i]];
                if (war.IsActive) list.Add(MapWarSummary(war));
            }
            return list.AsReadOnly();
        }

        private WarSummaryDto MapWarSummary(WarRecord war)
        {
            return new WarSummaryDto
            {
                WarId = war.Id,
                AttackerVillageId = war.AttackerVillageId,
                AttackerVillageName = ResolveVillageName(war.AttackerVillageId),
                DefenderVillageId = war.DefenderVillageId,
                DefenderVillageName = ResolveVillageName(war.DefenderVillageId),
                StartedDay = war.StartedDay,
                EndedDay = war.EndedDay,
                IsActive = war.IsActive,
                WarScore = war.WarScore,
                AttackerExhaustion = war.AttackerExhaustion,
                DefenderExhaustion = war.DefenderExhaustion,
                RegionsCapturedByAttacker = war.RegionsCapturedByAttacker,
                RegionsCapturedByDefender = war.RegionsCapturedByDefender,
                OutcomeSummary = war.OutcomeSummary ?? string.Empty
            };
        }

        public IReadOnlyList<RogueOrganizationDto> GetOrganizations()
        {
            List<EntityId> orgIds = WorldState.SortedKeys(_world.Organizations);
            List<RogueOrganizationDto> list = new List<RogueOrganizationDto>(orgIds.Count);
            for (int i = 0; i < orgIds.Count; i++)
            {
                RogueOrganizationRecord org = _world.Organizations[orgIds[i]];
                IReadOnlyList<EntityId> members = _world.Index.GetOrganizationMembers(org.Id);
                int aliveCount = 0;
                for (int m = 0; m < members.Count; m++)
                {
                    if (_world.Characters.TryGetValue(members[m], out CharacterRecord ch) && ch.IsAlive)
                    {
                        aliveCount++;
                    }
                }

                list.Add(new RogueOrganizationDto
                {
                    OrganizationId = org.Id,
                    Name = org.Name,
                    Kind = org.Kind,
                    HideoutRegionId = org.HideoutRegionId,
                    HideoutRegionName = ResolveRegionName(org.HideoutRegionId),
                    LeaderCharacterId = org.LeaderCharacterId,
                    LeaderName = ResolveCharacterName(org.LeaderCharacterId),
                    MemberCount = aliveCount,
                    Treasury = org.Treasury,
                    Notoriety = org.Notoriety,
                    FoundedDay = org.FoundedDay,
                    IsActive = org.IsActive
                });
            }

            return list.AsReadOnly();
        }

        public IReadOnlyList<BountyBoardEntryDto> GetBountyBoard()
        {
            IReadOnlyList<EntityId> rogueIds = _world.Index.GetAliveRogueCharacters();
            List<BountyBoardEntryDto> list = new List<BountyBoardEntryDto>(rogueIds.Count);
            for (int i = 0; i < rogueIds.Count; i++)
            {
                if (!_world.Characters.TryGetValue(rogueIds[i], out CharacterRecord ch) || !ch.IsAlive || !ch.IsRogue)
                {
                    continue;
                }

                double skillQuality = SkillLearningService.ComputeCharacterSkillQualityScore(ch, _skills, _balance);
                PowerEvaluation power = PowerRatingCalculator.Evaluate(ch, _balance, skillQuality);

                list.Add(new BountyBoardEntryDto
                {
                    CharacterId = ch.Id,
                    Name = ch.Name,
                    NinjaRank = ch.NinjaRank,
                    PowerScore = power.Score,
                    Bounty = ch.Bounty,
                    OrganizationId = ch.OrganizationId,
                    OrganizationName = ResolveOrganizationName(ch.OrganizationId),
                    CurrentRegionId = ch.RegionId,
                    CurrentRegionName = ResolveRegionName(ch.RegionId)
                });
            }

            list.Sort((a, b) =>
            {
                int bountyCmp = b.Bounty.CompareTo(a.Bounty);
                return bountyCmp != 0 ? bountyCmp : a.CharacterId.CompareTo(b.CharacterId);
            });

            return list.AsReadOnly();
        }

        public IReadOnlyList<SummonEntryDto> GetSummonCatalogSummary()
        {
            if (_summons == null) return new SummonEntryDto[0];
            List<SummonEntryDto> list = new List<SummonEntryDto>(_summons.AllSummons.Count);
            for (int i = 0; i < _summons.AllSummons.Count; i++)
            {
                SummonConfig s = _summons.AllSummons[i];
                list.Add(new SummonEntryDto
                {
                    SummonId = s.SummonId,
                    Name = s.Name,
                    Description = s.Description,
                    Element = s.Element,
                    Rank = s.Rank,
                    DurationTurns = s.DurationTurns,
                    RequiredMind = s.RequiredMind,
                    RequiredChakraControl = s.RequiredChakraControl,
                    ContractFee = s.ContractFee,
                    SkillIds = new List<string>(s.SkillIds).AsReadOnly()
                });
            }
            return list.AsReadOnly();
        }

        public IReadOnlyList<LearnableSkillDto> GetLearnableSkills(EntityId characterId)
        {
            if (_skills == null || !_world.Characters.TryGetValue(characterId, out CharacterRecord ch))
            {
                return new LearnableSkillDto[0];
            }

            List<LearnableSkillDto> list = new List<LearnableSkillDto>();
            for (int i = 0; i < _skills.AllSkills.Count; i++)
            {
                SkillConfig sk = _skills.AllSkills[i];
                if (SkillLearningService.HasSkill(ch, sk.SkillId)) continue;
                list.Add(new LearnableSkillDto
                {
                    SkillId = sk.SkillId,
                    Name = sk.Name,
                    Description = sk.Description ?? string.Empty,
                    Rank = sk.Rank,
                    SkillType = sk.SkillType,
                    Element = sk.Element,
                    ChakraCost = sk.ChakraCost,
                    Cooldown = sk.Cooldown,
                    MinRange = sk.MinRange,
                    MaxRange = sk.MaxRange,
                    AreaShape = sk.AreaShape,
                    RequiredBody = sk.RequiredBody,
                    RequiredMind = sk.RequiredMind,
                    RequiredChakraControl = sk.RequiredChakraControl,
                    RequiredBloodlineId = sk.RequiredBloodlineId ?? string.Empty,
                    RequiresSummonContract = sk.RequiresSummonContract,
                    CanLearn = SkillLearningService.CanLearn(ch, sk)
                });
            }
            return list.AsReadOnly();
        }

        private string ResolveSummonName(string summonId)
        {
            if (!string.IsNullOrEmpty(summonId) && _summons != null && _summons.TryGet(summonId, out SummonConfig cfg))
            {
                return cfg.Name;
            }
            return string.Empty;
        }

        private int ComputeAgeYears(long birthDay)
        {
            int daysPerYear = _balance.DaysPerMonth * _balance.MonthsPerYear;
            if (daysPerYear <= 0) daysPerYear = 360;
            long ageDays = _world.CurrentDay - birthDay;
            return ageDays <= 0 ? 0 : (int)(ageDays / daysPerYear);
        }

        private string ResolveCharacterName(EntityId id)
        {
            return id.IsValid && _world.Characters.TryGetValue(id, out CharacterRecord ch) ? ch.Name : string.Empty;
        }

        private string ResolveClanName(EntityId id)
        {
            return id.IsValid && _world.Clans.TryGetValue(id, out ClanRecord clan) ? clan.Name : string.Empty;
        }

        private string ResolveVillageName(EntityId id)
        {
            return id.IsValid && _world.Villages.TryGetValue(id, out VillageRecord village) ? village.Name : string.Empty;
        }

        private string ResolveCountryName(EntityId id)
        {
            return id.IsValid && _world.Countries.TryGetValue(id, out CountryRecord country) ? country.Name : string.Empty;
        }

        private string ResolveRegionName(EntityId id)
        {
            return id.IsValid && _world.Regions.TryGetValue(id, out RegionRecord region) ? region.Name : string.Empty;
        }

        private string ResolveOrganizationName(EntityId id)
        {
            return id.IsValid && _world.Organizations.TryGetValue(id, out RogueOrganizationRecord org) ? org.Name : string.Empty;
        }

        private string ResolveBloodlineName(string bloodlineId)
        {
            string normalized = string.IsNullOrEmpty(bloodlineId) ? BloodlineCatalog.CommonBloodlineId : bloodlineId;
            if (_bloodlines != null && _bloodlines.TryGet(normalized, out BloodlineConfig cfg))
            {
                return cfg.Name;
            }
            return normalized;
        }
    }
}
