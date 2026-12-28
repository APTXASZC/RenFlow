using System;
using System.Collections.Generic;
using System.Diagnostics;
using Nindoryu.Core.Common;
using Nindoryu.Domain.Battle;
using Nindoryu.Domain.Characters;
using Nindoryu.Domain.Configs;
using Nindoryu.Domain.NinjaArts;
using Nindoryu.Domain.World;
using Nindoryu.Infrastructure.Config;

namespace Nindoryu.TestSpecs
{
    /// <summary>
    /// M1-03 纯 C# 自动化测试套件：覆盖地形目录、A* 寻路、高差 LOS、技能 AOE、CT 行动条与完整 4v4 确定性战斗。
    /// </summary>
    public sealed class M1BattleEngineTests
    {
        private readonly string _configDirectory;

        public M1BattleEngineTests(string configDirectory)
        {
            _configDirectory = configDirectory ?? throw new ArgumentNullException(nameof(configDirectory));
        }

        public IReadOnlyList<TestCaseResult> RunAll()
        {
            List<KeyValuePair<string, Action>> cases = new List<KeyValuePair<string, Action>>
            {
                new KeyValuePair<string, Action>(nameof(TerrainCatalog_LoadsAll10Terrains_AndValidates), TerrainCatalog_LoadsAll10Terrains_AndValidates),
                new KeyValuePair<string, Action>(nameof(GridPathfinder_AStar_And_ReachableCells_RespectCostsObstaclesElevationAndTeams), GridPathfinder_AStar_And_ReachableCells_RespectCostsObstaclesElevationAndTeams),
                new KeyValuePair<string, Action>(nameof(LineOfSight_BlockedByMountainAndObstacle_ClearFromHighGround), LineOfSight_BlockedByMountainAndObstacle_ClearFromHighGround),
                new KeyValuePair<string, Action>(nameof(SkillAreaCalculator_CoversAllShapes_SingleCrossCircleLineCone), SkillAreaCalculator_CoversAllShapes_SingleCrossCircleLineCone),
                new KeyValuePair<string, Action>(nameof(BattleEngine_CtTurnOrder_HigherSpeedActsMoreOften_DeterministicPreview), BattleEngine_CtTurnOrder_HigherSpeedActsMoreOften_DeterministicPreview),
                new KeyValuePair<string, Action>(nameof(BattleEngine_Move_Skill_HighGround_KnockbackCollision_And_TerrainChange), BattleEngine_Move_Skill_HighGround_KnockbackCollision_And_TerrainChange),
                new KeyValuePair<string, Action>(nameof(BattleEngine_Full4v4DeterministicBattle_ReachesVictory_AndMatchesHashOnReplay), BattleEngine_Full4v4DeterministicBattle_ReachesVictory_AndMatchesHashOnReplay)
            };

            List<TestCaseResult> results = new List<TestCaseResult>(cases.Count);
            for (int i = 0; i < cases.Count; i++)
            {
                Stopwatch sw = Stopwatch.StartNew();
                try
                {
                    cases[i].Value();
                    sw.Stop();
                    results.Add(new TestCaseResult(cases[i].Key, true, sw.ElapsedMilliseconds, string.Empty));
                }
                catch (Exception ex)
                {
                    sw.Stop();
                    results.Add(new TestCaseResult(cases[i].Key, false, sw.ElapsedMilliseconds, ex.ToString()));
                }
            }

            return results;
        }

        public void TerrainCatalog_LoadsAll10Terrains_AndValidates()
        {
            TerrainCatalog terrains = LoadTerrains();
            TestAssert.AreEqual(10, terrains.AllTerrains.Count);
            TestAssert.IsFalse(terrains.GetRequired(TerrainType.Lake).IsWalkable);
            TestAssert.IsTrue(terrains.GetRequired(TerrainType.Mountain).BlocksLineOfSight);
            TestAssert.IsTrue(terrains.GetRequired(TerrainType.Forest).EvasionBonus > 0.0);
            TestAssert.IsTrue(terrains.GetRequired(TerrainType.Plain).CanIgnite);

            // 缺少地形条目应抛出异常
            TestAssert.Throws<InvalidOperationException>(() =>
                new TerrainCatalog(1, new[] { terrains.GetRequired(TerrainType.Plain) }));
        }

        public void GridPathfinder_AStar_And_ReachableCells_RespectCostsObstaclesElevationAndTeams()
        {
            GlobalBalanceConfig balance = LoadBalance();
            TerrainCatalog terrains = LoadTerrains();
            BattleGrid grid = new BattleGrid(10, 10, terrains);

            // 设置湖泊阻挡与高耸峭壁（高差 > MaxClimbHeight）
            grid.SetTerrain(new GridCoord(2, 1), TerrainType.Lake, terrains);
            grid.SetObstacle(new GridCoord(2, 2), true);
            grid.SetElevation(new GridCoord(1, 0), balance.MaxClimbHeight + 2);

            EntityId allyId = new EntityId(EntityKind.Character, 2);
            EntityId enemyId = new EntityId(EntityKind.Character, 3);
            grid.GetCell(1, 2).OccupantUnitId = allyId;
            grid.GetCell(3, 2).OccupantUnitId = enemyId;

            Func<EntityId, BattleTeam?> resolver = id =>
            {
                if (id == allyId) return BattleTeam.Player;
                if (id == enemyId) return BattleTeam.Enemy;
                return null;
            };

            ReachableMap map = GridPathfinder.ComputeReachable(grid, new GridCoord(0, 2), 3, BattleTeam.Player, resolver, terrains, balance);
            // 可穿过友军(1,2)但不可停留在友军格上
            TestAssert.IsTrue(map.Costs.ContainsKey(new GridCoord(1, 2)));
            TestAssert.IsFalse(map.CanStopAt(grid, new GridCoord(1, 2)));
            // 不可穿入障碍/湖泊/敌军/超攀爬高度格
            TestAssert.IsFalse(map.Costs.ContainsKey(new GridCoord(2, 2)));
            TestAssert.IsFalse(map.Costs.ContainsKey(new GridCoord(2, 1)));
            TestAssert.IsFalse(map.Costs.ContainsKey(new GridCoord(3, 2)));
            TestAssert.IsFalse(map.Costs.ContainsKey(new GridCoord(1, 0)));

            // A* 必须绕过湖泊与障碍物找到有效路径
            PathResult path = GridPathfinder.FindPath(grid, new GridCoord(0, 2), new GridCoord(4, 2), BattleTeam.Player, resolver, terrains, balance);
            TestAssert.IsTrue(path.Found);
            TestAssert.AreEqual(new GridCoord(0, 2), path.Steps[0]);
            TestAssert.AreEqual(new GridCoord(4, 2), path.Steps[path.Steps.Count - 1]);
            for (int i = 0; i < path.Steps.Count; i++)
            {
                TestAssert.IsFalse(grid.GetCell(path.Steps[i]).IsObstacle);
                TestAssert.IsTrue(terrains.GetRequired(grid.GetCell(path.Steps[i]).Terrain).IsWalkable);
            }
        }

        public void LineOfSight_BlockedByMountainAndObstacle_ClearFromHighGround()
        {
            TerrainCatalog terrains = LoadTerrains();
            BattleGrid grid = new BattleGrid(10, 10, terrains);

            GridCoord from = new GridCoord(1, 5);
            GridCoord to = new GridCoord(5, 5);
            TestAssert.IsTrue(grid.HasLineOfSight(from, to, terrains));

            // 障碍物阻挡
            grid.SetObstacle(new GridCoord(3, 5), true);
            TestAssert.IsFalse(grid.HasLineOfSight(from, to, terrains));
            grid.SetObstacle(new GridCoord(3, 5), false);

            // 平地间的山地阻挡视线
            grid.SetTerrain(new GridCoord(3, 5), TerrainType.Mountain, terrains, updateElevation: true); // elev 2
            TestAssert.IsFalse(grid.HasLineOfSight(from, to, terrains));

            // 双方站上高地（elev 3）即可俯瞰越过山地（elev 2）
            grid.SetElevation(from, 3);
            grid.SetElevation(to, 3);
            TestAssert.IsTrue(grid.HasLineOfSight(from, to, terrains));
        }

        public void SkillAreaCalculator_CoversAllShapes_SingleCrossCircleLineCone()
        {
            TerrainCatalog terrains = LoadTerrains();
            BattleGrid grid = new BattleGrid(10, 10, terrains);
            GridCoord caster = new GridCoord(2, 5);
            GridCoord target = new GridCoord(4, 5);

            SkillConfig single = new SkillConfig { AreaShape = AreaShape.Single, AreaRadius = 0 };
            TestAssert.AreEqual(1, SkillAreaCalculator.GetAffectedCells(grid, caster, target, single).Count);

            SkillConfig self = new SkillConfig { AreaShape = AreaShape.Self, AreaRadius = 0 };
            TestAssert.AreEqual(caster, SkillAreaCalculator.GetAffectedCells(grid, caster, target, self)[0]);

            SkillConfig cross = new SkillConfig { AreaShape = AreaShape.Cross, AreaRadius = 1 };
            TestAssert.AreEqual(5, SkillAreaCalculator.GetAffectedCells(grid, caster, target, cross).Count);

            SkillConfig circle = new SkillConfig { AreaShape = AreaShape.Circle, AreaRadius = 2 };
            TestAssert.AreEqual(13, SkillAreaCalculator.GetAffectedCells(grid, caster, target, circle).Count);

            SkillConfig line = new SkillConfig { AreaShape = AreaShape.Line, AreaRadius = 2 };
            IReadOnlyList<GridCoord> lineCells = SkillAreaCalculator.GetAffectedCells(grid, caster, target, line);
            TestAssert.AreEqual(3, lineCells.Count);
            TestAssert.AreEqual(new GridCoord(4, 5), lineCells[0]);
            TestAssert.AreEqual(new GridCoord(5, 5), lineCells[1]);
            TestAssert.AreEqual(new GridCoord(6, 5), lineCells[2]);

            SkillConfig cone = new SkillConfig { AreaShape = AreaShape.Cone, AreaRadius = 2 };
            // depth 0: 1, depth 1: 3, depth 2: 5 => 9 tiles
            TestAssert.AreEqual(9, SkillAreaCalculator.GetAffectedCells(grid, caster, target, cone).Count);
        }

        public void BattleEngine_CtTurnOrder_HigherSpeedActsMoreOften_DeterministicPreview()
        {
            GlobalBalanceConfig balance = LoadBalance();
            SkillCatalog skills = LoadSkills();
            TerrainCatalog terrains = LoadTerrains();
            BattleGrid grid = new BattleGrid(10, 10, terrains);

            CharacterRecord fastChar = CreateChar(1, "疾风", ChakraElement.Gale, 30, 80, 30, 30, 30, 30, new[] { "sk_basic_strike" });
            CharacterRecord slowChar = CreateChar(2, "磐石", ChakraElement.Earth, 50, 10, 30, 30, 30, 30, new[] { "sk_basic_strike" });

            BattleEngine engine = new BattleEngine(
                grid,
                new[]
                {
                    new BattleUnitPlacement(fastChar, BattleTeam.Player, new GridCoord(1, 5)),
                    new BattleUnitPlacement(slowChar, BattleTeam.Enemy, new GridCoord(8, 5))
                },
                seed: 101,
                balance,
                skills,
                terrains);

            IReadOnlyList<EntityId> preview = engine.GetTurnOrderPreview(8);
            TestAssert.AreEqual(8, preview.Count);
            TestAssert.AreEqual(fastChar.Id, preview[0], "Faster unit must take the first turn.");

            int fastCount = 0;
            int slowCount = 0;
            for (int i = 0; i < preview.Count; i++)
            {
                if (preview[i] == fastChar.Id) fastCount++;
                else slowCount++;
            }
            TestAssert.IsTrue(fastCount > slowCount, "Faster unit must act more often in CT preview.");

            // 验证实际行动顺序与预览完全一致
            for (int i = 0; i < preview.Count; i++)
            {
                TestAssert.AreEqual(preview[i], engine.ActiveUnitId);
                engine.EndTurn();
            }
        }

        public void BattleEngine_Move_Skill_HighGround_KnockbackCollision_And_TerrainChange()
        {
            GlobalBalanceConfig balance = LoadBalance();
            SkillCatalog skills = LoadSkills();
            TerrainCatalog terrains = LoadTerrains();
            BattleGrid grid = new BattleGrid(10, 10, terrains);

            // 高地与阻挡墙壁
            grid.SetElevation(new GridCoord(2, 5), 2);
            grid.SetObstacle(new GridCoord(4, 5), true);

            CharacterRecord striker = CreateChar(1, "岚忍", ChakraElement.Gale, 45, 70, 50, 60, 60, 50,
                new[] { "sk_basic_strike", "sk_taijutsu_gale_kick", "sk_earth_pillar" });
            CharacterRecord target = CreateChar(2, "靶子", ChakraElement.Earth, 45, 10, 20, 20, 30, 20,
                new[] { "sk_basic_strike" });

            BattleEngine engine = new BattleEngine(
                grid,
                new[]
                {
                    new BattleUnitPlacement(striker, BattleTeam.Player, new GridCoord(1, 5)),
                    new BattleUnitPlacement(target, BattleTeam.Enemy, new GridCoord(3, 5))
                },
                seed: 202,
                balance,
                skills,
                terrains);

            TestAssert.AreEqual(striker.Id, engine.ActiveUnitId);
            BattleActionResult moveRes = engine.MoveActiveUnit(new GridCoord(2, 5));
            TestAssert.IsTrue(moveRes.Success, moveRes.FailureReason);
            TestAssert.AreEqual(new GridCoord(2, 5), engine.GetActiveUnit().Position);

            // 使用疾风连踢把目标撞向 (4,5) 障碍物，触发撞墙伤害
            int hpBefore = engine.GetUnit(target.Id).Actor.CurrentHp;
            BattleActionResult kickRes = engine.UseSkill("sk_taijutsu_gale_kick", new GridCoord(3, 5));
            TestAssert.IsTrue(kickRes.Success, kickRes.FailureReason);
            TestAssert.AreEqual(balance.KnockbackCollisionDamage, kickRes.CollisionDamageDealt);
            TestAssert.IsTrue(engine.GetUnit(target.Id).Actor.CurrentHp < hpBefore);

            // 回合流转后验证起岩术改造空地块地形为山地
            engine.EndTurn();
            while (engine.ActiveUnitId != striker.Id && engine.Outcome == BattleOutcome.InProgress)
            {
                engine.EndTurn();
            }

            if (engine.Outcome == BattleOutcome.InProgress)
            {
                GridCoord pillarTile = new GridCoord(2, 3);
                TestAssert.AreEqual(TerrainType.Plain, grid.GetCell(pillarTile).Terrain);
                BattleActionResult pillarRes = engine.UseSkill("sk_earth_pillar", pillarTile);
                TestAssert.IsTrue(pillarRes.Success, pillarRes.FailureReason);
                TestAssert.AreEqual(TerrainType.Mountain, grid.GetCell(pillarTile).Terrain);
            }
        }

        public void BattleEngine_Full4v4DeterministicBattle_ReachesVictory_AndMatchesHashOnReplay()
        {
            string hashA = RunScripted4v4Battle(20260301, out BattleOutcome outcomeA, out int turnsA);
            string hashB = RunScripted4v4Battle(20260301, out BattleOutcome outcomeB, out int turnsB);

            TestAssert.AreEqual(BattleOutcome.PlayerVictory, outcomeA, "Scripted 4v4 should conclude with PlayerVictory.");
            TestAssert.AreEqual(outcomeA, outcomeB);
            TestAssert.AreEqual(turnsA, turnsB);
            TestAssert.AreEqual(hashA, hashB, "Identical battle seed and action sequence must produce 100% identical hash.");
        }

        private string RunScripted4v4Battle(int seed, out BattleOutcome outcome, out int turnsElapsed)
        {
            GlobalBalanceConfig balance = LoadBalance();
            SkillCatalog skills = LoadSkills();
            TerrainCatalog terrains = LoadTerrains();
            BattleGrid grid = new BattleGrid(10, 10, terrains);

            List<BattleUnitPlacement> placements = new List<BattleUnitPlacement>
            {
                new BattleUnitPlacement(CreateChar(1, "青木·凛", ChakraElement.Flame, 42, 48, 52, 50, 55, 50, new[] { "sk_basic_strike", "sk_flame_fireball" }), BattleTeam.Player, new GridCoord(2, 2)),
                new BattleUnitPlacement(CreateChar(2, "苍羽·岚", ChakraElement.Gale, 38, 54, 46, 52, 50, 48, new[] { "sk_basic_strike", "sk_gale_blade" }), BattleTeam.Player, new GridCoord(2, 4)),
                new BattleUnitPlacement(CreateChar(3, "玄雷·曜", ChakraElement.Thunder, 40, 50, 48, 48, 52, 48, new[] { "sk_basic_strike", "sk_thunder_arc" }), BattleTeam.Player, new GridCoord(2, 6)),
                new BattleUnitPlacement(CreateChar(4, "白露·汐", ChakraElement.Tide, 36, 44, 50, 46, 55, 50, new[] { "sk_basic_strike", "sk_tide_surge" }), BattleTeam.Player, new GridCoord(2, 8)),

                new BattleUnitPlacement(CreateChar(11, "敌甲", ChakraElement.Gale, 24, 24, 20, 20, 25, 20, new[] { "sk_basic_strike" }), BattleTeam.Enemy, new GridCoord(6, 2)),
                new BattleUnitPlacement(CreateChar(12, "敌乙", ChakraElement.Earth, 26, 20, 20, 20, 25, 20, new[] { "sk_basic_strike" }), BattleTeam.Enemy, new GridCoord(6, 4)),
                new BattleUnitPlacement(CreateChar(13, "敌丙", ChakraElement.Flame, 22, 26, 20, 20, 25, 20, new[] { "sk_basic_strike" }), BattleTeam.Enemy, new GridCoord(6, 6)),
                new BattleUnitPlacement(CreateChar(14, "敌丁", ChakraElement.Tide, 24, 22, 20, 20, 25, 20, new[] { "sk_basic_strike" }), BattleTeam.Enemy, new GridCoord(6, 8))
            };

            BattleEngine engine = new BattleEngine(grid, placements, seed, balance, skills, terrains);

            int maxSteps = 400;
            for (int step = 0; step < maxSteps && engine.Outcome == BattleOutcome.InProgress; step++)
            {
                BattleUnit actor = engine.GetActiveUnit();
                BattleTeam enemyTeam = actor.Team == BattleTeam.Player ? BattleTeam.Enemy : BattleTeam.Player;
                IReadOnlyList<BattleUnit> enemies = engine.GetAliveUnits(enemyTeam);
                if (enemies.Count == 0) break;

                BattleUnit nearest = enemies[0];
                int bestDist = actor.Position.ManhattanDistance(nearest.Position);
                for (int i = 1; i < enemies.Count; i++)
                {
                    int d = actor.Position.ManhattanDistance(enemies[i].Position);
                    if (d < bestDist || (d == bestDist && enemies[i].UnitId < nearest.UnitId))
                    {
                        nearest = enemies[i];
                        bestDist = d;
                    }
                }

                // 尽量使用可命中的强力技能
                bool acted = TryCastBestSkill(engine, actor, nearest.Position);

                if (!actor.HasMovedThisTurn && !acted)
                {
                    ReachableMap reach = engine.GetReachableCells(actor.UnitId);
                    IReadOnlyList<GridCoord> stoppable = reach.GetStoppableCells(engine.Grid);
                    GridCoord bestPos = actor.Position;
                    int bestMoveDist = bestDist;

                    for (int i = 0; i < stoppable.Count; i++)
                    {
                        int d = stoppable[i].ManhattanDistance(nearest.Position);
                        if (d < bestMoveDist || (d == bestMoveDist && stoppable[i].CompareTo(bestPos) < 0))
                        {
                            bestMoveDist = d;
                            bestPos = stoppable[i];
                        }
                    }

                    if (bestPos != actor.Position)
                    {
                        engine.MoveActiveUnit(bestPos);
                    }
                }

                if (engine.Outcome == BattleOutcome.InProgress && !actor.HasActedThisTurn)
                {
                    TryCastBestSkill(engine, actor, nearest.Position);
                }

                if (engine.Outcome == BattleOutcome.InProgress)
                {
                    engine.EndTurn();
                }
            }

            outcome = engine.Outcome;
            turnsElapsed = engine.TotalTurnsElapsed;
            return engine.ComputeDeterministicHash();
        }

        private static bool TryCastBestSkill(BattleEngine engine, BattleUnit actor, GridCoord targetPos)
        {
            for (int s = actor.Skills.Count - 1; s >= 0; s--)
            {
                string skillId = actor.Skills[s].SkillId;
                SkillConfig skill = engine.Skills.GetRequired(skillId);
                if (skill.TargetRule != SkillTargetRule.Enemy) continue;
                if (actor.Actor.GetCooldown(skillId) > 0) continue;
                if (actor.Actor.CurrentChakra < actor.Actor.GetEffectiveChakraCost(skill, engine.Balance)) continue;

                BattleActionResult res = engine.UseSkill(skillId, targetPos);
                if (res.Success)
                {
                    return true;
                }
            }

            return false;
        }

        private static CharacterRecord CreateChar(
            long seq, string name, ChakraElement element,
            int body, int agility, int mind, int perception, int pool, int control,
            string[] skillIds)
        {
            CharacterRecord c = new CharacterRecord
            {
                Id = new EntityId(EntityKind.Character, seq),
                Name = name,
                Attributes = new CoreAttributes(body, agility, mind, perception, pool, control),
                ChakraAffinities = new ChakraAffinities(element, 60, 40, 40, 40, 40)
            };

            for (int i = 0; i < skillIds.Length; i++)
            {
                c.LearnedSkills.Add(new CharacterSkillState(skillIds[i], 1, 0));
            }
            c.LearnedSkills.Sort((a, b) => string.CompareOrdinal(a.SkillId, b.SkillId));
            return c;
        }

        private GlobalBalanceConfig LoadBalance() => new JsonConfigProvider(_configDirectory).LoadGlobalBalanceConfig();
        private SkillCatalog LoadSkills() => new JsonConfigProvider(_configDirectory).LoadSkillCatalog();
        private TerrainCatalog LoadTerrains() => new JsonConfigProvider(_configDirectory).LoadTerrainCatalog();
    }
}
