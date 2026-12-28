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
}
#endif
