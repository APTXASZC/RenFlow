#if UNITY_INCLUDE_TESTS
using System.IO;
using Nindoryu.TestSpecs;
using NUnit.Framework;

namespace Nindoryu.Tests.EditMode
{
    public sealed class M1EditModeTests
    {
        private M1CharacterAndDamageTests _specs;

        [SetUp]
        public void SetUp()
        {
            string configDir = Path.Combine(UnityEngine.Application.dataPath, "Game", "Content", "Configs");
            _specs = new M1CharacterAndDamageTests(configDir);
        }

        [Test] public void TalentGrade_MapsFullScoreRange1To100_Accurately() => _specs.TalentGrade_MapsFullScoreRange1To100_Accurately();
        [Test] public void DerivedCombatStats_ScalesMonotonically_AndRespectsCaps() => _specs.DerivedCombatStats_ScalesMonotonically_AndRespectsCaps();
        [Test] public void PowerRating_CoversAllRanks_F_Through_SSS() => _specs.PowerRating_CoversAllRanks_F_Through_SSS();
        [Test] public void DamageCalculator_RatioMitigation_SmoothScaling_NoZeroCliff() => _specs.DamageCalculator_RatioMitigation_SmoothScaling_NoZeroCliff();
        [Test] public void DamageCalculator_ElementCritVariance_And_Determinism() => _specs.DamageCalculator_ElementCritVariance_And_Determinism();
        [Test] public void WorldGenerator_And_SaveLoad_PreserveTalentsAndCombatExp_Deterministically() => _specs.WorldGenerator_And_SaveLoad_PreserveTalentsAndCombatExp_Deterministically();
    }

    public sealed class M1NinjaArtsEditModeTests
    {
        private M1NinjaArtsTests _specs;

        [SetUp]
        public void SetUp()
        {
            string configDir = Path.Combine(UnityEngine.Application.dataPath, "Game", "Content", "Configs");
            _specs = new M1NinjaArtsTests(configDir);
        }

        [Test] public void ElementRules_FiveElementCycle_And_TerrainSynergies() => _specs.ElementRules_FiveElementCycle_And_TerrainSynergies();
        [Test] public void SkillCatalog_LoadsAndValidatesAllBaseSkills() => _specs.SkillCatalog_LoadsAndValidatesAllBaseSkills();
        [Test] public void SkillLearning_Prerequisites_ProficiencyLevelUp_And_PowerQualityScore() => _specs.SkillLearning_Prerequisites_ProficiencyLevelUp_And_PowerQualityScore();
        [Test] public void SkillPipeline_ChakraCostReduction_Cooldown_And_DamageExecution() => _specs.SkillPipeline_ChakraCostReduction_Cooldown_And_DamageExecution();
        [Test] public void SkillPipeline_StealthAmbush_And_SubstitutionIntercept() => _specs.SkillPipeline_StealthAmbush_And_SubstitutionIntercept();
        [Test] public void SkillPipeline_Heal_Shield_Dispel_And_StatusTurnTick() => _specs.SkillPipeline_Heal_Shield_Dispel_And_StatusTurnTick();
        [Test] public void SkillPipeline_WetThunderSynergy_And_SaveLoadRoundtrip() => _specs.SkillPipeline_WetThunderSynergy_And_SaveLoadRoundtrip();
    }

    public sealed class M1BattleEngineEditModeTests
    {
        private M1BattleEngineTests _specs;

        [SetUp]
        public void SetUp()
        {
            string configDir = Path.Combine(UnityEngine.Application.dataPath, "Game", "Content", "Configs");
            _specs = new M1BattleEngineTests(configDir);
        }

        [Test] public void TerrainCatalog_LoadsAll10Terrains_AndValidates() => _specs.TerrainCatalog_LoadsAll10Terrains_AndValidates();
        [Test] public void GridPathfinder_AStar_And_ReachableCells_RespectCostsObstaclesElevationAndTeams() => _specs.GridPathfinder_AStar_And_ReachableCells_RespectCostsObstaclesElevationAndTeams();
        [Test] public void LineOfSight_BlockedByMountainAndObstacle_ClearFromHighGround() => _specs.LineOfSight_BlockedByMountainAndObstacle_ClearFromHighGround();
        [Test] public void SkillAreaCalculator_CoversAllShapes_SingleCrossCircleLineCone() => _specs.SkillAreaCalculator_CoversAllShapes_SingleCrossCircleLineCone();
        [Test] public void BattleEngine_CtTurnOrder_HigherSpeedActsMoreOften_DeterministicPreview() => _specs.BattleEngine_CtTurnOrder_HigherSpeedActsMoreOften_DeterministicPreview();
        [Test] public void BattleEngine_Move_Skill_HighGround_KnockbackCollision_And_TerrainChange() => _specs.BattleEngine_Move_Skill_HighGround_KnockbackCollision_And_TerrainChange();
        [Test] public void BattleEngine_Full4v4DeterministicBattle_ReachesVictory_AndMatchesHashOnReplay() => _specs.BattleEngine_Full4v4DeterministicBattle_ReachesVictory_AndMatchesHashOnReplay();
    }

    public sealed class M1BattleAiEditModeTests
    {
        private M1BattleAiTests _specs;

        [SetUp]
        public void SetUp()
        {
            string configDir = Path.Combine(UnityEngine.Application.dataPath, "Game", "Content", "Configs");
            _specs = new M1BattleAiTests(configDir);
        }

        [Test] public void TacticalLayer_SelectsPosture_BasedOnTeamHealthAndNumbers() => _specs.TacticalLayer_SelectsPosture_BasedOnTeamHealthAndNumbers();
        [Test] public void UnitAi_PrioritizesLethalKill_AndAvoidsBurningTile() => _specs.UnitAi_PrioritizesLethalKill_AndAvoidsBurningTile();
        [Test] public void UnitAi_UsesMedicalHealOnCriticallyWoundedAlly() => _specs.UnitAi_UsesMedicalHealOnCriticallyWoundedAlly();
        [Test] public void UnitAi_UsesStealthAndSubstitutionTactically() => _specs.UnitAi_UsesStealthAndSubstitutionTactically();
        [Test] public void AutoBattle_SameSeed_Produces100PercentIdenticalBattleHash() => _specs.AutoBattle_SameSeed_Produces100PercentIdenticalBattleHash();
        [Test] public void BattleBenchmark_100Matches_HealthyRoundsLowDrawsBalancedWinRate() => _specs.BattleBenchmark_100Matches_HealthyRoundsLowDrawsBalancedWinRate();
    }
}
#endif
