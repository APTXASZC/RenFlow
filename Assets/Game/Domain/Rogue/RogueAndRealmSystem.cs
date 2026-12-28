using System;
using System.Collections.Generic;
using Nindoryu.Core.Common;
using Nindoryu.Core.EventBus;
using Nindoryu.Core.GameTime;
using Nindoryu.Core.Random;
using Nindoryu.Domain.Characters;
using Nindoryu.Domain.Clans;
using Nindoryu.Domain.Configs;
using Nindoryu.Domain.Player;
using Nindoryu.Domain.Villages;
using Nindoryu.Domain.World;

namespace Nindoryu.Domain.Rogue
{
    /// <summary>
    /// 叛忍/流浪组织系统与秘境探索引擎：
    /// 负责叛逃交接、组织创立与首领维护、高恶名月度袭扰、悬赏追剿结算与确定性秘境探索。
    /// 单一事实来源原则：成员集合统一通过 WorldIndex.GetOrganizationMembers 查询。
    /// </summary>
    public static class RogueAndRealmSystem
    {
        private const uint BountyHuntSalt = 0x424F554Eu;
        private const uint SecretRealmSalt = 0x5245414Cu;
        private const uint MonthlyDefectionSalt = 0x44454645u;

        public static RogueOrganizationRecord CreateOrganization(
            WorldState world,
            string name,
            OrganizationKind kind,
            EntityId hideoutRegionId,
            EntityId leaderId,
            long initialTreasury,
            int notoriety)
        {
            if (world == null) throw new ArgumentNullException(nameof(world));

            EntityId orgId = world.IdGenerator.Next(EntityKind.Organization);
            RogueOrganizationRecord org = new RogueOrganizationRecord
            {
                Id = orgId,
                Name = string.IsNullOrWhiteSpace(name) ? ("流浪结社-" + orgId.Sequence) : name.Trim(),
                Kind = kind,
                HideoutRegionId = hideoutRegionId.IsValid && world.Regions.ContainsKey(hideoutRegionId) ? hideoutRegionId : EntityId.None,
                LeaderCharacterId = EntityId.None,
                Treasury = Math.Max(0L, initialTreasury),
                Notoriety = ClampInt(notoriety, 0, 100),
                FoundedDay = world.CurrentDay,
                IsActive = true
            };

            world.Organizations[orgId] = org;

            if (leaderId.IsValid && world.Characters.TryGetValue(leaderId, out CharacterRecord leader) && leader.IsAlive)
            {
                EntityId oldOrgId = leader.OrganizationId;
                leader.OrganizationId = orgId;
                world.Index.OnCharacterOrganizationChanged(leaderId, oldOrgId, orgId);
                org.LeaderCharacterId = leaderId;
            }

            world.AddHistory(
                "OrganizationFounded",
                "独立组织【" + org.Name + "】（" + org.Kind.ToDisplayName() + "）建立。",
                org.Id,
                org.HideoutRegionId);
            return org;
        }

        public static bool DefectCharacter(
            WorldState world,
            EntityId characterId,
            EntityId targetOrganizationId,
            GlobalBalanceConfig balance,
            IEventBus eventBus,
            out string error)
        {
            error = string.Empty;
            if (world == null || balance == null)
            {
                error = "Invalid arguments.";
                return false;
            }

            if (!world.Characters.TryGetValue(characterId, out CharacterRecord ch) || !ch.IsAlive)
            {
                error = "Character does not exist or is deceased.";
                return false;
            }

            if (ch.IsRogue)
            {
                error = "Character is already a rogue ninja.";
                return false;
            }

            int ageYears = world.CurrentDate.CalculateAgeYears(ch.BirthDay);
            if (ageYears < 12)
            {
                error = "Character must be at least 12 years old to defect.";
                return false;
            }

            if (world.Index.IsCharacterOnMission(characterId))
            {
                error = "Character cannot defect while actively on a mission.";
                return false;
            }

            EntityId oldClanId = ch.ClanId;
            EntityId oldVillageId = ch.VillageId;
            EntityId oldRegionId = ch.RegionId;
            EntityId oldOrgId = ch.OrganizationId;

            // 1) 解除部门职务与受托代理
            VillageEconomySystem.ClearCharacterFromDepartmentHeads(world, characterId);
            ClearActiveDelegationForDefector(world, characterId, eventBus);

            // 2) 剥离忍族身份并处理族长/继承人交接
            ch.ClanId = EntityId.None;
            ch.ClanRole = ClanRole.None;
            ch.ClanFaction = ClanFactionType.None;
            ch.ClanLoyalty = 0;
            world.Index.OnCharacterClanChanged(characterId, oldClanId, EntityId.None);

            if (oldClanId.IsValid && world.Clans.TryGetValue(oldClanId, out ClanRecord oldClan))
            {
                bool wasLeader = oldClan.LeaderCharacterId == characterId;
                bool wasHeir = oldClan.HeirCharacterId == characterId;
                if (wasLeader)
                {
                    EntityId newLeaderId = ClanPoliticsSystem.SelectSuccessorByLaw(world, oldClan, characterId, balance);
                    oldClan.LeaderCharacterId = newLeaderId;
                    if (oldClan.HeirCharacterId == characterId || oldClan.HeirCharacterId == newLeaderId)
                    {
                        oldClan.HeirCharacterId = ClanPoliticsSystem.SelectSuccessorByLaw(world, oldClan, newLeaderId, balance);
                    }
                    oldClan.Stability = ClampInt(oldClan.Stability - 12, 0, 100);
                    ClanPoliticsSystem.SynchronizeClanRoles(world, oldClan);
                }
                else if (wasHeir)
                {
                    oldClan.HeirCharacterId = ClanPoliticsSystem.SelectSuccessorByLaw(world, oldClan, oldClan.LeaderCharacterId, balance);
                    ClanPoliticsSystem.SynchronizeClanRoles(world, oldClan);
                }
            }

            // 3) 剥离忍村归属并处理村长空缺
            ch.VillageId = EntityId.None;
            world.Index.OnCharacterVillageChanged(characterId, oldVillageId, EntityId.None);

            if (oldVillageId.IsValid && world.Villages.TryGetValue(oldVillageId, out VillageRecord oldVillage))
            {
                if (oldVillage.LeaderCharacterId == characterId)
                {
                    oldVillage.LeaderCharacterId = SelectVillageLeaderReplacement(world, oldVillage.Id, balance);
                }
            }

            // 4) 若为主控角色叛逃，撤销原组织权限并切回个人视角
            if (world.PlayerProfile.ControlledCharacterId == characterId)
            {
                if (oldClanId.IsValid)
                {
                    world.PlayerProfile.RevokePermission(oldClanId, PermissionScope.ClanManagement);
                }
                if (oldVillageId.IsValid)
                {
                    world.PlayerProfile.RevokePermission(oldVillageId, PermissionScope.VillageAdministration);
                    world.PlayerProfile.RevokePermission(oldVillageId, PermissionScope.VillageMilitary);
                    world.PlayerProfile.RevokePermission(oldVillageId, PermissionScope.VillageEconomy);
                    world.PlayerProfile.RevokePermission(oldVillageId, PermissionScope.VillageFull);
                }

                PlayerViewMode prevMode = world.PlayerProfile.CurrentViewMode;
                world.PlayerProfile.CurrentViewMode = PlayerViewMode.Personal;
                world.PlayerProfile.SelectedEntityId = characterId;
                if (prevMode != PlayerViewMode.Personal)
                {
                    eventBus?.Publish(new ViewModeChangedEvent(
                        world.CurrentDay, prevMode, PlayerViewMode.Personal, characterId));
                }
            }

            // 5) 设定叛忍与悬赏
            PowerEvaluation power = PowerRatingCalculator.Evaluate(ch, balance);
            long bounty = Math.Max(balance.BaseRogueBounty, balance.BaseRogueBounty * ((long)power.Rank + 1L));
            ch.IsRogue = true;
            ch.Bounty = bounty;
            world.Index.OnCharacterRogueStatusChanged(ch);

            // 6) 加入目标组织、首个活跃组织或新建叛忍结社
            RogueOrganizationRecord org = ResolveTargetOrganization(world, targetOrganizationId, oldRegionId);
            ch.OrganizationId = org.Id;
            world.Index.OnCharacterOrganizationChanged(characterId, oldOrgId, org.Id);

            if (!org.LeaderCharacterId.IsValid ||
                !world.Characters.TryGetValue(org.LeaderCharacterId, out CharacterRecord curLeader) ||
                !curLeader.IsAlive ||
                curLeader.OrganizationId != org.Id)
            {
                org.LeaderCharacterId = characterId;
            }
            org.Notoriety = ClampInt(org.Notoriety + 10, 0, 100);

            if (org.HideoutRegionId.IsValid)
            {
                ch.RegionId = org.HideoutRegionId;
                world.Index.OnCharacterRegionChanged(characterId, oldRegionId, org.HideoutRegionId);
            }

            ch.AddBiography(
                world.CurrentDay,
                "Defection",
                "叛离原阵营成为叛忍，加入【" + org.Name + "】，悬赏 " + bounty + " 两。",
                org.Id);
            world.AddHistory(
                "Defection",
                ch.Name + " 叛逃并加入【" + org.Name + "】，悬赏 " + bounty + " 两。",
                ch.Id,
                org.Id);

            eventBus?.Publish(new CharacterDefectedEvent(world.CurrentDay, ch.Id, oldVillageId, org.Id, bounty));
            return true;
        }

        public static bool ExecuteBountyHunt(
            WorldState world,
            EntityId hunterId,
            EntityId targetRogueId,
            GlobalBalanceConfig balance,
            IEventBus eventBus,
            out BountyHuntResult result,
            out string error)
        {
            result = null;
            error = string.Empty;
            if (world == null || balance == null)
            {
                error = "Invalid arguments.";
                return false;
            }

            if (hunterId == targetRogueId)
            {
                error = "Character cannot hunt themselves.";
                return false;
            }

            if (!world.Characters.TryGetValue(hunterId, out CharacterRecord hunter) || !hunter.IsAlive)
            {
                error = "Hunter does not exist or is deceased.";
                return false;
            }

            if (hunter.IsRogue)
            {
                error = "Rogue ninjas cannot accept official bounty hunts.";
                return false;
            }

            if (world.Index.IsCharacterOnMission(hunterId))
            {
                error = "Hunter is currently on a mission.";
                return false;
            }

            if (!hunter.Condition.CanTrain(balance) || hunter.Condition.Fatigue >= balance.FatigueWarningThreshold)
            {
                error = "Hunter is too injured or fatigued to pursue a bounty.";
                return false;
            }

            if (!world.Characters.TryGetValue(targetRogueId, out CharacterRecord target) || !target.IsAlive || !target.IsRogue)
            {
                error = "Target is not an active rogue ninja.";
                return false;
            }

            double hunterPower = PowerRatingCalculator.Evaluate(hunter, balance).Score;
            double targetPower = PowerRatingCalculator.Evaluate(target, balance).Score;

            bool succeeded;
            if (hunterPower >= targetPower * 1.45)
            {
                succeeded = true;
            }
            else if (targetPower >= hunterPower * 1.45)
            {
                succeeded = false;
            }
            else
            {
                double winChance = hunterPower / Math.Max(1.0, hunterPower + targetPower);
                if (winChance < 0.15) winChance = 0.15;
                if (winChance > 0.90) winChance = 0.90;
                DeterministicRng rng = DeterministicRng.DeriveSubStream(
                    world.Seed, hunterId, world.CurrentDay, BountyHuntSalt);
                succeeded = rng.NextDouble() < winChance;
            }

            hunter.Condition.Fatigue = ClampInt(hunter.Condition.Fatigue + 18, 0, balance.FatigueMax);

            string summary;
            long bountyEarned = 0L;
            if (succeeded)
            {
                long bounty = Math.Max(0L, target.Bounty);
                target.Bounty = 0L;
                bountyEarned = bounty;

                if (hunter.ClanId.IsValid && world.Clans.TryGetValue(hunter.ClanId, out ClanRecord hunterClan))
                {
                    long clanShare = (long)(bounty * balance.ClanMissionRewardShare);
                    long personalShare = bounty - clanShare;
                    hunterClan.Wealth += clanShare;
                    hunterClan.Reputation += 8;
                    hunter.Wealth += personalShare;
                }
                else
                {
                    hunter.Wealth += bounty;
                }

                hunter.CombatExperience += 45;
                EntityId targetOrgId = target.OrganizationId;

                LineageSystem.KillCharacter(world, targetRogueId, "被悬赏追剿伏诛", balance, eventBus);

                if (targetOrgId.IsValid && world.Organizations.TryGetValue(targetOrgId, out RogueOrganizationRecord org) &&
                    org.LeaderCharacterId == targetRogueId)
                {
                    RefreshOrganizationLeader(world, org, balance);
                }

                summary = hunter.Name + " 成功追剿叛忍 " + target.Name + "，领取赏金 " + bounty + " 两。";
                hunter.AddBiography(world.CurrentDay, "Bounty", summary, targetRogueId);
                world.AddHistory("BountyClaimed", summary, hunterId, targetRogueId);
                eventBus?.Publish(new BountyClaimedEvent(world.CurrentDay, hunterId, targetRogueId, bounty));
            }
            else
            {
                target.Bounty += 150L;
                if (target.OrganizationId.IsValid && world.Organizations.TryGetValue(target.OrganizationId, out RogueOrganizationRecord org))
                {
                    org.Notoriety = ClampInt(org.Notoriety + 5, 0, 100);
                }

                hunter.Condition.InjurySeverity = ClampInt(hunter.Condition.InjurySeverity + 25, 0, 100);
                summary = hunter.Name + " 追剿叛忍 " + target.Name + " 失利负伤，对方赏金升至 " + target.Bounty + " 两。";
                hunter.AddBiography(world.CurrentDay, "Bounty", summary, targetRogueId);
                world.AddHistory("BountyFailed", summary, hunterId, targetRogueId);
            }

            result = new BountyHuntResult
            {
                HunterId = hunterId,
                TargetRogueId = targetRogueId,
                Succeeded = succeeded,
                BountyEarned = bountyEarned,
                HunterPower = hunterPower,
                TargetPower = targetPower,
                Summary = summary
            };
            return true;
        }

        public static bool ExploreSecretRealm(
            WorldState world,
            EntityId explorerId,
            EntityId regionId,
            GlobalBalanceConfig balance,
            IEventBus eventBus,
            out SecretRealmOutcome outcome,
            out string error)
        {
            outcome = null;
            error = string.Empty;
            if (world == null || balance == null)
            {
                error = "Invalid arguments.";
                return false;
            }

            if (!world.Characters.TryGetValue(explorerId, out CharacterRecord explorer) || !explorer.IsAlive)
            {
                error = "Explorer does not exist or is deceased.";
                return false;
            }

            if (world.Index.IsCharacterOnMission(explorerId))
            {
                error = "Character cannot explore a secret realm while on a mission.";
                return false;
            }

            if (!explorer.Condition.CanTrain(balance) || explorer.Condition.Fatigue >= balance.FatigueWarningThreshold)
            {
                error = "Character is too injured or fatigued to explore a secret realm.";
                return false;
            }

            if (!world.Regions.TryGetValue(regionId, out RegionRecord region))
            {
                error = "Target region does not exist.";
                return false;
            }

            explorer.Condition.Fatigue = ClampInt(explorer.Condition.Fatigue + balance.SecretRealmExploreFatigueCost, 0, balance.FatigueMax);

            long saltDay = world.CurrentDay * 31L + regionId.Sequence;
            DeterministicRng rng = DeterministicRng.DeriveSubStream(world.Seed, explorerId, saltDay, SecretRealmSalt);
            int roll = rng.NextInt(0, 100);
            int luckBonus = Math.Min(20, (explorer.Attributes.Perception + region.ResourceRichness) / 8);
            int adjusted = roll + luckBonus;

            string encounterKind;
            long wealthGained = 0L;
            int combatExpGained = 0;
            long trainingProgressGained = 0L;
            int injuryDelta = 0;
            string summary;

            if (adjusted >= 65)
            {
                encounterKind = "Scroll";
                trainingProgressGained = 350L;
                combatExpGained = 25;
                wealthGained = 120L;
                explorer.TrainingProgress += trainingProgressGained;
                explorer.CombatExperience += combatExpGained;
                explorer.Wealth += wealthGained;
                summary = explorer.Name + " 探索 " + region.Name + " 秘境，寻获古卷手札（修炼 +" + trainingProgressGained + "，财富 +" + wealthGained + "）。";
            }
            else if (adjusted >= 30)
            {
                encounterKind = "Treasure";
                wealthGained = 200L + region.ResourceRichness * 3L;
                combatExpGained = 15;
                explorer.Wealth += wealthGained;
                explorer.CombatExperience += combatExpGained;
                summary = explorer.Name + " 探索 " + region.Name + " 秘境，搜得遗宝 " + wealthGained + " 两。";
            }
            else
            {
                encounterKind = "Trap";
                injuryDelta = 18;
                combatExpGained = 20;
                explorer.Condition.InjurySeverity = ClampInt(explorer.Condition.InjurySeverity + injuryDelta, 0, 100);
                explorer.CombatExperience += combatExpGained;
                summary = explorer.Name + " 探索 " + region.Name + " 秘境误触古老机关，负伤 " + injuryDelta + "。";
            }

            explorer.AddBiography(world.CurrentDay, "SecretRealm", summary, regionId);
            world.AddHistory("SecretRealmExplored", summary, explorerId, regionId);
            eventBus?.Publish(new SecretRealmExploredEvent(world.CurrentDay, explorerId, regionId, encounterKind, wealthGained));

            outcome = new SecretRealmOutcome
            {
                ExplorerId = explorerId,
                RegionId = regionId,
                EncounterKind = encounterKind,
                WealthGained = wealthGained,
                CombatExpGained = combatExpGained,
                TrainingProgressGained = trainingProgressGained,
                InjuryDelta = injuryDelta,
                Summary = summary
            };
            return true;
        }

        public static void ProcessMonthlyRogueActivity(
            WorldState world,
            GameDate date,
            GlobalBalanceConfig balance,
            IEventBus eventBus = null)
        {
            if (world == null || balance == null) return;

            // 1) 组织首领维护与高恶名月度袭扰
            List<EntityId> orgIds = WorldState.SortedKeys(world.Organizations);
            for (int i = 0; i < orgIds.Count; i++)
            {
                RogueOrganizationRecord org = world.Organizations[orgIds[i]];
                if (!org.IsActive) continue;

                int aliveMembers = RefreshOrganizationLeader(world, org, balance);
                if (aliveMembers > 0 &&
                    org.Notoriety >= balance.RogueRaidNotorietyThreshold &&
                    org.HideoutRegionId.IsValid &&
                    world.Regions.TryGetValue(org.HideoutRegionId, out RegionRecord region))
                {
                    region.Security = ClampInt(region.Security - 2, 0, 100);
                    org.Treasury += 120L;
                    org.Notoriety = ClampInt(org.Notoriety + 2, 0, 100);
                    world.AddHistory(
                        "RogueRaid",
                        "【" + org.Name + "】袭扰 " + region.Name + "，当地治安降至 " + region.Security + "。",
                        org.Id,
                        region.Id);
                }
            }

            // 2) 低忠诚且具野心/复仇性格的普通 NPC 月度叛逃判定
            List<EntityId> charIds = WorldState.SortedKeys(world.Characters);
            for (int i = 0; i < charIds.Count; i++)
            {
                CharacterRecord ch = world.Characters[charIds[i]];
                if (!ch.IsAlive || ch.IsRogue) continue;
                if (ch.Id == world.PlayerProfile.ControlledCharacterId) continue;
                if (!ch.ClanId.IsValid && !ch.VillageId.IsValid) continue;
                if (world.Index.IsCharacterOnMission(ch.Id)) continue;
                if (date.CalculateAgeYears(ch.BirthDay) < 16) continue;

                if (ch.ClanLoyalty > balance.DefectionLoyaltyThreshold) continue;
                if (!ch.Personality.HasTrait(PersonalityTrait.Ambitious) &&
                    !ch.Personality.HasTrait(PersonalityTrait.Vengeful))
                {
                    continue;
                }

                // 避免开局村长/族长无铺垫叛逃导致体系剧震
                if (ch.ClanRole == ClanRole.Leader) continue;
                if (ch.VillageId.IsValid && world.Villages.TryGetValue(ch.VillageId, out VillageRecord v) && v.LeaderCharacterId == ch.Id)
                {
                    continue;
                }

                DeterministicRng rng = DeterministicRng.DeriveSubStream(
                    world.Seed, ch.Id, date.TotalDays, MonthlyDefectionSalt);
                if (rng.NextDouble() < 0.12)
                {
                    DefectCharacter(world, ch.Id, EntityId.None, balance, eventBus, out _);
                }
            }
        }

        private static int RefreshOrganizationLeader(WorldState world, RogueOrganizationRecord org, GlobalBalanceConfig balance)
        {
            IReadOnlyList<EntityId> memberIds = world.Index.GetOrganizationMembers(org.Id);
            int aliveCount = 0;
            EntityId bestMemberId = EntityId.None;
            double bestScore = -1.0;
            bool currentLeaderValid = false;

            for (int i = 0; i < memberIds.Count; i++)
            {
                if (!world.Characters.TryGetValue(memberIds[i], out CharacterRecord m) || !m.IsAlive) continue;
                aliveCount++;
                if (m.Id == org.LeaderCharacterId)
                {
                    currentLeaderValid = true;
                }

                double score = PowerRatingCalculator.Evaluate(m, balance).Score;
                if (score > bestScore || (Math.Abs(score - bestScore) < 0.0001 && (!bestMemberId.IsValid || m.Id < bestMemberId)))
                {
                    bestScore = score;
                    bestMemberId = m.Id;
                }
            }

            if (aliveCount == 0)
            {
                org.LeaderCharacterId = EntityId.None;
            }
            else if (!currentLeaderValid)
            {
                org.LeaderCharacterId = bestMemberId;
            }

            return aliveCount;
        }

        private static RogueOrganizationRecord ResolveTargetOrganization(WorldState world, EntityId targetOrgId, EntityId fallbackRegionId)
        {
            if (targetOrgId.IsValid && world.Organizations.TryGetValue(targetOrgId, out RogueOrganizationRecord targetOrg) && targetOrg.IsActive)
            {
                return targetOrg;
            }

            List<EntityId> orgIds = WorldState.SortedKeys(world.Organizations);
            for (int i = 0; i < orgIds.Count; i++)
            {
                if (world.Organizations[orgIds[i]].IsActive)
                {
                    return world.Organizations[orgIds[i]];
                }
            }

            EntityId regionId = fallbackRegionId;
            if (!regionId.IsValid || !world.Regions.ContainsKey(regionId))
            {
                List<EntityId> regionIds = WorldState.SortedKeys(world.Regions);
                regionId = regionIds.Count > 0 ? regionIds[0] : EntityId.None;
            }

            return CreateOrganization(world, "幽影结社", OrganizationKind.RogueSyndicate, regionId, EntityId.None, 300L, 35);
        }

        private static void ClearActiveDelegationForDefector(WorldState world, EntityId defectorId, IEventBus eventBus)
        {
            for (int i = 0; i < world.PlayerProfile.Permissions.Count; i++)
            {
                ManagementPermission p = world.PlayerProfile.Permissions[i];
                if (p.IsDelegatedToNpc && p.DelegateCharacterId == defectorId)
                {
                    p.IsDelegatedToNpc = false;
                    p.DelegateCharacterId = EntityId.None;
                    world.AddHistory(
                        "DelegationReclaimed",
                        "受托人叛逃，系统自动收回 " + p.TargetEntityId + " 的 " + p.Scope + " 代理权。",
                        p.TargetEntityId,
                        defectorId);
                    eventBus?.Publish(new PermissionReclaimedEvent(
                        world.CurrentDay, p.TargetEntityId, p.Scope, defectorId, "受托人叛逃"));
                }
            }
        }

        private static EntityId SelectVillageLeaderReplacement(WorldState world, EntityId villageId, GlobalBalanceConfig balance)
        {
            IReadOnlyList<EntityId> residents = world.Index.GetVillageResidents(villageId);
            EntityId bestId = EntityId.None;
            double bestScore = -1.0;

            for (int i = 0; i < residents.Count; i++)
            {
                if (!world.Characters.TryGetValue(residents[i], out CharacterRecord r) || !r.IsAlive || r.IsRogue) continue;
                double score = (int)r.NinjaRank * 100.0 + PowerRatingCalculator.Evaluate(r, balance).Score;
                if (score > bestScore || (Math.Abs(score - bestScore) < 0.0001 && (!bestId.IsValid || r.Id < bestId)))
                {
                    bestScore = score;
                    bestId = r.Id;
                }
            }

            return bestId;
        }

        private static int ClampInt(int value, int min, int max)
        {
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }
    }
}
