using System;
using System.Collections.Generic;
using System.Diagnostics;
using Nindoryu.Core.Common;
using Nindoryu.Core.Random;
using Nindoryu.Domain.Battle;
using Nindoryu.Domain.Characters;
using Nindoryu.Domain.Configs;
using Nindoryu.Domain.NinjaArts;
using Nindoryu.Domain.World;

namespace Nindoryu.Application.Services
{
    public sealed class ElementWinStats
    {
        public ChakraElement Element { get; set; }
        public int Appearances { get; set; }
        public int Wins { get; set; }
        public double WinRate => Appearances > 0 ? (double)Wins / Appearances : 0.0;
    }

    public sealed class BattleBenchmarkReport
    {
        public int TotalMatches { get; set; }
        public int BaseSeed { get; set; }
        public int PlayerWins { get; set; }
        public int EnemyWins { get; set; }
        public int DrawTimeouts { get; set; }
        public double PlayerWinRate => TotalMatches > 0 ? (double)PlayerWins / TotalMatches : 0.0;
        public double DrawRate => TotalMatches > 0 ? (double)DrawTimeouts / TotalMatches : 0.0;
        public double AverageRounds { get; set; }
        public int MinRounds { get; set; }
        public int MaxRounds { get; set; }
        public long ElapsedMs { get; set; }
        public IReadOnlyList<ElementWinStats> ElementStats { get; set; } = new ElementWinStats[0];
    }

    /// <summary>
    /// 纯 C# 战棋大规模无头基准测试服务：在镜像公平地图与均衡 4v4 阵容下统计胜率、回合数与五属性平衡。
    /// </summary>
    public sealed class BattleBenchmarkService
    {
        private static readonly ChakraElement[] FiveElements = new ChakraElement[]
        {
            ChakraElement.Flame,
            ChakraElement.Gale,
            ChakraElement.Thunder,
            ChakraElement.Earth,
            ChakraElement.Tide
        };

        private static readonly TerrainType[] PatchTerrains = new TerrainType[]
        {
            TerrainType.Forest,
            TerrainType.Mountain,
            TerrainType.River,
            TerrainType.Town
        };

        public BattleBenchmarkReport Run4v4Benchmark(
            int matchCount,
            int baseSeed,
            GlobalBalanceConfig balance,
            SkillCatalog skills,
            TerrainCatalog terrains)
        {
            if (matchCount <= 0) throw new ArgumentOutOfRangeException(nameof(matchCount));
            if (balance == null) throw new ArgumentNullException(nameof(balance));
            if (skills == null) throw new ArgumentNullException(nameof(skills));
            if (terrains == null) throw new ArgumentNullException(nameof(terrains));

            Stopwatch sw = Stopwatch.StartNew();

            Dictionary<ChakraElement, ElementWinStats> elemStats = new Dictionary<ChakraElement, ElementWinStats>();
            for (int i = 0; i < FiveElements.Length; i++)
            {
                elemStats[FiveElements[i]] = new ElementWinStats { Element = FiveElements[i] };
            }

            int playerWins = 0;
            int enemyWins = 0;
            int draws = 0;
            long totalRounds = 0;
            int minRounds = int.MaxValue;
            int maxRounds = 0;

            for (int m = 0; m < matchCount; m++)
            {
                int matchSeed = baseSeed + (m * 7919);
                DeterministicRng rng = new DeterministicRng(matchSeed);

                BattleGrid grid = BuildSymmetricMap(rng, terrains);
                List<BattleUnitPlacement> placements = BuildBalanced4v4Roster(rng, skills, grid, terrains);

                BattleEngine engine = new BattleEngine(grid, placements, matchSeed ^ 0x5A5A5A5A, balance, skills, terrains);
                AutoBattleSummary summary = BattleAiController.RunBattleToCompletion(engine);

                if (summary.Outcome == BattleOutcome.PlayerVictory) playerWins++;
                else if (summary.Outcome == BattleOutcome.EnemyVictory) enemyWins++;
                else draws++;

                totalRounds += summary.Rounds;
                if (summary.Rounds < minRounds) minRounds = summary.Rounds;
                if (summary.Rounds > maxRounds) maxRounds = summary.Rounds;

                for (int i = 0; i < placements.Count; i++)
                {
                    BattleUnitPlacement p = placements[i];
                    ChakraElement el = p.Character.ChakraAffinities.PrimaryElement;
                    if (!elemStats.TryGetValue(el, out ElementWinStats stat)) continue;

                    stat.Appearances++;
                    if ((summary.Outcome == BattleOutcome.PlayerVictory && p.Team == BattleTeam.Player) ||
                        (summary.Outcome == BattleOutcome.EnemyVictory && p.Team == BattleTeam.Enemy))
                    {
                        stat.Wins++;
                    }
                }
            }

            sw.Stop();

            List<ElementWinStats> orderedElemStats = new List<ElementWinStats>(FiveElements.Length);
            for (int i = 0; i < FiveElements.Length; i++)
            {
                orderedElemStats.Add(elemStats[FiveElements[i]]);
            }

            return new BattleBenchmarkReport
            {
                TotalMatches = matchCount,
                BaseSeed = baseSeed,
                PlayerWins = playerWins,
                EnemyWins = enemyWins,
                DrawTimeouts = draws,
                AverageRounds = (double)totalRounds / matchCount,
                MinRounds = minRounds == int.MaxValue ? 0 : minRounds,
                MaxRounds = maxRounds,
                ElapsedMs = sw.ElapsedMilliseconds,
                ElementStats = orderedElemStats
            };
        }

        private static BattleGrid BuildSymmetricMap(DeterministicRng rng, TerrainCatalog terrains)
        {
            const int width = 10;
            const int height = 10;
            BattleGrid grid = new BattleGrid(width, height, terrains, TerrainType.Plain);

            // 生成中心对称地形块（避免先手/左方地图优势）
            int patchCount = rng.NextInt(5, 9);
            for (int i = 0; i < patchCount; i++)
            {
                int x = rng.NextInt(2, width / 2);
                int y = rng.NextInt(0, height);
                TerrainType terrain = PatchTerrains[rng.NextInt(0, PatchTerrains.Length)];

                grid.SetTerrain(new GridCoord(x, y), terrain, terrains);
                grid.SetTerrain(new GridCoord(width - 1 - x, height - 1 - y), terrain, terrains);
            }

            // 1~2 对对称障碍石柱（确保出生列始终畅通）
            int obstaclePairs = rng.NextInt(1, 3);
            for (int i = 0; i < obstaclePairs; i++)
            {
                int x = rng.NextInt(3, width / 2);
                int y = rng.NextInt(1, height - 1);
                GridCoord a = new GridCoord(x, y);
                GridCoord b = new GridCoord(width - 1 - x, height - 1 - y);
                grid.SetTerrain(a, TerrainType.Plain, terrains);
                grid.SetTerrain(b, TerrainType.Plain, terrains);
                grid.SetObstacle(a, true);
                grid.SetObstacle(b, true);
            }

            return grid;
        }

        private static List<BattleUnitPlacement> BuildBalanced4v4Roster(
            DeterministicRng rng,
            SkillCatalog skills,
            BattleGrid grid,
            TerrainCatalog terrains)
        {
            List<BattleUnitPlacement> list = new List<BattleUnitPlacement>(8);
            int[] ySlots = new int[] { 2, 4, 5, 7 };

            // 四个原型位置：先锋 / 突击 / 术师 / 辅助
            for (int slot = 0; slot < 4; slot++)
            {
                ChakraElement pElem = FiveElements[rng.NextInt(0, FiveElements.Length)];
                ChakraElement eElem = FiveElements[rng.NextInt(0, FiveElements.Length)];

                GridCoord pPos = new GridCoord(1, ySlots[slot]);
                GridCoord ePos = new GridCoord(8, 9 - ySlots[slot]);
                EnsureWalkableSpawn(grid, pPos, terrains);
                EnsureWalkableSpawn(grid, ePos, terrains);

                list.Add(new BattleUnitPlacement(CreateArchetypeChar(1 + slot, "P" + (slot + 1), slot, pElem, rng, skills), BattleTeam.Player, pPos));
                list.Add(new BattleUnitPlacement(CreateArchetypeChar(11 + slot, "E" + (slot + 1), slot, eElem, rng, skills), BattleTeam.Enemy, ePos));
            }

            return list;
        }

        private static void EnsureWalkableSpawn(BattleGrid grid, GridCoord pos, TerrainCatalog terrains)
        {
            grid.SetObstacle(pos, false);
            if (!terrains.GetRequired(grid.GetCell(pos).Terrain).IsWalkable)
            {
                grid.SetTerrain(pos, TerrainType.Plain, terrains);
            }
        }

        private static CharacterRecord CreateArchetypeChar(
            long seq,
            string name,
            int archetype,
            ChakraElement element,
            DeterministicRng rng,
            SkillCatalog skills)
        {
            int body, agility, mind, perception, pool, control;
            switch (archetype)
            {
                case 0: // 先锋
                    body = 38; agility = 32; mind = 28; perception = 28; pool = 34; control = 30;
                    break;
                case 1: // 突击
                    body = 32; agility = 40; mind = 28; perception = 34; pool = 30; control = 26;
                    break;
                case 2: // 术师
                    body = 26; agility = 30; mind = 40; perception = 32; pool = 38; control = 34;
                    break;
                default: // 辅助/医疗
                    body = 28; agility = 30; mind = 36; perception = 30; pool = 36; control = 36;
                    break;
            }

            CharacterRecord c = new CharacterRecord
            {
                Id = new EntityId(EntityKind.Character, seq),
                Name = name,
                Attributes = new CoreAttributes(
                    body + rng.NextInt(-3, 4),
                    agility + rng.NextInt(-3, 4),
                    mind + rng.NextInt(-3, 4),
                    perception + rng.NextInt(-3, 4),
                    pool + rng.NextInt(-3, 4),
                    control + rng.NextInt(-3, 4)),
                ChakraAffinities = new ChakraAffinities(element, 50, 50, 50, 50, 50)
            };

            AddIfPresent(c, skills, "sk_basic_strike");

            switch (element)
            {
                case ChakraElement.Flame: AddIfPresent(c, skills, "sk_flame_fireball"); break;
                case ChakraElement.Gale: AddIfPresent(c, skills, "sk_gale_blade"); break;
                case ChakraElement.Thunder: AddIfPresent(c, skills, "sk_thunder_arc"); break;
                case ChakraElement.Earth:
                    AddIfPresent(c, skills, "sk_earth_pillar");
                    AddIfPresent(c, skills, "sk_earth_rampart");
                    break;
                case ChakraElement.Tide: AddIfPresent(c, skills, "sk_tide_surge"); break;
            }

            if (archetype == 1)
            {
                AddIfPresent(c, skills, "sk_taijutsu_gale_kick");
                AddIfPresent(c, skills, "sk_shadow_stealth");
            }
            else if (archetype == 3)
            {
                AddIfPresent(c, skills, "sk_medical_palm");
                AddIfPresent(c, skills, "sk_body_substitution");
            }
            else if (archetype == 0)
            {
                AddIfPresent(c, skills, "sk_body_substitution");
            }

            c.LearnedSkills.Sort((a, b) => string.CompareOrdinal(a.SkillId, b.SkillId));
            return c;
        }

        private static void AddIfPresent(CharacterRecord c, SkillCatalog skills, string skillId)
        {
            if (!skills.TryGet(skillId, out _)) return;
            for (int i = 0; i < c.LearnedSkills.Count; i++)
            {
                if (string.Equals(c.LearnedSkills[i].SkillId, skillId, StringComparison.Ordinal)) return;
            }
            c.LearnedSkills.Add(new CharacterSkillState(skillId, 1, 0));
        }
    }
}
