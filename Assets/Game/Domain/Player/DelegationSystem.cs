using System;
using System.Collections.Generic;
using Nindoryu.Core.Common;
using Nindoryu.Core.EventBus;
using Nindoryu.Core.GameTime;
using Nindoryu.Domain.Characters;
using Nindoryu.Domain.Configs;
using Nindoryu.Domain.Missions;
using Nindoryu.Domain.Villages;
using Nindoryu.Domain.World;

namespace Nindoryu.Domain.Player
{
    /// <summary>
    /// 多视角权限委任托管与主控角色切换系统（单一事实来源：复用 PlayerProfile.Permissions）。
    /// 支持将忍族/忍村治理权委任给 NPC 代理执行，也支持在世家族成员/子女之间主动切换主控角色。
    /// </summary>
    public static class DelegationSystem
    {
        private static readonly TrainingType[] StewardTrainingCycle =
        {
            TrainingType.BodyConditioning,
            TrainingType.AgilityDrill,
            TrainingType.MentalFocus,
            TrainingType.ChakraRefining
        };

        public static bool DelegatePermission(
            WorldState world,
            EntityId targetEntityId,
            PermissionScope scope,
            EntityId delegateCharacterId,
            IEventBus eventBus,
            out string error)
        {
            error = string.Empty;
            if (world == null)
            {
                error = "World is null.";
                return false;
            }

            if (scope == PermissionScope.None || scope == PermissionScope.PersonalControl)
            {
                error = "Cannot delegate None or PersonalControl permission.";
                return false;
            }

            if (!world.PlayerProfile.HasPermission(targetEntityId, scope))
            {
                error = "Player does not hold requested permission to delegate.";
                return false;
            }

            if (!world.Characters.TryGetValue(delegateCharacterId, out CharacterRecord delChar) || !delChar.IsAlive)
            {
                error = "Delegate character does not exist or is deceased.";
                return false;
            }

            if (delegateCharacterId == world.PlayerProfile.ControlledCharacterId)
            {
                error = "Cannot delegate permission to currently controlled character.";
                return false;
            }

            if (scope == PermissionScope.ClanManagement)
            {
                if (!world.Clans.ContainsKey(targetEntityId) || delChar.ClanId != targetEntityId)
                {
                    error = "Clan steward must be a living member of the target clan.";
                    return false;
                }
            }
            else
            {
                if (!world.Villages.ContainsKey(targetEntityId) || delChar.VillageId != targetEntityId)
                {
                    error = "Village regent must be a living resident of the target village.";
                    return false;
                }
            }

            ManagementPermission entry = FindExactPermission(world.PlayerProfile, targetEntityId, scope);
            if (entry == null)
            {
                entry = new ManagementPermission
                {
                    TargetEntityId = targetEntityId,
                    Scope = scope
                };
                world.PlayerProfile.Permissions.Add(entry);
            }

            entry.IsDelegatedToNpc = true;
            entry.DelegateCharacterId = delegateCharacterId;

            delChar.AddBiography(world.CurrentDay, "Delegation", "受托代理 " + targetEntityId + " 的 " + scope + " 事务。", targetEntityId);
            world.AddHistory("Delegation", delChar.Name + " 受托代理 " + scope + " 事务。", targetEntityId, delegateCharacterId);
            eventBus?.Publish(new PermissionDelegatedEvent(world.CurrentDay, targetEntityId, scope, delegateCharacterId));
            return true;
        }

        public static bool ReclaimDelegatedPermission(
            WorldState world,
            EntityId targetEntityId,
            PermissionScope scope,
            string reason,
            IEventBus eventBus,
            out string error)
        {
            error = string.Empty;
            if (world == null)
            {
                error = "World is null.";
                return false;
            }

            ManagementPermission entry = FindExactPermission(world.PlayerProfile, targetEntityId, scope);
            if (entry == null || !entry.IsDelegatedToNpc)
            {
                error = "Permission is not currently delegated.";
                return false;
            }

            EntityId prevDelegate = entry.DelegateCharacterId;
            entry.IsDelegatedToNpc = false;
            entry.DelegateCharacterId = EntityId.None;

            string msg = string.IsNullOrWhiteSpace(reason) ? "玩家主动收回权限" : reason;
            eventBus?.Publish(new PermissionReclaimedEvent(world.CurrentDay, targetEntityId, scope, prevDelegate, msg));
            return true;
        }

        public static void ClearDeadDelegate(WorldState world, EntityId deceasedCharacterId, IEventBus eventBus = null)
        {
            if (world == null || !deceasedCharacterId.IsValid) return;

            for (int i = 0; i < world.PlayerProfile.Permissions.Count; i++)
            {
                ManagementPermission p = world.PlayerProfile.Permissions[i];
                if (p.IsDelegatedToNpc && p.DelegateCharacterId == deceasedCharacterId)
                {
                    p.IsDelegatedToNpc = false;
                    p.DelegateCharacterId = EntityId.None;
                    world.AddHistory(
                        "DelegationReclaimed",
                        "受托人辞世，系统自动收回 " + p.TargetEntityId + " 的 " + p.Scope + " 代理权。",
                        p.TargetEntityId,
                        deceasedCharacterId);
                    eventBus?.Publish(new PermissionReclaimedEvent(
                        world.CurrentDay, p.TargetEntityId, p.Scope, deceasedCharacterId, "受托人辞世"));
                }
            }
        }

        public static bool SwitchControlledCharacter(
            WorldState world,
            EntityId newCharacterId,
            IEventBus eventBus,
            out string error)
        {
            error = string.Empty;
            if (world == null)
            {
                error = "World is null.";
                return false;
            }

            EntityId prevHeroId = world.PlayerProfile.ControlledCharacterId;
            if (newCharacterId == prevHeroId)
            {
                error = "Already controlling this character.";
                return false;
            }

            if (!world.Characters.TryGetValue(newCharacterId, out CharacterRecord target) || !target.IsAlive)
            {
                error = "Target character does not exist or is deceased.";
                return false;
            }

            bool allowed = false;
            if (target.ClanId.IsValid && world.PlayerProfile.HasPermission(target.ClanId, PermissionScope.ClanManagement))
            {
                allowed = true;
            }
            else if (prevHeroId.IsValid && world.Characters.TryGetValue(prevHeroId, out CharacterRecord prevHero))
            {
                bool isDirectChild = target.FatherId == prevHeroId || target.MotherId == prevHeroId;
                bool isClanHeir = prevHero.ClanId.IsValid &&
                                  world.Clans.TryGetValue(prevHero.ClanId, out ClanRecord prevClan) &&
                                  prevClan.HeirCharacterId == newCharacterId;
                if (isDirectChild || isClanHeir)
                {
                    allowed = true;
                }
            }

            if (!allowed)
            {
                error = "Can only switch control to managed clan members, direct children, or clan heir.";
                return false;
            }

            if (prevHeroId.IsValid)
            {
                world.PlayerProfile.RevokePermission(prevHeroId, PermissionScope.PersonalControl);
            }

            world.PlayerProfile.ControlledCharacterId = newCharacterId;
            world.PlayerProfile.GrantPermission(newCharacterId, PermissionScope.PersonalControl);

            if (world.PlayerProfile.CurrentViewMode == PlayerViewMode.Personal)
            {
                world.PlayerProfile.SelectedEntityId = newCharacterId;
            }

            if (target.VillageId.IsValid)
            {
                WorldLodSystem.RebalanceSimulationTiers(world, target.VillageId);
            }

            // 如果新主控角色此前代理了某项权限，则自动解除代理避免自己代理自己
            for (int i = 0; i < world.PlayerProfile.Permissions.Count; i++)
            {
                ManagementPermission p = world.PlayerProfile.Permissions[i];
                if (p.IsDelegatedToNpc && p.DelegateCharacterId == newCharacterId)
                {
                    p.IsDelegatedToNpc = false;
                    p.DelegateCharacterId = EntityId.None;
                    eventBus?.Publish(new PermissionReclaimedEvent(
                        world.CurrentDay, p.TargetEntityId, p.Scope, newCharacterId, "受托人晋升为主控角色"));
                }
            }

            target.AddBiography(world.CurrentDay, "Legacy", "成为玩家当前主控角色。", prevHeroId);
            world.AddHistory("HeroSwitched", "主控视角切换：" + prevHeroId + " → " + target.Name + "。", prevHeroId, newCharacterId);
            eventBus?.Publish(new ControlledCharacterSwitchedEvent(world.CurrentDay, prevHeroId, newCharacterId));
            return true;
        }

        public static void ProcessMonthlyDelegatedGovernance(
            WorldState world,
            GameDate date,
            GlobalBalanceConfig balance,
            MissionCatalog missions,
            IEventBus eventBus = null)
        {
            if (world == null || balance == null) return;

            List<ManagementPermission> delegated = new List<ManagementPermission>();
            for (int i = 0; i < world.PlayerProfile.Permissions.Count; i++)
            {
                ManagementPermission p = world.PlayerProfile.Permissions[i];
                if (p.IsDelegatedToNpc)
                {
                    delegated.Add(p);
                }
            }

            if (delegated.Count == 0) return;

            delegated.Sort((a, b) =>
            {
                int idCmp = a.TargetEntityId.CompareTo(b.TargetEntityId);
                return idCmp != 0 ? idCmp : ((int)a.Scope).CompareTo((int)b.Scope);
            });

            for (int i = 0; i < delegated.Count; i++)
            {
                ManagementPermission p = delegated[i];
                if (!p.IsDelegatedToNpc) continue;

                if (!world.Characters.TryGetValue(p.DelegateCharacterId, out CharacterRecord delChar) || !delChar.IsAlive)
                {
                    ReclaimDelegatedPermission(world, p.TargetEntityId, p.Scope, "受托人无效或已辞世", eventBus, out _);
                    continue;
                }

                if (p.Scope == PermissionScope.ClanManagement)
                {
                    if (!world.Clans.TryGetValue(p.TargetEntityId, out ClanRecord clan) || delChar.ClanId != clan.Id)
                    {
                        ReclaimDelegatedPermission(world, p.TargetEntityId, p.Scope, "受托人已脱离本族", eventBus, out _);
                        continue;
                    }

                    RunClanSteward(world, date, clan, delChar, balance, missions, eventBus);
                }
                else
                {
                    if (!world.Villages.TryGetValue(p.TargetEntityId, out VillageRecord village) || delChar.VillageId != village.Id)
                    {
                        ReclaimDelegatedPermission(world, p.TargetEntityId, p.Scope, "受托人已离开本村", eventBus, out _);
                        continue;
                    }

                    RunVillageRegent(world, village, delChar, p.Scope, balance, eventBus);
                }
            }
        }

        private static void RunClanSteward(
            WorldState world,
            GameDate date,
            ClanRecord clan,
            CharacterRecord steward,
            GlobalBalanceConfig balance,
            MissionCatalog missions,
            IEventBus eventBus)
        {
            EntityId heroId = world.PlayerProfile.ControlledCharacterId;
            IReadOnlyList<EntityId> memberIds = world.Index.GetClanMembers(clan.Id);

            // 1) 性格驱动私心：自私且低忠诚管家可能克扣 50 资金（总财富严格守恒）
            if (steward.Personality.HasTrait(PersonalityTrait.Selfish) &&
                steward.ClanLoyalty < 50 &&
                clan.Wealth >= 300)
            {
                clan.Wealth -= 50;
                steward.Wealth += 50;
                clan.Stability = Math.Max(0, clan.Stability - 1);
                eventBus?.Publish(new DelegatedActionExecutedEvent(
                    world.CurrentDay, steward.Id, clan.Id, PermissionScope.ClanManagement,
                    steward.Name + " 私自克扣家族资金 50。"));
            }

            // 2) 低稳定度安抚：向本族忠诚最低的非族长成员发放 100 津贴
            if (clan.Stability < 55 && clan.Wealth >= 100)
            {
                CharacterRecord lowest = null;
                for (int i = 0; i < memberIds.Count; i++)
                {
                    CharacterRecord m = world.Characters[memberIds[i]];
                    if (!m.IsAlive || m.Id == clan.LeaderCharacterId) continue;
                    if (lowest == null || m.ClanLoyalty < lowest.ClanLoyalty)
                    {
                        lowest = m;
                    }
                }

                if (lowest != null)
                {
                    clan.Wealth -= 100;
                    lowest.Wealth += 100;
                    lowest.ClanLoyalty = Math.Min(100, lowest.ClanLoyalty + balance.AllowanceLoyaltyPer100Wealth);
                    eventBus?.Publish(new DelegatedActionExecutedEvent(
                        world.CurrentDay, steward.Id, clan.Id, PermissionScope.ClanManagement,
                        "安抚族人：向 " + lowest.Name + " 发放津贴 100。"));
                }
            }

            // 3) 自主派遣 D/C 级任务（跳过玩家主控角色）
            if (steward.ClanLoyalty >= 40 && missions != null && clan.VillageId.IsValid)
            {
                List<EntityId> squad = new List<EntityId>();
                for (int i = 0; i < memberIds.Count; i++)
                {
                    CharacterRecord m = world.Characters[memberIds[i]];
                    if (!m.IsAlive || m.Id == heroId) continue;
                    if (world.Index.IsCharacterOnMission(m.Id) || !m.Condition.CanTrain(balance) || m.Condition.Fatigue >= 55) continue;
                    squad.Add(m.Id);
                    if (squad.Count >= 2) break;
                }

                if (squad.Count >= 2)
                {
                    IReadOnlyList<EntityId> vMissions = world.Index.GetVillageMissions(clan.VillageId);
                    for (int i = 0; i < vMissions.Count; i++)
                    {
                        MissionRecord m = world.Missions[vMissions[i]];
                        if (m.Status != MissionStatus.Available || m.Rank > MissionRank.C) continue;
                        if (MissionSystem.AssignSquad(world, m.Id, squad, clan.Id, MissionResolutionMode.AutoResolve, missions, balance, out _))
                        {
                            eventBus?.Publish(new DelegatedActionExecutedEvent(
                                world.CurrentDay, steward.Id, clan.Id, PermissionScope.ClanManagement,
                                "代理派遣小队执行任务：" + m.Title));
                            break;
                        }
                    }
                }
            }

            // 4) 为最多 3 名空闲健康族人排入修炼（绝不覆盖玩家主控角色）
            int trained = 0;
            for (int i = 0; i < memberIds.Count && trained < 3; i++)
            {
                CharacterRecord m = world.Characters[memberIds[i]];
                if (!m.IsAlive || m.Id == heroId) continue;
                if (world.Index.IsCharacterOnMission(m.Id) || !m.Condition.CanTrain(balance) || m.Condition.Fatigue >= 55 || m.TrainingQueue.Count > 0) continue;

                TrainingType type = StewardTrainingCycle[((int)date.TotalDays + i) % StewardTrainingCycle.Length];
                TrainingTask task = new TrainingTask(type, 3, TrainingIntensity.Normal);
                if (TrainingSystem.EnqueueTask(m, task, world, balance, null, out _))
                {
                    trained++;
                }
            }

            if (trained > 0)
            {
                eventBus?.Publish(new DelegatedActionExecutedEvent(
                    world.CurrentDay, steward.Id, clan.Id, PermissionScope.ClanManagement,
                    "代理为 " + trained + " 名族人安排了日常修炼。"));
            }
        }

        private static void RunVillageRegent(
            WorldState world,
            VillageRecord village,
            CharacterRecord regent,
            PermissionScope scope,
            GlobalBalanceConfig balance,
            IEventBus eventBus)
        {
            village.EnsureDepartments();
            bool hasEcon = scope == PermissionScope.VillageEconomy || scope == PermissionScope.VillageFull;
            bool hasAdmin = scope == PermissionScope.VillageAdministration || scope == PermissionScope.VillageFull;
            bool hasMil = scope == PermissionScope.VillageMilitary || scope == PermissionScope.VillageFull;

            if (hasEcon)
            {
                if (village.Treasury < 2000 && village.TaxRatePermille < 140)
                {
                    int next = Math.Min(balance.MaxTaxRatePermille, village.TaxRatePermille + 10);
                    if (VillageEconomySystem.SetVillageTaxRate(world, village.Id, next, balance, eventBus, out _))
                    {
                        eventBus?.Publish(new DelegatedActionExecutedEvent(
                            world.CurrentDay, regent.Id, village.Id, scope, "村库紧张，代理上调税率至 " + next + "‰。"));
                    }
                }
                else if (village.Treasury > 8000 &&
                         (regent.Personality.HasTrait(PersonalityTrait.Gentle) || regent.Personality.HasTrait(PersonalityTrait.Loyal)) &&
                         village.TaxRatePermille > 90)
                {
                    int next = Math.Max(balance.MinTaxRatePermille, village.TaxRatePermille - 10);
                    if (VillageEconomySystem.SetVillageTaxRate(world, village.Id, next, balance, eventBus, out _))
                    {
                        eventBus?.Publish(new DelegatedActionExecutedEvent(
                            world.CurrentDay, regent.Id, village.Id, scope, "村库充盈，代理减税至 " + next + "‰ 安抚民生。"));
                    }
                }

                TryUpgradeIfAffluent(world, village, regent, scope, VillageDepartmentType.Economy, balance, eventBus);
            }

            if (hasAdmin)
            {
                FillVacantDepartmentHeads(world, village, regent, scope, eventBus);
                if (!TryUpgradeIfAffluent(world, village, regent, scope, VillageDepartmentType.Research, balance, eventBus))
                {
                    TryUpgradeIfAffluent(world, village, regent, scope, VillageDepartmentType.Administration, balance, eventBus);
                }
            }

            if (hasMil)
            {
                TryUpgradeIfAffluent(world, village, regent, scope, VillageDepartmentType.Military, balance, eventBus);
            }
        }

        private static bool TryUpgradeIfAffluent(
            WorldState world,
            VillageRecord village,
            CharacterRecord regent,
            PermissionScope scope,
            VillageDepartmentType deptType,
            GlobalBalanceConfig balance,
            IEventBus eventBus)
        {
            VillageDepartmentState dept = village.GetDepartment(deptType);
            if (dept.Level >= balance.MaxDepartmentLevel) return false;

            long cost = balance.DepartmentUpgradeBaseCost * dept.Level;
            if (village.Treasury < cost + 3000) return false;

            if (VillageEconomySystem.UpgradeDepartment(world, village.Id, deptType, balance, eventBus, out _))
            {
                eventBus?.Publish(new DelegatedActionExecutedEvent(
                    world.CurrentDay, regent.Id, village.Id, scope,
                    "代理拨款升级" + deptType.ToDisplayName() + "至 Lv." + dept.Level + "。"));
                return true;
            }
            return false;
        }

        private static void FillVacantDepartmentHeads(
            WorldState world,
            VillageRecord village,
            CharacterRecord regent,
            PermissionScope scope,
            IEventBus eventBus)
        {
            for (int d = 0; d < village.Departments.Count; d++)
            {
                VillageDepartmentState dept = village.Departments[d];
                if (dept.HeadCharacterId.IsValid &&
                    world.Characters.TryGetValue(dept.HeadCharacterId, out CharacterRecord curHead) &&
                    curHead.IsAlive &&
                    curHead.VillageId == village.Id)
                {
                    continue;
                }

                EntityId candidate = FindFreeResidentForDepartment(world, village);
                if (candidate.IsValid &&
                    VillageEconomySystem.AppointDepartmentHead(world, village.Id, dept.DepartmentType, candidate, eventBus, out _))
                {
                    eventBus?.Publish(new DelegatedActionExecutedEvent(
                        world.CurrentDay, regent.Id, village.Id, scope,
                        "代理补任" + dept.DepartmentType.ToDisplayName() + "部长：" + world.Characters[candidate].Name));
                }
            }
        }

        private static EntityId FindFreeResidentForDepartment(WorldState world, VillageRecord village)
        {
            HashSet<EntityId> occupied = new HashSet<EntityId>();
            for (int i = 0; i < village.Departments.Count; i++)
            {
                if (village.Departments[i].HeadCharacterId.IsValid)
                {
                    occupied.Add(village.Departments[i].HeadCharacterId);
                }
            }

            IReadOnlyList<EntityId> residents = world.Index.GetVillageResidents(village.Id);
            EntityId bestId = EntityId.None;
            int bestRank = -1;
            for (int i = 0; i < residents.Count; i++)
            {
                EntityId id = residents[i];
                if (id == village.LeaderCharacterId || occupied.Contains(id)) continue;
                CharacterRecord ch = world.Characters[id];
                if (!ch.IsAlive) continue;
                if ((int)ch.NinjaRank > bestRank || ((int)ch.NinjaRank == bestRank && (!bestId.IsValid || id < bestId)))
                {
                    bestRank = (int)ch.NinjaRank;
                    bestId = id;
                }
            }
            return bestId;
        }

        private static ManagementPermission FindExactPermission(PlayerProfile profile, EntityId targetEntityId, PermissionScope scope)
        {
            for (int i = 0; i < profile.Permissions.Count; i++)
            {
                ManagementPermission p = profile.Permissions[i];
                if (p.TargetEntityId == targetEntityId && p.Scope == scope)
                {
                    return p;
                }
            }
            return null;
        }
    }
}
