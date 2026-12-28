using System;
using Nindoryu.Core.EventBus;
using Nindoryu.Core.Random;
using Nindoryu.Domain.Configs;
using Nindoryu.Domain.World;

namespace Nindoryu.Domain.Characters
{
    /// <summary>
    /// 血统遗传、纯度衰退、隔代遗传、觉醒判定与加成计算服务。
    /// 严格遵循“不叠加父母双血统”原则：子嗣至多拥有一个显性主血统和一个隐性携带基因。
    /// </summary>
    public static class BloodlineSystem
    {
        private const int MinActivePurity = 15;
        private const int MinAwakeningPotential = 10;

        public static CharacterBloodlineState CreateInitialBloodline(
            string bloodlineId,
            int purity,
            bool awakened,
            int awakeningPotential)
        {
            string normalizedId = string.IsNullOrWhiteSpace(bloodlineId)
                ? BloodlineCatalog.CommonBloodlineId
                : bloodlineId;

            bool isCommon = string.Equals(normalizedId, BloodlineCatalog.CommonBloodlineId, StringComparison.Ordinal);
            return new CharacterBloodlineState
            {
                BloodlineId = normalizedId,
                RecessiveBloodlineId = string.Empty,
                Purity = isCommon ? 100 : ClampInt(purity, MinActivePurity, 100),
                IsAwakened = !isCommon && awakened,
                AwakeningPotential = ClampInt(awakeningPotential, MinAwakeningPotential, 100)
            };
        }

        public static CharacterBloodlineState InheritBloodline(
            CharacterBloodlineState father,
            CharacterBloodlineState mother,
            BloodlineCatalog catalog,
            GlobalBalanceConfig balance,
            DeterministicRng rng)
        {
            if (catalog == null) throw new ArgumentNullException(nameof(catalog));
            if (balance == null) throw new ArgumentNullException(nameof(balance));
            if (rng == null) throw new ArgumentNullException(nameof(rng));

            CharacterBloodlineState fState = father ?? new CharacterBloodlineState();
            CharacterBloodlineState mState = mother ?? new CharacterBloodlineState();

            string fCand = ResolveCandidateGene(fState, catalog, rng, out int fPurity);
            string mCand = ResolveCandidateGene(mState, catalog, rng, out int mPurity);

            bool fActive = !IsCommon(fCand);
            bool mActive = !IsCommon(mCand);

            int avgPotential = (fState.AwakeningPotential + mState.AwakeningPotential) / 2;
            int childPotential = ClampInt(avgPotential + rng.NextInt(-10, 11), MinAwakeningPotential, 100);

            // 双方均无非凡血统
            if (!fActive && !mActive)
            {
                return new CharacterBloodlineState
                {
                    BloodlineId = BloodlineCatalog.CommonBloodlineId,
                    RecessiveBloodlineId = string.Empty,
                    Purity = 100,
                    IsAwakened = false,
                    AwakeningPotential = childPotential
                };
            }

            // 同源父母：纯度增强并提高遗传成功率
            if (fActive && mActive && string.Equals(fCand, mCand, StringComparison.Ordinal))
            {
                BloodlineConfig cfg = catalog.GetRequired(fCand);
                int purity = ClampInt(((fPurity + mPurity) / 2) + balance.SameBloodlinePurityBonus, MinActivePurity, 100);
                double inheritChance = Math.Min(0.98, cfg.InheritChance + 0.15);

                if (rng.NextDouble() < inheritChance)
                {
                    return new CharacterBloodlineState
                    {
                        BloodlineId = fCand,
                        RecessiveBloodlineId = string.Empty,
                        Purity = purity,
                        IsAwakened = false,
                        AwakeningPotential = childPotential
                    };
                }

                return new CharacterBloodlineState
                {
                    BloodlineId = BloodlineCatalog.CommonBloodlineId,
                    RecessiveBloodlineId = fCand,
                    Purity = 100,
                    IsAwakened = false,
                    AwakeningPotential = childPotential
                };
            }

            // 混合遗传：双方为不同非凡血统，仅择一为主候选，另一方至多作为隐性基因保留，绝不叠加
            if (fActive && mActive)
            {
                BloodlineConfig fCfg = catalog.GetRequired(fCand);
                BloodlineConfig mCfg = catalog.GetRequired(mCand);

                double fWeight = Math.Max(0.01, fCfg.InheritChance * fPurity);
                double mWeight = Math.Max(0.01, mCfg.InheritChance * mPurity);
                bool chooseFather = (rng.NextDouble() * (fWeight + mWeight)) < fWeight;

                string primaryId = chooseFather ? fCand : mCand;
                string secondaryId = chooseFather ? mCand : fCand;
                BloodlineConfig primaryCfg = chooseFather ? fCfg : mCfg;
                int basePurity = chooseFather ? fPurity : mPurity;
                int decayedPurity = ClampInt(basePurity - primaryCfg.DecayPerGeneration, MinActivePurity, 100);

                if (rng.NextDouble() < primaryCfg.InheritChance)
                {
                    return new CharacterBloodlineState
                    {
                        BloodlineId = primaryId,
                        RecessiveBloodlineId = secondaryId,
                        Purity = decayedPurity,
                        IsAwakened = false,
                        AwakeningPotential = childPotential
                    };
                }

                return new CharacterBloodlineState
                {
                    BloodlineId = BloodlineCatalog.CommonBloodlineId,
                    RecessiveBloodlineId = primaryId,
                    Purity = 100,
                    IsAwakened = false,
                    AwakeningPotential = childPotential
                };
            }

            // 单方携带非凡血统
            string singleId = fActive ? fCand : mCand;
            int singlePurity = fActive ? fPurity : mPurity;
            BloodlineConfig singleCfg = catalog.GetRequired(singleId);

            double effectiveChance = singleCfg.InheritChance * (singlePurity / 100.0);
            if (rng.NextDouble() < effectiveChance)
            {
                int decayedPurity = ClampInt(singlePurity - singleCfg.DecayPerGeneration, MinActivePurity, 100);
                return new CharacterBloodlineState
                {
                    BloodlineId = singleId,
                    RecessiveBloodlineId = string.Empty,
                    Purity = decayedPurity,
                    IsAwakened = false,
                    AwakeningPotential = childPotential
                };
            }

            string recessive = rng.NextDouble() < 0.50 ? singleId : string.Empty;
            return new CharacterBloodlineState
            {
                BloodlineId = BloodlineCatalog.CommonBloodlineId,
                RecessiveBloodlineId = recessive,
                Purity = 100,
                IsAwakened = false,
                AwakeningPotential = childPotential
            };
        }

        public static bool CanAttemptAwakening(CharacterRecord character, int ageYears, BloodlineCatalog catalog)
        {
            if (character == null || catalog == null || !character.IsAlive || character.Bloodline == null)
            {
                return false;
            }

            if (character.Bloodline.IsAwakened || IsCommon(character.Bloodline.BloodlineId))
            {
                return false;
            }

            if (!catalog.TryGet(character.Bloodline.BloodlineId, out BloodlineConfig cfg))
            {
                return false;
            }

            return ageYears >= cfg.AwakeningMinAge && character.CombatExperience >= cfg.AwakeningMinCombatExp;
        }

        public static bool TryAwaken(
            WorldState world,
            CharacterRecord character,
            int ageYears,
            BloodlineCatalog catalog,
            DeterministicRng rng,
            IEventBus eventBus = null,
            bool forceForTest = false)
        {
            if (world == null) throw new ArgumentNullException(nameof(world));
            if (character == null || catalog == null || rng == null) return false;

            if (!CanAttemptAwakening(character, ageYears, catalog))
            {
                return false;
            }

            BloodlineConfig cfg = catalog.GetRequired(character.Bloodline.BloodlineId);
            double purityFactor = 0.40 + (0.60 * (character.Bloodline.Purity / 100.0));
            double potentialFactor = 0.50 + (0.50 * (character.Bloodline.AwakeningPotential / 100.0));
            double chance = Math.Min(0.95, cfg.ManifestChance * purityFactor * potentialFactor);

            if (!forceForTest && rng.NextDouble() >= chance)
            {
                return false;
            }

            character.Bloodline.IsAwakened = true;
            character.AddBiography(
                world.CurrentDay,
                "Bloodline",
                "觉醒了【" + cfg.Name + "】（纯度 " + character.Bloodline.Purity + "%）。",
                character.ClanId);

            world.AddHistory(
                "BloodlineAwakened",
                character.Name + " 觉醒了【" + cfg.Name + "】。",
                character.Id,
                character.ClanId);

            eventBus?.Publish(new BloodlineAwakenedEvent(world.CurrentDay, character.Id, cfg.BloodlineId, character.Bloodline.Purity));
            return true;
        }

        public static StatBonus GetActiveStatBonus(CharacterRecord character, BloodlineCatalog catalog)
        {
            if (character == null || catalog == null || character.Bloodline == null) return default;
            if (!character.Bloodline.IsAwakened || IsCommon(character.Bloodline.BloodlineId)) return default;
            if (!catalog.TryGet(character.Bloodline.BloodlineId, out BloodlineConfig cfg)) return default;
            return cfg.ToStatBonus();
        }

        public static double GetActiveTrainingBonus(CharacterRecord character, BloodlineCatalog catalog)
        {
            if (character == null || catalog == null || character.Bloodline == null) return 0.0;
            if (!character.Bloodline.IsAwakened || IsCommon(character.Bloodline.BloodlineId)) return 0.0;
            if (!catalog.TryGet(character.Bloodline.BloodlineId, out BloodlineConfig cfg)) return 0.0;
            return cfg.TrainingSpeedBonus;
        }

        public static bool IsCommon(string bloodlineId)
        {
            return string.IsNullOrEmpty(bloodlineId) ||
                   string.Equals(bloodlineId, BloodlineCatalog.CommonBloodlineId, StringComparison.Ordinal);
        }

        private static string ResolveCandidateGene(
            CharacterBloodlineState state,
            BloodlineCatalog catalog,
            DeterministicRng rng,
            out int effectivePurity)
        {
            if (!IsCommon(state.BloodlineId) && catalog.TryGet(state.BloodlineId, out _))
            {
                effectivePurity = ClampInt(state.Purity, MinActivePurity, 100);
                return state.BloodlineId;
            }

            // 显性为凡脉且携带隐性基因时，按 atavismChance 触发隔代遗传
            if (!IsCommon(state.RecessiveBloodlineId) &&
                catalog.TryGet(state.RecessiveBloodlineId, out BloodlineConfig recCfg) &&
                rng.NextDouble() < recCfg.AtavismChance)
            {
                effectivePurity = ClampInt(45 - (recCfg.DecayPerGeneration / 2), MinActivePurity, 100);
                return recCfg.BloodlineId;
            }

            effectivePurity = 100;
            return BloodlineCatalog.CommonBloodlineId;
        }

        private static int ClampInt(int value, int min, int max)
        {
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }
    }
}
