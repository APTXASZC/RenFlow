using System;
using System.Collections.Generic;
using Nindoryu.Core.Common;
using Nindoryu.Core.EventBus;
using Nindoryu.Core.GameTime;
using Nindoryu.Core.Random;
using Nindoryu.Domain.Characters;
using Nindoryu.Domain.Configs;
using Nindoryu.Domain.Villages;
using Nindoryu.Domain.World;

namespace Nindoryu.Domain.Diplomacy
{
    /// <summary>
    /// 忍村外交关系与战争演进系统：
    /// 管理双边关系、同盟/停战/宣战/媾和、军力对比、厌战度、边境冲突与领土归属变更。
    /// 单一事实来源原则：双边外交仅于 WorldState.Diplomacy 存储一份。
    /// </summary>
    public static class DiplomacySystem
    {
        private const uint MonthlyDiplomacySalt = 0x4449504Cu;
        private const uint MonthlyWarSalt = 0x57415253u;
        private const long EnvoyCost = 200L;
        private const int EnvoyRelationBoost = 15;
        private const int WarScoreConsumeOnAnnex = 25;
        private const int DecisiveWarScore = 85;
        private const long MaxWarReparations = 1000L;

        public static DiplomaticRelationRecord GetOrCreateRelation(WorldState world, EntityId villageA, EntityId villageB)
        {
            if (world == null) throw new ArgumentNullException(nameof(world));
            string key = DiplomaticRelationRecord.BuildPairKey(villageA, villageB, out EntityId low, out EntityId high);
            if (world.Diplomacy.TryGetValue(key, out DiplomaticRelationRecord existing))
            {
                return existing;
            }

            DiplomaticRelationRecord created = new DiplomaticRelationRecord
            {
                PairKey = key,
                VillageAId = low,
                VillageBId = high,
                Stance = DiplomaticStance.Neutral,
                RelationScore = 0,
                TruceUntilDay = -1,
                LastChangedDay = world.CurrentDay
            };
            world.Diplomacy[key] = created;
            return created;
        }

        public static DiplomaticRelationRecord ModifyRelation(
            WorldState world,
            EntityId villageA,
            EntityId villageB,
            int delta,
            IEventBus eventBus = null)
        {
            DiplomaticRelationRecord rec = GetOrCreateRelation(world, villageA, villageB);
            DiplomaticStance prevStance = rec.Stance;
            rec.RelationScore = ClampInt(rec.RelationScore + delta, -100, 100);
            rec.LastChangedDay = world.CurrentDay;

            if (rec.Stance != DiplomaticStance.Allied &&
                rec.Stance != DiplomaticStance.AtWar &&
                rec.Stance != DiplomaticStance.Truce)
            {
                if (rec.RelationScore >= 30) rec.Stance = DiplomaticStance.Friendly;
                else if (rec.RelationScore <= -30) rec.Stance = DiplomaticStance.Rival;
                else rec.Stance = DiplomaticStance.Neutral;
            }

            if (rec.Stance != prevStance)
            {
                eventBus?.Publish(new DiplomaticStanceChangedEvent(
                    world.CurrentDay, rec.VillageAId, rec.VillageBId, prevStance, rec.Stance));
            }

            return rec;
        }

        public static bool SendDiplomaticEnvoy(
            WorldState world,
            EntityId senderVillageId,
            EntityId targetVillageId,
            IEventBus eventBus,
            out string error)
        {
            error = string.Empty;
            if (world == null) { error = "World is null."; return false; }
            if (senderVillageId == targetVillageId) { error = "Cannot send envoy to self."; return false; }
            if (!world.Villages.TryGetValue(senderVillageId, out VillageRecord sender)) { error = "Sender village not found."; return false; }
            if (!world.Villages.ContainsKey(targetVillageId)) { error = "Target village not found."; return false; }

            DiplomaticRelationRecord rel = GetOrCreateRelation(world, senderVillageId, targetVillageId);
            if (rel.Stance == DiplomaticStance.AtWar)
            {
                error = "Cannot send diplomatic envoy while at war.";
                return false;
            }

            if (sender.Treasury < EnvoyCost)
            {
                error = "Insufficient treasury for envoy (need " + EnvoyCost + ").";
                return false;
            }

            sender.Treasury -= EnvoyCost;
            ModifyRelation(world, senderVillageId, targetVillageId, EnvoyRelationBoost, eventBus);
            return true;
        }

        public static bool FormAlliance(
            WorldState world,
            EntityId villageA,
            EntityId villageB,
            GlobalBalanceConfig balance,
            IEventBus eventBus,
            out string error)
        {
            error = string.Empty;
            if (world == null || balance == null) { error = "Invalid arguments."; return false; }
            if (villageA == villageB) { error = "Village cannot ally itself."; return false; }
            if (!world.Villages.TryGetValue(villageA, out VillageRecord va) ||
                !world.Villages.TryGetValue(villageB, out VillageRecord vb))
            {
                error = "Village not found.";
                return false;
            }

            DiplomaticRelationRecord rel = GetOrCreateRelation(world, villageA, villageB);
            if (rel.Stance == DiplomaticStance.AtWar) { error = "Cannot ally while at war."; return false; }
            if (rel.Stance == DiplomaticStance.Allied) { error = "Villages are already allied."; return false; }
            if (rel.RelationScore < balance.AllianceRelationThreshold)
            {
                error = "Relation score must be at least " + balance.AllianceRelationThreshold + " to form an alliance.";
                return false;
            }

            DiplomaticStance prev = rel.Stance;
            rel.Stance = DiplomaticStance.Allied;
            rel.TruceUntilDay = -1;
            rel.LastChangedDay = world.CurrentDay;

            world.AddHistory("Alliance", va.Name + " 与 " + vb.Name + " 缔结同盟。", va.Id, vb.Id);
            eventBus?.Publish(new DiplomaticStanceChangedEvent(world.CurrentDay, rel.VillageAId, rel.VillageBId, prev, rel.Stance));
            return true;
        }

        public static bool DeclareWar(
            WorldState world,
            EntityId attackerId,
            EntityId defenderId,
            GlobalBalanceConfig balance,
            IEventBus eventBus,
            out WarRecord war,
            out string error)
        {
            war = null;
            error = string.Empty;
            if (world == null || balance == null) { error = "Invalid arguments."; return false; }
            if (attackerId == defenderId) { error = "Village cannot declare war on itself."; return false; }
            if (!world.Villages.TryGetValue(attackerId, out VillageRecord attacker) ||
                !world.Villages.TryGetValue(defenderId, out VillageRecord defender))
            {
                error = "Village not found.";
                return false;
            }

            DiplomaticRelationRecord rel = GetOrCreateRelation(world, attackerId, defenderId);
            if (rel.Stance == DiplomaticStance.Allied) { error = "Cannot declare war on an ally."; return false; }
            if (rel.Stance == DiplomaticStance.AtWar) { error = "Already at war."; return false; }
            if (rel.Stance == DiplomaticStance.Truce && world.CurrentDay < rel.TruceUntilDay)
            {
                error = "Cannot declare war during active truce (until day " + rel.TruceUntilDay + ").";
                return false;
            }
            if (rel.RelationScore > balance.WarDeclareRelationCap)
            {
                error = "Relation score is too high to declare war (must be <= " + balance.WarDeclareRelationCap + ").";
                return false;
            }

            DiplomaticStance prevStance = rel.Stance;
            rel.Stance = DiplomaticStance.AtWar;
            rel.TruceUntilDay = -1;
            rel.RelationScore = Math.Min(rel.RelationScore, -60);
            rel.LastChangedDay = world.CurrentDay;

            war = new WarRecord
            {
                Id = world.IdGenerator.Next(EntityKind.War),
                AttackerVillageId = attackerId,
                DefenderVillageId = defenderId,
                StartedDay = world.CurrentDay,
                EndedDay = -1,
                IsActive = true,
                WarScore = 0,
                AttackerExhaustion = 0,
                DefenderExhaustion = 0
            };
            world.Wars[war.Id] = war;

            world.AddHistory("WarDeclared", attacker.Name + " 向 " + defender.Name + " 正式宣战。", attacker.Id, defender.Id);
            eventBus?.Publish(new DiplomaticStanceChangedEvent(world.CurrentDay, rel.VillageAId, rel.VillageBId, prevStance, DiplomaticStance.AtWar));
            eventBus?.Publish(new WarDeclaredEvent(world.CurrentDay, war.Id, attackerId, defenderId));
            return true;
        }

        public static bool MakePeace(
            WorldState world,
            EntityId warId,
            GlobalBalanceConfig balance,
            IEventBus eventBus,
            out string error)
        {
            error = string.Empty;
            if (world == null || balance == null) { error = "Invalid arguments."; return false; }
            if (!world.Wars.TryGetValue(warId, out WarRecord war) || !war.IsActive)
            {
                error = "Active war not found.";
                return false;
            }

            VillageRecord attacker = world.Villages[war.AttackerVillageId];
            VillageRecord defender = world.Villages[war.DefenderVillageId];

            war.IsActive = false;
            war.EndedDay = world.CurrentDay;

            EntityId winnerId = EntityId.None;
            EntityId loserId = EntityId.None;
            long reparations = 0;

            if (war.WarScore >= 20)
            {
                winnerId = attacker.Id;
                loserId = defender.Id;
                reparations = Math.Min(defender.Treasury / 4L, MaxWarReparations);
                defender.Treasury -= reparations;
                attacker.Treasury += reparations;
                war.OutcomeSummary = attacker.Name + " 战胜 " + defender.Name + "，获赔款 " + reparations + "。";
            }
            else if (war.WarScore <= -20)
            {
                winnerId = defender.Id;
                loserId = attacker.Id;
                reparations = Math.Min(attacker.Treasury / 4L, MaxWarReparations);
                attacker.Treasury -= reparations;
                defender.Treasury += reparations;
                war.OutcomeSummary = defender.Name + " 击退 " + attacker.Name + "，获赔款 " + reparations + "。";
            }
            else
            {
                war.OutcomeSummary = attacker.Name + " 与 " + defender.Name + " 达成无条件停战。";
            }

            DiplomaticRelationRecord rel = GetOrCreateRelation(world, attacker.Id, defender.Id);
            DiplomaticStance prevStance = rel.Stance;
            rel.Stance = DiplomaticStance.Truce;
            rel.TruceUntilDay = world.CurrentDay + balance.TruceDurationDays;
            rel.RelationScore = ClampInt(rel.RelationScore + 25, -100, 100);
            rel.LastChangedDay = world.CurrentDay;

            world.AddHistory("WarEnded", war.OutcomeSummary, war.Id, winnerId);
            eventBus?.Publish(new DiplomaticStanceChangedEvent(world.CurrentDay, rel.VillageAId, rel.VillageBId, prevStance, DiplomaticStance.Truce));
            eventBus?.Publish(new WarEndedEvent(world.CurrentDay, war.Id, winnerId, loserId, war.WarScore));
            return true;
        }

        public static bool TransferRegionOwnership(
            WorldState world,
            EntityId regionId,
            EntityId newOwnerVillageId,
            IEventBus eventBus = null)
        {
            if (world == null || !world.Regions.TryGetValue(regionId, out RegionRecord region)) return false;
            if (!world.Villages.TryGetValue(newOwnerVillageId, out VillageRecord newOwner)) return false;
            if (region.OwnerVillageId == newOwnerVillageId) return false;

            // 保护各忍村驻地主城不被直接吞并
            if (region.OwnerVillageId.IsValid &&
                world.Villages.TryGetValue(region.OwnerVillageId, out VillageRecord oldOwner) &&
                oldOwner.RegionId == regionId)
            {
                return false;
            }

            EntityId oldVillageId = region.OwnerVillageId;
            EntityId oldCountryId = region.CountryId;
            EntityId newCountryId = newOwner.CountryId;

            region.OwnerVillageId = newOwnerVillageId;
            region.CountryId = newCountryId;
            region.Security = Math.Max(15, region.Security - 15);
            world.Index.OnRegionOwnershipChanged(regionId, oldVillageId, newOwnerVillageId, oldCountryId, newCountryId);

            world.AddHistory("TerritoryCaptured", region.Name + " 归入 " + newOwner.Name + " 辖下。", regionId, newOwnerVillageId);
            eventBus?.Publish(new RegionOwnershipChangedEvent(world.CurrentDay, regionId, oldVillageId, newOwnerVillageId));
            return true;
        }

        public static int ComputeVillageMilitaryStrength(WorldState world, EntityId villageId, GlobalBalanceConfig balance)
        {
            if (world == null || balance == null || !world.Villages.TryGetValue(villageId, out VillageRecord village))
            {
                return 0;
            }

            double powerSum = 0.0;
            IReadOnlyList<EntityId> residents = world.Index.GetVillageResidents(villageId);
            for (int i = 0; i < residents.Count; i++)
            {
                CharacterRecord ch = world.Characters[residents[i]];
                if (!ch.IsAlive || ch.SocialRole != SocialIdentity.Ninja) continue;
                powerSum += PowerRatingCalculator.Evaluate(ch, balance).Score;
            }

            village.EnsureDepartments();
            VillageDepartmentState milDept = village.GetDepartment(VillageDepartmentType.Military);
            double milMult = 1.0 + ((milDept.Level - 1) * 0.15) + ((milDept.EfficiencyPercent - 100) / 500.0);
            if (milMult < 0.80) milMult = 0.80;

            long treasuryBonus = Math.Min(1000L, village.Treasury / 20L);
            VillagePopulationPool pool = village.PopulationPool;
            double reservePower = pool != null
                ? ((pool.ReserveGenin * 1.0) + (pool.ReserveChunin * 2.5) + (pool.ReserveJonin * 6.0)) * (Math.Max(20, pool.AverageReadiness) / 100.0)
                : 0.0;
            return Math.Max(10, (int)Math.Round(((powerSum + reservePower) * milMult) + treasuryBonus, MidpointRounding.AwayFromZero));
        }

        public static bool IsVillageAtWar(WorldState world, EntityId villageId)
        {
            foreach (WarRecord war in world.Wars.Values)
            {
                if (war.IsActive && (war.AttackerVillageId == villageId || war.DefenderVillageId == villageId))
                {
                    return true;
                }
            }
            return false;
        }

        public static void ProcessMonthlyDiplomacyAndWars(
            WorldState world,
            GameDate date,
            GlobalBalanceConfig balance,
            IEventBus eventBus = null)
        {
            if (world == null || balance == null) return;

            // 1) 检查停战协议到期
            List<string> dipKeys = new List<string>(world.Diplomacy.Keys);
            dipKeys.Sort(StringComparer.Ordinal);
            for (int i = 0; i < dipKeys.Count; i++)
            {
                DiplomaticRelationRecord rel = world.Diplomacy[dipKeys[i]];
                if (rel.Stance == DiplomaticStance.Truce && rel.TruceUntilDay >= 0 && date.TotalDays >= rel.TruceUntilDay)
                {
                    DiplomaticStance next = rel.RelationScore <= -30 ? DiplomaticStance.Rival : DiplomaticStance.Neutral;
                    rel.Stance = next;
                    rel.TruceUntilDay = -1;
                    rel.LastChangedDay = date.TotalDays;
                    eventBus?.Publish(new DiplomaticStanceChangedEvent(date.TotalDays, rel.VillageAId, rel.VillageBId, DiplomaticStance.Truce, next));
                }
            }

            // 2) 推演进行中战争
            List<EntityId> warIds = WorldState.SortedKeys(world.Wars);
            for (int i = 0; i < warIds.Count; i++)
            {
                WarRecord war = world.Wars[warIds[i]];
                if (!war.IsActive) continue;

                VillageRecord attacker = world.Villages[war.AttackerVillageId];
                VillageRecord defender = world.Villages[war.DefenderVillageId];

                // 扣除月度战争军费
                long attCost = Math.Min(attacker.Treasury, balance.WarMonthlyTreasuryCost);
                attacker.Treasury -= attCost;
                long defCost = Math.Min(defender.Treasury, balance.WarMonthlyTreasuryCost);
                defender.Treasury -= defCost;

                war.AttackerExhaustion = ClampInt(war.AttackerExhaustion + (attCost < balance.WarMonthlyTreasuryCost ? 12 : 6), 0, 100);
                war.DefenderExhaustion = ClampInt(war.DefenderExhaustion + (defCost < balance.WarMonthlyTreasuryCost ? 12 : 6), 0, 100);

                int attStr = ComputeVillageMilitaryStrength(world, attacker.Id, balance);
                int defStr = ComputeVillageMilitaryStrength(world, defender.Id, balance);
                DeterministicRng subRng = DeterministicRng.DeriveSubStream(world.Seed, war.Id, date.TotalDays, MonthlyWarSalt);

                double ratio = (double)attStr / Math.Max(1, attStr + defStr);
                double roll = subRng.NextDouble();
                int scoreDelta;
                if (roll < ratio + 0.08)
                {
                    scoreDelta = subRng.NextInt(8, 20);
                }
                else if (roll > ratio - 0.08)
                {
                    scoreDelta = -subRng.NextInt(8, 20);
                }
                else
                {
                    scoreDelta = subRng.NextInt(-5, 6);
                }

                war.WarScore = ClampInt(war.WarScore + scoreDelta, -100, 100);

                // 战分达到阈值时尝试夺取对方相邻非驻地边境区域
                if (war.WarScore >= balance.WarScoreAnnexThreshold)
                {
                    EntityId targetRegion = FindCapturableBorderRegion(world, defender.Id, attacker.Id);
                    if (targetRegion.IsValid && TransferRegionOwnership(world, targetRegion, attacker.Id, eventBus))
                    {
                        war.RegionsCapturedByAttacker++;
                        war.WarScore = ClampInt(war.WarScore - WarScoreConsumeOnAnnex, -100, 100);
                    }
                }
                else if (war.WarScore <= -balance.WarScoreAnnexThreshold)
                {
                    EntityId targetRegion = FindCapturableBorderRegion(world, attacker.Id, defender.Id);
                    if (targetRegion.IsValid && TransferRegionOwnership(world, targetRegion, defender.Id, eventBus))
                    {
                        war.RegionsCapturedByDefender++;
                        war.WarScore = ClampInt(war.WarScore + WarScoreConsumeOnAnnex, -100, 100);
                    }
                }

                // 决定性胜利或双方精疲力竭时自动媾和
                bool exhausted = war.AttackerExhaustion >= balance.WarExhaustionAutoPeaceThreshold &&
                                 war.DefenderExhaustion >= balance.WarExhaustionAutoPeaceThreshold;
                if (Math.Abs(war.WarScore) >= DecisiveWarScore || exhausted)
                {
                    MakePeace(world, war.Id, balance, eventBus, out _);
                }
            }

            // 3) 非玩家受控忍村间的缓慢关系波动与低概率自发摩擦
            EntityId playerVillageId = EntityId.None;
            if (world.PlayerProfile.ControlledCharacterId.IsValid &&
                world.Characters.TryGetValue(world.PlayerProfile.ControlledCharacterId, out CharacterRecord hero))
            {
                playerVillageId = hero.VillageId;
            }

            for (int i = 0; i < dipKeys.Count; i++)
            {
                DiplomaticRelationRecord rel = world.Diplomacy[dipKeys[i]];
                if (rel.Stance == DiplomaticStance.AtWar || rel.Stance == DiplomaticStance.Allied || rel.Stance == DiplomaticStance.Truce)
                {
                    continue;
                }

                if (rel.VillageAId == playerVillageId || rel.VillageBId == playerVillageId)
                {
                    continue;
                }

                DeterministicRng subRng = DeterministicRng.DeriveSubStream(
                    world.Seed, rel.VillageAId, date.TotalDays + rel.VillageBId.Sequence, MonthlyDiplomacySalt);

                int drift = subRng.NextInt(-3, 4);
                if (drift != 0)
                {
                    ModifyRelation(world, rel.VillageAId, rel.VillageBId, drift, eventBus);
                }

                if (rel.RelationScore <= -55 &&
                    !IsVillageAtWar(world, rel.VillageAId) &&
                    !IsVillageAtWar(world, rel.VillageBId) &&
                    subRng.NextDouble() < 0.15)
                {
                    DeclareWar(world, rel.VillageAId, rel.VillageBId, balance, eventBus, out _, out _);
                }
            }
        }

        public static EntityId FindCapturableBorderRegion(WorldState world, EntityId loserVillageId, EntityId winnerVillageId)
        {
            IReadOnlyList<EntityId> loserRegions = world.Index.GetVillageOwnedRegions(loserVillageId);
            EntityId loserHost = world.Villages[loserVillageId].RegionId;

            EntityId bestBorder = EntityId.None;
            EntityId fallbackNonHost = EntityId.None;

            for (int i = 0; i < loserRegions.Count; i++)
            {
                EntityId rId = loserRegions[i];
                if (rId == loserHost) continue;
                if (!fallbackNonHost.IsValid) fallbackNonHost = rId;

                IReadOnlyList<EntityId> neighbors = world.Index.GetNeighborRegionIds(rId);
                for (int n = 0; n < neighbors.Count; n++)
                {
                    if (world.Regions[neighbors[n]].OwnerVillageId == winnerVillageId)
                    {
                        bestBorder = rId;
                        break;
                    }
                }
                if (bestBorder.IsValid) break;
            }

            return bestBorder.IsValid ? bestBorder : fallbackNonHost;
        }

        private static int ClampInt(int value, int min, int max)
        {
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }
    }
}
