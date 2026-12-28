using System;
using System.Collections.Generic;
using Nindoryu.Core.Common;
using Nindoryu.Core.GameTime;
using Nindoryu.Domain.Characters;
using Nindoryu.Domain.Clans;
using Nindoryu.Domain.Configs;
using Nindoryu.Domain.Diplomacy;
using Nindoryu.Domain.Missions;
using Nindoryu.Domain.NinjaArts;
using Nindoryu.Domain.Player;
using Nindoryu.Domain.Relationships;
using Nindoryu.Domain.Rogue;
using Nindoryu.Domain.Villages;

namespace Nindoryu.Domain.World
{
    /// <summary>
    /// 确定性世界生成器：基于 Seed 与配置生成初始区域、忍村、忍族、角色与玩家初始权限。
    /// </summary>
    public sealed class WorldGenerator
    {
        private static readonly TerrainType[] AllTerrains = (TerrainType[])Enum.GetValues(typeof(TerrainType));
        private static readonly ChakraElement[] FiveElements = new ChakraElement[]
        {
            ChakraElement.Flame,
            ChakraElement.Gale,
            ChakraElement.Thunder,
            ChakraElement.Earth,
            ChakraElement.Tide
        };

        private static readonly string[] StarterBloodlineRotation = new string[]
        {
            "bl_crimson_flame",
            "bl_azure_gale",
            "bl_steel_bone",
            "bl_void_eye",
            BloodlineCatalog.CommonBloodlineId
        };

        public WorldState Generate(
            int seed,
            WorldGenerationConfig config,
            GlobalBalanceConfig balance,
            SkillCatalog skillCatalog = null,
            MissionCatalog missionCatalog = null,
            BloodlineCatalog bloodlineCatalog = null)
        {
            if (config == null) throw new ArgumentNullException(nameof(config));
            if (balance == null) throw new ArgumentNullException(nameof(balance));
            config.Validate();
            balance.Validate();

            WorldState world = new WorldState(seed);
            world.WorldId = world.IdGenerator.Next(EntityKind.World);
            world.WorldName = config.DefaultWorldName;
            world.CurrentDay = 0;

            List<EntityId> regionIds = new List<EntityId>(config.RegionCount);
            for (int i = 0; i < config.RegionCount; i++)
            {
                EntityId regionId = world.IdGenerator.Next(EntityKind.Region);
                string baseName = config.RegionNamePool[i % config.RegionNamePool.Count];
                string regionName = i < config.RegionNamePool.Count ? baseName : baseName + "-" + (i + 1);

                RegionRecord region = new RegionRecord
                {
                    Id = regionId,
                    Name = regionName,
                    Terrain = AllTerrains[world.Rng.NextInt(0, AllTerrains.Length)],
                    CivilianPopulation = world.Rng.NextInt(1500, 6000),
                    Security = world.Rng.NextInt(55, 85),
                    OwnerVillageId = EntityId.None
                };

                world.Regions[regionId] = region;
                regionIds.Add(regionId);
            }

            List<EntityId> countryIds = new List<EntityId>(config.CountryCount);
            for (int co = 0; co < config.CountryCount; co++)
            {
                EntityId countryId = world.IdGenerator.Next(EntityKind.Country);
                string baseCountryName = config.CountryNamePool[co % config.CountryNamePool.Count];
                string countryName = co < config.CountryNamePool.Count ? baseCountryName : baseCountryName + "-" + (co + 1);
                world.Countries[countryId] = new CountryRecord
                {
                    Id = countryId,
                    Name = countryName,
                    Treasury = world.Rng.NextInt(25000, 60000),
                    Prosperity = world.Rng.NextInt(50, 85),
                    MilitaryPower = world.Rng.NextInt(50, 85)
                };
                countryIds.Add(countryId);
            }

            List<EntityId> villageIds = new List<EntityId>(config.VillageCount);
            for (int v = 0; v < config.VillageCount; v++)
            {
                EntityId villageId = world.IdGenerator.Next(EntityKind.Village);
                EntityId ownerCountryId = countryIds[v % countryIds.Count];
                string baseVillageName = config.VillageNamePool[v % config.VillageNamePool.Count];
                string villageName = v < config.VillageNamePool.Count ? baseVillageName : baseVillageName + "-" + (v + 1);

                VillageRecord village = new VillageRecord
                {
                    Id = villageId,
                    Name = villageName,
                    CountryId = ownerCountryId,
                    RegionId = regionIds[v],
                    Treasury = world.Rng.NextInt(8000, 15000),
                    Security = world.Rng.NextInt(65, 90),
                    TaxRatePermille = balance.DefaultTaxRatePermille,
                    PopulationPool = new VillagePopulationPool
                    {
                        AcademyStudents = world.Rng.NextInt(45, 85),
                        ReserveGenin = world.Rng.NextInt(150, 240),
                        ReserveChunin = world.Rng.NextInt(55, 95),
                        ReserveJonin = world.Rng.NextInt(10, 25),
                        AverageReadiness = world.Rng.NextInt(55, 78)
                    }
                };
                village.EnsureDepartments();

                world.Villages[villageId] = village;
                villageIds.Add(villageId);

                CountryRecord ownerCountry = world.Countries[ownerCountryId];
                if (!ownerCountry.PrimaryVillageId.IsValid)
                {
                    ownerCountry.PrimaryVillageId = villageId;
                }
            }

            // 构建大地图坐标、气候、资源、Voronoi 疆域、单连通邻接图与主干道
            WorldMapTopology.BuildConnectedTopology(world, regionIds, countryIds, villageIds);

            int clanNameCursor = 0;
            for (int v = 0; v < config.VillageCount; v++)
            {
                EntityId villageId = villageIds[v];
                VillageRecord village = world.Villages[villageId];
                EntityId hostRegionId = village.RegionId;
                string villageName = village.Name;
                EntityId firstClanLeaderOfVillage = EntityId.None;

                for (int c = 0; c < config.ClansPerVillage; c++)
                {
                    EntityId clanId = world.IdGenerator.Next(EntityKind.Clan);
                    string clanSurname = config.ClanNamePool[clanNameCursor % config.ClanNamePool.Count];
                    string clanName = clanNameCursor < config.ClanNamePool.Count
                        ? clanSurname + "忍族"
                        : clanSurname + "分家-" + (clanNameCursor + 1);
                    clanNameCursor++;

                    string founderBloodlineId = BloodlineCatalog.CommonBloodlineId;
                    if (bloodlineCatalog != null)
                    {
                        string candidateBl = StarterBloodlineRotation[(clanNameCursor - 1) % StarterBloodlineRotation.Length];
                        if (bloodlineCatalog.TryGet(candidateBl, out _))
                        {
                            founderBloodlineId = candidateBl;
                        }
                    }

                    ClanRecord clan = new ClanRecord
                    {
                        Id = clanId,
                        Name = clanName,
                        VillageId = villageId,
                        Wealth = world.Rng.NextInt(2000, 5000),
                        Reputation = world.Rng.NextInt(20, 60),
                        FounderBloodlineId = founderBloodlineId,
                        SuccessionLaw = ClanSuccessionLaw.DesignatedHeir,
                        Stability = 75,
                        LastCouncilDay = -1
                    };
                    world.Clans[clanId] = clan;

                    for (int m = 0; m < config.InitialMembersPerClan; m++)
                    {
                        EntityId charId = world.IdGenerator.Next(EntityKind.Character);
                        string givenName = world.Rng.Pick(config.GivenNamePool);

                        bool isLeader = m == 0;
                        bool isHeir = m == 1;
                        bool isStarterElder = m == 2;

                        int ageYears = isLeader
                            ? world.Rng.NextInt(28, 42)
                            : (isHeir ? world.Rng.NextInt(16, 24)
                                : (isStarterElder ? world.Rng.NextInt(Math.Max(balance.ElderMinAge, 28), 48) : world.Rng.NextInt(12, 36)));
                        long birthDay = -((long)ageYears * GameDate.DaysPerYear) - world.Rng.NextInt(0, GameDate.DaysPerYear);

                        NinjaRank rank = isLeader
                            ? NinjaRank.Jonin
                            : (ageYears >= 22 ? NinjaRank.Chunin : NinjaRank.Genin);

                        int attrBase = isLeader ? 42 : (rank == NinjaRank.Chunin ? 28 : 16);
                        CoreAttributes attrs = new CoreAttributes(
                            ClampAttr(attrBase + world.Rng.NextInt(-6, 12), balance),
                            ClampAttr(attrBase + world.Rng.NextInt(-6, 12), balance),
                            ClampAttr(attrBase + world.Rng.NextInt(-6, 12), balance),
                            ClampAttr(attrBase + world.Rng.NextInt(-6, 12), balance),
                            ClampAttr(attrBase + world.Rng.NextInt(-6, 12), balance),
                            ClampAttr(attrBase + world.Rng.NextInt(-6, 12), balance)
                        );

                        int talentBonus = isLeader ? 12 : (isHeir ? 8 : 0);
                        CharacterTalents talents = new CharacterTalents(
                            RollTalent(world.Rng, talentBonus, balance),
                            RollTalent(world.Rng, talentBonus, balance),
                            RollTalent(world.Rng, talentBonus, balance),
                            RollTalent(world.Rng, talentBonus, balance),
                            RollTalent(world.Rng, talentBonus, balance),
                            RollTalent(world.Rng, talentBonus, balance)
                        );

                        int combatExp = rank == NinjaRank.Jonin
                            ? world.Rng.NextInt(200, 500)
                            : (rank == NinjaRank.Chunin ? world.Rng.NextInt(60, 180) : world.Rng.NextInt(0, 50));

                        ChakraAffinities affinities = RollAffinities(world.Rng);
                        PersonalityProfile personality = RollPersonality(world.Rng);
                        CharacterBloodlineState bloodline = RollStarterBloodline(
                            founderBloodlineId, bloodlineCatalog, isLeader, isHeir, ageYears, combatExp, world.Rng);

                        ClanRole clanRole = isLeader
                            ? ClanRole.Leader
                            : (isHeir ? ClanRole.Heir : (isStarterElder && ageYears >= balance.ElderMinAge ? ClanRole.Elder : ClanRole.Member));
                        int clanLoyalty = isLeader ? 100 : world.Rng.NextInt(65, 89);
                        ClanFactionType clanFaction = (isLeader || isHeir)
                            ? ClanFactionType.Loyalist
                            : (clanRole == ClanRole.Elder ? ClanFactionType.Conservative
                                : (personality.HasTrait(PersonalityTrait.Ambitious) ? ClanFactionType.Reformist : ClanFactionType.Loyalist));

                        CharacterRecord character = new CharacterRecord
                        {
                            Id = charId,
                            Name = clanSurname + "·" + givenName,
                            BirthDay = birthDay,
                            IsAlive = true,
                            SimulationTier = (v == 0 || isLeader) ? SimulationTier.Tier1Full : SimulationTier.Tier2Light,
                            SocialRole = SocialIdentity.Ninja,
                            NinjaRank = rank,
                            ClanId = clanId,
                            VillageId = villageId,
                            RegionId = hostRegionId,
                            FatherId = EntityId.None,
                            MotherId = EntityId.None,
                            DeathDay = -1,
                            CauseOfDeath = string.Empty,
                            Generation = isLeader ? 1 : (isHeir ? 2 : 1),
                            Bloodline = bloodline,
                            ClanRole = clanRole,
                            ClanFaction = clanFaction,
                            ClanLoyalty = clanLoyalty,
                            Attributes = attrs,
                            Talents = talents,
                            ChakraAffinities = affinities,
                            Personality = personality,
                            CombatExperience = combatExp,
                            Wealth = world.Rng.NextInt(100, 600),
                            TrainingProgress = 0
                        };

                        character.AddBiography(0, "Origin", "出生于 " + clanName + "，隶属 " + villageName + "。", clanId);

                        if (skillCatalog != null)
                        {
                            GrantStarterSkills(character, skillCatalog, world.Rng);
                        }

                        world.Characters[charId] = character;

                        if (isLeader)
                        {
                            clan.LeaderCharacterId = charId;
                            if (!firstClanLeaderOfVillage.IsValid)
                            {
                                firstClanLeaderOfVillage = charId;
                            }
                        }
                        else if (isHeir)
                        {
                            clan.HeirCharacterId = charId;
                        }
                    }
                }

                village.LeaderCharacterId = firstClanLeaderOfVillage;
            }

            // 初始化默认玩家档案：扮演第一个忍族的族长（兼个人参战上忍）
            List<EntityId> sortedClanIds = WorldState.SortedKeys(world.Clans);
            if (sortedClanIds.Count > 0)
            {
                ClanRecord starterClan = world.Clans[sortedClanIds[0]];
                world.PlayerProfile.ControlledCharacterId = starterClan.LeaderCharacterId;
                world.PlayerProfile.CurrentViewMode = PlayerViewMode.Clan;
                world.PlayerProfile.SelectedEntityId = starterClan.Id;
                world.PlayerProfile.GrantPermission(starterClan.LeaderCharacterId, PermissionScope.PersonalControl);
                world.PlayerProfile.GrantPermission(starterClan.Id, PermissionScope.ClanManagement);
            }

            world.AddHistory(
                "Founding",
                world.WorldName + "纪元开启，共立" + world.Countries.Count + "国、" + world.Villages.Count + "座忍村、" + world.Clans.Count + "个忍族。",
                world.WorldId,
                world.PlayerProfile.ControlledCharacterId);

            world.RebuildIndex();

            // 建立初始家族族长与继承人亲族纽带
            foreach (EntityId clanId in WorldState.SortedKeys(world.Clans))
            {
                ClanRecord clan = world.Clans[clanId];
                if (clan.LeaderCharacterId.IsValid && clan.HeirCharacterId.IsValid)
                {
                    RelationshipSystem.EstablishKinBond(world, clan.LeaderCharacterId, clan.HeirCharacterId, 0, initialAffinity: 45);
                }
            }

            // 为各忍村确定性任命 5 部门初始部长（避开村长，优先高职级成年忍者）
            foreach (EntityId vId in WorldState.SortedKeys(world.Villages))
            {
                VillageRecord village = world.Villages[vId];
                village.EnsureDepartments();
                IReadOnlyList<EntityId> residents = world.Index.GetVillageResidents(vId);
                List<CharacterRecord> candidates = new List<CharacterRecord>();
                for (int i = 0; i < residents.Count; i++)
                {
                    CharacterRecord ch = world.Characters[residents[i]];
                    if (!ch.IsAlive || ch.Id == village.LeaderCharacterId) continue;
                    if (world.CurrentDate.CalculateAgeYears(ch.BirthDay) >= 18)
                    {
                        candidates.Add(ch);
                    }
                }
                candidates.Sort((a, b) =>
                {
                    int rankCmp = ((int)b.NinjaRank).CompareTo((int)a.NinjaRank);
                    return rankCmp != 0 ? rankCmp : a.Id.CompareTo(b.Id);
                });

                for (int d = 0; d < village.Departments.Count && d < candidates.Count; d++)
                {
                    VillageDepartmentState dept = village.Departments[d];
                    dept.HeadCharacterId = candidates[d].Id;
                    dept.EfficiencyPercent = VillageEconomySystem.ComputeDepartmentEfficiencyPercent(world, dept);
                }
            }

            // 初始化相邻忍村外交关系（同国友好，跨国中立）
            List<EntityId> allVillageIds = WorldState.SortedKeys(world.Villages);
            for (int i = 0; i < allVillageIds.Count; i++)
            {
                VillageRecord va = world.Villages[allVillageIds[i]];
                for (int j = i + 1; j < allVillageIds.Count; j++)
                {
                    VillageRecord vb = world.Villages[allVillageIds[j]];
                    DiplomaticRelationRecord rel = DiplomacySystem.GetOrCreateRelation(world, va.Id, vb.Id);
                    if (va.CountryId == vb.CountryId)
                    {
                        rel.RelationScore = world.Rng.NextInt(35, 56);
                        rel.Stance = DiplomaticStance.Friendly;
                    }
                    else
                    {
                        rel.RelationScore = world.Rng.NextInt(-15, 26);
                        rel.Stance = DiplomaticStance.Neutral;
                    }
                }
            }

            if (missionCatalog != null)
            {
                List<EntityId> sortedVillageIds = WorldState.SortedKeys(world.Villages);
                for (int i = 0; i < sortedVillageIds.Count; i++)
                {
                    MissionSystem.GenerateVillageMissions(
                        world, sortedVillageIds[i], balance.MissionBoardTargetPerVillage, missionCatalog, world.Rng);
                }
            }

            // 初始化独立/流浪组织（不额外创建角色，保持世界角色计数不变）
            SeedInitialOrganizations(world, config.CountryCount);

            if (config.InitialHistoryYears > 0)
            {
                WorldHistoryGenerator.SimulatePreGameHistory(
                    world, config.InitialHistoryYears, balance, bloodlineCatalog, skillCatalog, config);
            }

            List<string> integrityErrors = world.Index.ValidateIntegrity(world);
            if (integrityErrors.Count > 0)
            {
                throw new InvalidOperationException("Generated world failed integrity check: " + string.Join("; ", integrityErrors));
            }

            return world;
        }

        private static void SeedInitialOrganizations(WorldState world, int countryCount)
        {
            string[] orgNames = { "幽影结社", "赤牙佣兵团", "古卷隐宗", "黑羽暗会", "孤狼商会" };
            OrganizationKind[] orgKinds =
            {
                OrganizationKind.RogueSyndicate,
                OrganizationKind.MercenaryGuild,
                OrganizationKind.SecretSect,
                OrganizationKind.RogueSyndicate,
                OrganizationKind.MercenaryGuild
            };

            HashSet<EntityId> hostRegions = new HashSet<EntityId>();
            foreach (VillageRecord v in world.Villages.Values)
            {
                if (v.RegionId.IsValid) hostRegions.Add(v.RegionId);
            }

            List<EntityId> allRegionIds = WorldState.SortedKeys(world.Regions);
            List<EntityId> frontierRegions = new List<EntityId>();
            for (int i = 0; i < allRegionIds.Count; i++)
            {
                if (!hostRegions.Contains(allRegionIds[i]))
                {
                    frontierRegions.Add(allRegionIds[i]);
                }
            }

            List<EntityId> pool = frontierRegions.Count > 0 ? frontierRegions : allRegionIds;
            if (pool.Count == 0) return;

            int targetCount = Math.Max(1, countryCount);
            for (int i = 0; i < targetCount; i++)
            {
                EntityId hideoutId = pool[(i * pool.Count) / targetCount];
                string baseName = orgNames[i % orgNames.Length];
                string name = i < orgNames.Length ? baseName : baseName + "-" + (i + 1);
                OrganizationKind kind = orgKinds[i % orgKinds.Length];
                int initialNotoriety = kind == OrganizationKind.RogueSyndicate ? 45 : (kind == OrganizationKind.MercenaryGuild ? 25 : 15);
                RogueAndRealmSystem.CreateOrganization(world, name, kind, hideoutId, EntityId.None, 500L + i * 150L, initialNotoriety);
            }
        }

        private static int ClampAttr(int value, GlobalBalanceConfig balance)
        {
            if (value < balance.BaseAttributeMin) return balance.BaseAttributeMin;
            if (value > balance.BaseAttributeSoftCap) return balance.BaseAttributeSoftCap;
            return value;
        }

        private static int RollTalent(Nindoryu.Core.Random.DeterministicRng rng, int bonus, GlobalBalanceConfig balance)
        {
            // 双骰平均形成钟形分布，避免满街绝世天才或全员废柴
            int roll = (rng.NextInt(10, 75) + rng.NextInt(10, 75)) / 2 + bonus;
            if (roll < balance.TalentScoreMin) return balance.TalentScoreMin;
            if (roll > balance.TalentScoreMax) return balance.TalentScoreMax;
            return roll;
        }

        private static ChakraAffinities RollAffinities(Nindoryu.Core.Random.DeterministicRng rng)
        {
            ChakraElement primary = FiveElements[rng.NextInt(0, FiveElements.Length)];
            ChakraAffinities affinities = new ChakraAffinities
            {
                PrimaryElement = primary
            };

            for (int i = 0; i < FiveElements.Length; i++)
            {
                ChakraElement el = FiveElements[i];
                int score = el == primary ? rng.NextInt(55, 96) : rng.NextInt(10, 51);
                affinities.SetAffinity(el, score);
            }

            return affinities;
        }

        private static readonly PersonalityTrait[] AllTraits = (PersonalityTrait[])Enum.GetValues(typeof(PersonalityTrait));

        private static PersonalityProfile RollPersonality(Nindoryu.Core.Random.DeterministicRng rng)
        {
            PersonalityProfile profile = new PersonalityProfile
            {
                Bravery = rng.NextInt(25, 80),
                Ambition = rng.NextInt(25, 80),
                Loyalty = rng.NextInt(30, 85),
                Sociability = rng.NextInt(25, 80)
            };

            PersonalityTrait t1 = AllTraits[rng.NextInt(0, AllTraits.Length)];
            PersonalityTrait t2 = AllTraits[rng.NextInt(0, AllTraits.Length)];
            profile.AddTrait(t1);
            profile.AddTrait(t2);

            if (profile.HasTrait(PersonalityTrait.Brave)) profile.Bravery = Math.Min(100, profile.Bravery + 18);
            if (profile.HasTrait(PersonalityTrait.Cautious)) profile.Bravery = Math.Max(0, profile.Bravery - 18);
            if (profile.HasTrait(PersonalityTrait.Ambitious)) profile.Ambition = Math.Min(100, profile.Ambition + 18);
            if (profile.HasTrait(PersonalityTrait.Loyal)) profile.Loyalty = Math.Min(100, profile.Loyalty + 18);
            if (profile.HasTrait(PersonalityTrait.Gentle)) profile.Sociability = Math.Min(100, profile.Sociability + 15);
            return profile;
        }

        private static CharacterBloodlineState RollStarterBloodline(
            string clanBloodlineId,
            BloodlineCatalog catalog,
            bool isLeader,
            bool isHeir,
            int ageYears,
            int combatExp,
            Nindoryu.Core.Random.DeterministicRng rng)
        {
            if (catalog == null || BloodlineSystem.IsCommon(clanBloodlineId) || !catalog.TryGet(clanBloodlineId, out BloodlineConfig cfg))
            {
                return BloodlineSystem.CreateInitialBloodline(BloodlineCatalog.CommonBloodlineId, 100, false, rng.NextInt(25, 75));
            }

            if (isLeader || isHeir)
            {
                int purity = rng.NextInt(75, 96);
                int potential = rng.NextInt(55, 90);
                bool awakened = isLeader && ageYears >= cfg.AwakeningMinAge && combatExp >= cfg.AwakeningMinCombatExp;
                return BloodlineSystem.CreateInitialBloodline(clanBloodlineId, purity, awakened, potential);
            }

            if (rng.NextDouble() < 0.70)
            {
                int purity = rng.NextInt(45, 86);
                int potential = rng.NextInt(30, 80);
                bool awakened = ageYears >= cfg.AwakeningMinAge && combatExp >= cfg.AwakeningMinCombatExp && rng.NextDouble() < 0.50;
                return BloodlineSystem.CreateInitialBloodline(clanBloodlineId, purity, awakened, potential);
            }

            CharacterBloodlineState carrier = BloodlineSystem.CreateInitialBloodline(BloodlineCatalog.CommonBloodlineId, 100, false, rng.NextInt(25, 75));
            if (rng.NextDouble() < 0.50)
            {
                carrier.RecessiveBloodlineId = clanBloodlineId;
            }
            return carrier;
        }

        private static void GrantStarterSkills(
            CharacterRecord character,
            SkillCatalog catalog,
            Nindoryu.Core.Random.DeterministicRng rng)
        {
            if (catalog.TryGet("sk_basic_strike", out SkillConfig basic))
            {
                SkillLearningService.LearnSkill(character, basic, ignorePrerequisites: true);
            }

            if (catalog.TryGet("sk_body_substitution", out SkillConfig sub) && SkillLearningService.CanLearn(character, sub))
            {
                SkillLearningService.LearnSkill(character, sub);
            }

            // 尝试赋予 1 个契合主属性的入门忍术
            IReadOnlyList<SkillConfig> elementSkills = catalog.GetByElement(character.ChakraAffinities.PrimaryElement);
            for (int i = 0; i < elementSkills.Count; i++)
            {
                SkillConfig candidate = elementSkills[i];
                if (candidate.Rank <= SkillRank.C && SkillLearningService.CanLearn(character, candidate))
                {
                    SkillLearningService.LearnSkill(character, candidate);
                    break;
                }
            }

            // 上忍额外掌握一项战术/高阶忍术
            if (character.NinjaRank >= NinjaRank.Jonin)
            {
                List<SkillConfig> pool = new List<SkillConfig>();
                for (int i = 0; i < catalog.AllSkills.Count; i++)
                {
                    SkillConfig candidate = catalog.AllSkills[i];
                    if (SkillLearningService.CanLearn(character, candidate))
                    {
                        pool.Add(candidate);
                    }
                }

                if (pool.Count > 0)
                {
                    SkillLearningService.LearnSkill(character, rng.Pick(pool));
                }
            }
        }
    }
}
