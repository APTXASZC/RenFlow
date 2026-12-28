using System;
using System.Collections.Generic;
using System.Diagnostics;
using Nindoryu.Core.Common;
using Nindoryu.Core.EventBus;
using Nindoryu.Core.GameTime;
using Nindoryu.Domain.Characters;
using Nindoryu.Domain.Clans;
using Nindoryu.Domain.Configs;
using Nindoryu.Domain.Diplomacy;
using Nindoryu.Domain.NinjaArts;
using Nindoryu.Domain.Player;
using Nindoryu.Domain.Villages;

namespace Nindoryu.Domain.World
{
    /// <summary>
    /// 创世前真实历史推演统计报告。
    /// </summary>
    public sealed class WorldHistoryReport
    {
        public int YearsSimulated { get; set; }
        public int HistoricalBirths { get; set; }
        public int HistoricalDeaths { get; set; }
        public int HistoricalWars { get; set; }
        public int TerritoryTransfers { get; set; }
        public int Successions { get; set; }
        public int HistoryRecordsGenerated { get; set; }
        public long ElapsedMs { get; set; }
    }

    /// <summary>
    /// 真实历史背景生成器：
    /// 在玩家正式降生开局前，以月/年粒度真实驱动经济、政治、婚育传承、自然死亡与外交战争。
    /// </summary>
    public static class WorldHistoryGenerator
    {
        public static WorldHistoryReport SimulatePreGameHistory(
            WorldState world,
            int years,
            GlobalBalanceConfig balance,
            BloodlineCatalog bloodlines,
            SkillCatalog skills,
            WorldGenerationConfig worldConfig,
            IEventBus eventBus = null)
        {
            if (world == null) throw new ArgumentNullException(nameof(world));
            if (balance == null) throw new ArgumentNullException(nameof(balance));

            WorldHistoryReport report = new WorldHistoryReport { YearsSimulated = Math.Max(0, years) };
            if (years <= 0) return report;

            Stopwatch sw = Stopwatch.StartNew();
            int historyCountBefore = world.HistoryLog.Count;

            // 推演期间暂时解除玩家视角绑定，让所有势力平等参与真实历史演进
            EntityId savedHeroId = world.PlayerProfile.ControlledCharacterId;
            world.PlayerProfile.ControlledCharacterId = EntityId.None;

            int daysPerMonth = balance.DaysPerMonth > 0 ? balance.DaysPerMonth : 30;
            int monthsPerYear = balance.MonthsPerYear > 0 ? balance.MonthsPerYear : 12;
            int totalMonths = years * monthsPerYear;

            for (int m = 1; m <= totalMonths; m++)
            {
                world.CurrentDay += daysPerMonth;
                GameDate date = world.CurrentDate;

                // 月度：忍村经济与部门结算
                VillageEconomySystem.ProcessMonthlyVillageEconomy(world, date, balance, eventBus);

                // 月度：全员轻量抽象修炼成长
                List<EntityId> charIds = WorldState.SortedKeys(world.Characters);
                for (int i = 0; i < charIds.Count; i++)
                {
                    CharacterRecord ch = world.Characters[charIds[i]];
                    if (!ch.IsAlive) continue;
                    ch.TrainingProgress += world.Rng.NextInt(200, 420);
                    if (ch.TrainingProgress >= 1000)
                    {
                        ch.TrainingProgress -= 1000;
                        IncrementRandomAttr(ch.Attributes, world.Rng.NextInt(0, 6), balance.BaseAttributeSoftCap);
                    }
                }

                // 月度：忍族派系忠诚演化与外交战争
                ClanPoliticsSystem.ProcessMonthlyClanPolitics(world, date, balance, eventBus);
                DiplomacySystem.ProcessMonthlyDiplomacyAndWars(world, date, balance, eventBus);

                // 年度：平民人口增长、Tier3 预备役演化与生命周期传代
                if (m % monthsPerYear == 0)
                {
                    List<EntityId> regionIds = WorldState.SortedKeys(world.Regions);
                    for (int r = 0; r < regionIds.Count; r++)
                    {
                        RegionRecord region = world.Regions[regionIds[r]];
                        int growthPermille = world.Rng.NextInt(5, 21);
                        region.CivilianPopulation += (region.CivilianPopulation * growthPermille) / 1000;
                    }

                    WorldLodSystem.ProcessYearlyTier3Population(world, date, balance);
                    LineageSystem.ProcessYearlyLifecycle(world, date, balance, bloodlines, skills, worldConfig, eventBus);

                    world.AddHistory(
                        "HistoricalChronicle",
                        "史前纪元第" + date.Year + "年结束，在世具名忍者" + CountAlive(world) + "人。",
                        world.WorldId,
                        EntityId.None);
                }
            }

            // 恢复玩家初始扮演权至首族现任存活族长
            EntityId focusVillageId = EntityId.None;
            List<EntityId> clanIds = WorldState.SortedKeys(world.Clans);
            if (clanIds.Count > 0)
            {
                ClanRecord starterClan = world.Clans[clanIds[0]];
                EntityId targetHero = starterClan.LeaderCharacterId;
                if (!targetHero.IsValid || !world.Characters.TryGetValue(targetHero, out CharacterRecord th) || !th.IsAlive)
                {
                    targetHero = savedHeroId.IsValid && world.Characters.TryGetValue(savedHeroId, out CharacterRecord sh) && sh.IsAlive
                        ? savedHeroId
                        : FindAnyAliveCharacter(world);
                }

                world.PlayerProfile.ControlledCharacterId = targetHero;
                world.PlayerProfile.CurrentViewMode = PlayerViewMode.Clan;
                world.PlayerProfile.SelectedEntityId = starterClan.Id;
                world.PlayerProfile.Permissions.Clear();
                if (targetHero.IsValid)
                {
                    world.PlayerProfile.GrantPermission(targetHero, PermissionScope.PersonalControl);
                }
                world.PlayerProfile.GrantPermission(starterClan.Id, PermissionScope.ClanManagement);
                focusVillageId = starterClan.VillageId;
            }

            world.RebuildIndex();
            WorldLodSystem.RebalanceSimulationTiers(world, focusVillageId);

            // 统计生成历史摘要
            for (int i = historyCountBefore; i < world.HistoryLog.Count; i++)
            {
                string cat = world.HistoryLog[i].Category;
                if (cat == "Birth") report.HistoricalBirths++;
                else if (cat == "Death") report.HistoricalDeaths++;
                else if (cat == "WarDeclared") report.HistoricalWars++;
                else if (cat == "TerritoryCaptured") report.TerritoryTransfers++;
                else if (cat == "Succession" || cat == "ClanCoup") report.Successions++;
            }

            report.HistoryRecordsGenerated = world.HistoryLog.Count - historyCountBefore;
            sw.Stop();
            report.ElapsedMs = sw.ElapsedMilliseconds;
            return report;
        }

        private static int CountAlive(WorldState world)
        {
            int count = 0;
            foreach (CharacterRecord ch in world.Characters.Values)
            {
                if (ch.IsAlive) count++;
            }
            return count;
        }

        private static EntityId FindAnyAliveCharacter(WorldState world)
        {
            List<EntityId> ids = WorldState.SortedKeys(world.Characters);
            for (int i = 0; i < ids.Count; i++)
            {
                if (world.Characters[ids[i]].IsAlive) return ids[i];
            }
            return EntityId.None;
        }

        private static void IncrementRandomAttr(CoreAttributes attrs, int idx, int softCap)
        {
            switch (idx)
            {
                case 0: if (attrs.Body < softCap) attrs.Body++; break;
                case 1: if (attrs.Agility < softCap) attrs.Agility++; break;
                case 2: if (attrs.Mind < softCap) attrs.Mind++; break;
                case 3: if (attrs.Perception < softCap) attrs.Perception++; break;
                case 4: if (attrs.ChakraPool < softCap) attrs.ChakraPool++; break;
                case 5: if (attrs.ChakraControl < softCap) attrs.ChakraControl++; break;
            }
        }
    }
}
