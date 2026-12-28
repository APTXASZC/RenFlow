using System;
using System.Collections.Generic;
using Nindoryu.Core.Common;
using Nindoryu.Core.EventBus;
using Nindoryu.Core.GameTime;
using Nindoryu.Core.Random;
using Nindoryu.Domain.Characters;
using Nindoryu.Domain.Clans;
using Nindoryu.Domain.Configs;
using Nindoryu.Domain.Diplomacy;
using Nindoryu.Domain.NinjaArts;
using Nindoryu.Domain.Villages;

namespace Nindoryu.Domain.World
{
    /// <summary>
    /// 三级 LOD 模拟调度系统：
    /// - Tier 1：焦点忍村全员与各地领袖/族长（每日完整仿真）；
    /// - Tier 2：其他具名在册忍者（月度轻量成长）；
    /// - Tier 3：忍村预备役统计人口池（年度人口演进与战争损耗，需要时守恒上浮为具名角色）。
    /// </summary>
    public static class WorldLodSystem
    {
        private static readonly ChakraElement[] FiveElements =
        {
            ChakraElement.Flame,
            ChakraElement.Gale,
            ChakraElement.Thunder,
            ChakraElement.Earth,
            ChakraElement.Tide
        };

        private static readonly string[] FallbackGivenNames =
        {
            "岚", "川", "璃", "鸣", "炎", "澈", "月", "羽", "汐", "岳", "霜", "星", "影", "衡", "枫", "尘"
        };

        public static void RebalanceSimulationTiers(WorldState world, EntityId focusVillageId)
        {
            if (world == null) throw new ArgumentNullException(nameof(world));

            HashSet<EntityId> globalKeyLeaders = new HashSet<EntityId>();
            foreach (VillageRecord v in world.Villages.Values)
            {
                if (v.LeaderCharacterId.IsValid) globalKeyLeaders.Add(v.LeaderCharacterId);
            }
            foreach (ClanRecord c in world.Clans.Values)
            {
                if (c.LeaderCharacterId.IsValid) globalKeyLeaders.Add(c.LeaderCharacterId);
            }

            List<EntityId> allIds = WorldState.SortedKeys(world.Characters);
            for (int i = 0; i < allIds.Count; i++)
            {
                CharacterRecord ch = world.Characters[allIds[i]];
                if (!ch.IsAlive) continue;

                SimulationTier targetTier =
                    (focusVillageId.IsValid && ch.VillageId == focusVillageId) || globalKeyLeaders.Contains(ch.Id)
                        ? SimulationTier.Tier1Full
                        : SimulationTier.Tier2Light;

                if (ch.SimulationTier != targetTier)
                {
                    ch.SimulationTier = targetTier;
                }
                world.Index.SyncCharacterTier(ch);
            }
        }

        public static void ProcessYearlyTier3Population(WorldState world, GameDate date, GlobalBalanceConfig balance)
        {
            if (world == null || balance == null) return;

            List<EntityId> villageIds = WorldState.SortedKeys(world.Villages);
            for (int i = 0; i < villageIds.Count; i++)
            {
                VillageRecord village = world.Villages[villageIds[i]];
                if (village.PopulationPool == null) village.PopulationPool = new VillagePopulationPool();
                VillagePopulationPool pool = village.PopulationPool;

                IReadOnlyList<EntityId> ownedRegions = world.Index.GetVillageOwnedRegions(village.Id);
                long civilianPop = 0;
                int securitySum = 0;
                for (int r = 0; r < ownedRegions.Count; r++)
                {
                    RegionRecord reg = world.Regions[ownedRegions[r]];
                    civilianPop += reg.CivilianPopulation;
                    securitySum += reg.Security;
                }
                int avgSecurity = ownedRegions.Count > 0 ? securitySum / ownedRegions.Count : 60;

                // 基于平民规模与治安的自然生源补充（年度）
                int intake = Math.Max(4, (int)((civilianPop * Math.Max(30, avgSecurity)) / 80000L));
                int graduated = Math.Min(pool.AcademyStudents, Math.Max(2, pool.AcademyStudents / 4));
                int geninPromoted = Math.Min(pool.ReserveGenin, Math.Max(1, pool.ReserveGenin / 15));
                int chuninPromoted = Math.Min(pool.ReserveChunin, Math.Max(0, pool.ReserveChunin / 25));

                int geninRetire = Math.Min(pool.ReserveGenin, Math.Max(1, pool.ReserveGenin / 30));
                int chuninRetire = Math.Min(pool.ReserveChunin, Math.Max(0, pool.ReserveChunin / 30));
                int joninRetire = Math.Min(pool.ReserveJonin, pool.ReserveJonin >= 10 ? 1 : 0);

                pool.AcademyStudents = ClampInt(pool.AcademyStudents + intake - graduated, 10, 400);
                pool.ReserveGenin = ClampInt(pool.ReserveGenin + graduated - geninPromoted - geninRetire, 20, 1200);
                pool.ReserveChunin = ClampInt(pool.ReserveChunin + geninPromoted - chuninPromoted - chuninRetire, 10, 500);
                pool.ReserveJonin = ClampInt(pool.ReserveJonin + chuninPromoted - joninRetire, 3, 120);

                if (DiplomacySystem.IsVillageAtWar(world, village.Id))
                {
                    int geninLoss = Math.Min(pool.ReserveGenin, Math.Max(2, pool.ReserveGenin / 20));
                    int chuninLoss = Math.Min(pool.ReserveChunin, Math.Max(1, pool.ReserveChunin / 30));
                    pool.ReserveGenin -= geninLoss;
                    pool.ReserveChunin -= chuninLoss;
                    pool.AverageReadiness = ClampInt(pool.AverageReadiness - 5, 25, 100);
                }
                else
                {
                    int readinessTarget = Math.Min(90, 50 + (avgSecurity / 2));
                    if (pool.AverageReadiness < readinessTarget) pool.AverageReadiness = Math.Min(readinessTarget, pool.AverageReadiness + 2);
                    else if (pool.AverageReadiness > readinessTarget) pool.AverageReadiness = Math.Max(readinessTarget, pool.AverageReadiness - 1);
                }
            }
        }

        public static CharacterRecord PromoteFromTier3Reserve(
            WorldState world,
            EntityId villageId,
            EntityId targetClanId,
            NinjaRank targetRank,
            GlobalBalanceConfig balance,
            BloodlineCatalog bloodlines,
            SkillCatalog skills,
            WorldGenerationConfig worldConfig,
            DeterministicRng rng,
            IEventBus eventBus = null)
        {
            if (world == null || balance == null || rng == null) return null;
            if (!world.Villages.TryGetValue(villageId, out VillageRecord village)) return null;
            if (village.PopulationPool == null) village.PopulationPool = new VillagePopulationPool();
            VillagePopulationPool pool = village.PopulationPool;

            // 从统计池扣减对应职级 1 人以保证人口严格守恒
            if (!TryDecrementPool(pool, targetRank))
            {
                return null;
            }

            EntityId clanId = targetClanId;
            string clanSurname = "无名";
            string bloodlineId = BloodlineCatalog.CommonBloodlineId;
            if (clanId.IsValid && world.Clans.TryGetValue(clanId, out ClanRecord clan))
            {
                int suffixIdx = clan.Name.IndexOf("忍族", StringComparison.Ordinal);
                clanSurname = suffixIdx > 0 ? clan.Name.Substring(0, suffixIdx) : clan.Name;
                bloodlineId = clan.FounderBloodlineId ?? BloodlineCatalog.CommonBloodlineId;
            }
            else
            {
                IReadOnlyList<EntityId> vClans = world.Index.GetVillageClans(villageId);
                if (vClans.Count > 0)
                {
                    clanId = vClans[0];
                    ClanRecord fallbackClan = world.Clans[clanId];
                    int suffixIdx = fallbackClan.Name.IndexOf("忍族", StringComparison.Ordinal);
                    clanSurname = suffixIdx > 0 ? fallbackClan.Name.Substring(0, suffixIdx) : fallbackClan.Name;
                    bloodlineId = fallbackClan.FounderBloodlineId ?? BloodlineCatalog.CommonBloodlineId;
                }
            }

            string givenName = (worldConfig != null && worldConfig.GivenNamePool != null && worldConfig.GivenNamePool.Count > 0)
                ? rng.Pick(worldConfig.GivenNamePool)
                : rng.Pick(FallbackGivenNames);

            int ageYears = targetRank == NinjaRank.Academy ? rng.NextInt(8, 12)
                : (targetRank == NinjaRank.Genin ? rng.NextInt(13, 21)
                    : (targetRank == NinjaRank.Chunin ? rng.NextInt(20, 32) : rng.NextInt(26, 42)));
            int attrBase = targetRank == NinjaRank.Academy ? 10
                : (targetRank == NinjaRank.Genin ? 18
                    : (targetRank == NinjaRank.Chunin ? 30 : 42));

            ChakraElement primary = FiveElements[rng.NextInt(0, FiveElements.Length)];
            ChakraAffinities affinities = new ChakraAffinities { PrimaryElement = primary };
            for (int i = 0; i < FiveElements.Length; i++)
            {
                ChakraElement el = FiveElements[i];
                affinities.SetAffinity(el, el == primary ? rng.NextInt(55, 92) : rng.NextInt(10, 48));
            }

            CharacterRecord promoted = new CharacterRecord
            {
                Id = world.IdGenerator.Next(EntityKind.Character),
                Name = clanSurname + "·" + givenName,
                BirthDay = world.CurrentDay - ((long)ageYears * GameDate.DaysPerYear),
                IsAlive = true,
                SimulationTier = SimulationTier.Tier2Light,
                SocialRole = SocialIdentity.Ninja,
                NinjaRank = targetRank,
                ClanId = clanId,
                VillageId = villageId,
                RegionId = village.RegionId,
                DeathDay = -1,
                Generation = 1,
                ClanRole = ClanRole.Member,
                ClanFaction = ClanFactionType.Loyalist,
                ClanLoyalty = 70,
                Bloodline = BloodlineSystem.CreateInitialBloodline(bloodlineId, rng.NextInt(45, 78), false, rng.NextInt(35, 75)),
                Attributes = new CoreAttributes(
                    ClampInt(attrBase + rng.NextInt(-4, 8), balance.BaseAttributeMin, balance.BaseAttributeSoftCap),
                    ClampInt(attrBase + rng.NextInt(-4, 8), balance.BaseAttributeMin, balance.BaseAttributeSoftCap),
                    ClampInt(attrBase + rng.NextInt(-4, 8), balance.BaseAttributeMin, balance.BaseAttributeSoftCap),
                    ClampInt(attrBase + rng.NextInt(-4, 8), balance.BaseAttributeMin, balance.BaseAttributeSoftCap),
                    ClampInt(attrBase + rng.NextInt(-4, 8), balance.BaseAttributeMin, balance.BaseAttributeSoftCap),
                    ClampInt(attrBase + rng.NextInt(-4, 8), balance.BaseAttributeMin, balance.BaseAttributeSoftCap)),
                Talents = new CharacterTalents(
                    rng.NextInt(25, 70), rng.NextInt(25, 70), rng.NextInt(25, 70),
                    rng.NextInt(25, 70), rng.NextInt(25, 70), rng.NextInt(25, 70)),
                ChakraAffinities = affinities,
                Personality = new PersonalityProfile { Bravery = rng.NextInt(30, 80), Ambition = rng.NextInt(25, 75), Loyalty = rng.NextInt(40, 85), Sociability = rng.NextInt(30, 80) },
                CombatExperience = targetRank == NinjaRank.Jonin ? rng.NextInt(180, 350) : (targetRank == NinjaRank.Chunin ? rng.NextInt(50, 140) : rng.NextInt(0, 40)),
                Wealth = rng.NextInt(80, 260)
            };

            if (skills != null && skills.TryGet("sk_basic_strike", out SkillConfig basic))
            {
                SkillLearningService.LearnSkill(promoted, basic, ignorePrerequisites: true);
            }

            promoted.AddBiography(world.CurrentDay, "Promotion", "由 " + village.Name + " 预备役晋升入册。", villageId);
            world.Characters[promoted.Id] = promoted;
            world.Index.IndexCharacter(promoted);
            world.AddHistory("ReservePromoted", promoted.Name + " 由 " + village.Name + " 预备役晋升为正式名册忍者。", promoted.Id, villageId);
            return promoted;
        }

        private static bool TryDecrementPool(VillagePopulationPool pool, NinjaRank rank)
        {
            switch (rank)
            {
                case NinjaRank.Academy:
                    if (pool.AcademyStudents <= 0) return false;
                    pool.AcademyStudents--;
                    return true;
                case NinjaRank.Genin:
                    if (pool.ReserveGenin <= 0) return false;
                    pool.ReserveGenin--;
                    return true;
                case NinjaRank.Chunin:
                    if (pool.ReserveChunin <= 0) return false;
                    pool.ReserveChunin--;
                    return true;
                case NinjaRank.Jonin:
                case NinjaRank.SpecialJonin:
                    if (pool.ReserveJonin <= 0) return false;
                    pool.ReserveJonin--;
                    return true;
                default:
                    return false;
            }
        }

        private static int ClampInt(int value, int min, int max)
        {
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }
    }
}
