using System;
using System.Collections.Generic;
using Nindoryu.Core.Common;
using Nindoryu.Domain.Characters;
using Nindoryu.Domain.Configs;

namespace Nindoryu.Domain.NinjaArts
{
    /// <summary>
    /// 角色已习得技能的动态运行状态（与只读 SkillConfig 静态配置分离）。
    /// </summary>
    public sealed class CharacterSkillState
    {
        public string SkillId { get; set; } = string.Empty;
        public int Level { get; set; } = 1;
        public int Proficiency { get; set; }

        public CharacterSkillState() { }

        public CharacterSkillState(string skillId, int level = 1, int proficiency = 0)
        {
            SkillId = skillId ?? string.Empty;
            Level = level < 1 ? 1 : level;
            Proficiency = proficiency < 0 ? 0 : proficiency;
        }

        public void WriteToHash(DeterministicHasher hasher)
        {
            hasher.Write(SkillId);
            hasher.Write(Level);
            hasher.Write(Proficiency);
        }
    }

    /// <summary>
    /// 技能学习门槛、熟练度升级与技能综合评分服务。
    /// </summary>
    public static class SkillLearningService
    {
        public static bool CanLearn(CharacterRecord character, SkillConfig skill)
        {
            if (character == null || skill == null) return false;
            if (HasSkill(character, skill.SkillId)) return false;

            if (!string.IsNullOrEmpty(skill.RequiredBloodlineId))
            {
                if (character.Bloodline == null ||
                    !character.Bloodline.IsAwakened ||
                    !string.Equals(character.Bloodline.BloodlineId, skill.RequiredBloodlineId, StringComparison.Ordinal))
                {
                    return false;
                }
            }

            if (skill.RequiresSummonContract && string.IsNullOrEmpty(character.SummonContractId))
            {
                return false;
            }

            CoreAttributes attrs = character.Attributes;
            return attrs.Body >= skill.RequiredBody &&
                   attrs.Mind >= skill.RequiredMind &&
                   attrs.ChakraControl >= skill.RequiredChakraControl;
        }

        public static bool HasSkill(CharacterRecord character, string skillId)
        {
            return FindSkillState(character, skillId) != null;
        }

        public static CharacterSkillState FindSkillState(CharacterRecord character, string skillId)
        {
            if (character == null || character.LearnedSkills == null || string.IsNullOrEmpty(skillId))
            {
                return null;
            }

            for (int i = 0; i < character.LearnedSkills.Count; i++)
            {
                if (string.Equals(character.LearnedSkills[i].SkillId, skillId, StringComparison.Ordinal))
                {
                    return character.LearnedSkills[i];
                }
            }

            return null;
        }

        public static bool LearnSkill(CharacterRecord character, SkillConfig skill, bool ignorePrerequisites = false)
        {
            if (character == null || skill == null) return false;
            if (HasSkill(character, skill.SkillId)) return false;
            if (!ignorePrerequisites && !CanLearn(character, skill)) return false;

            character.LearnedSkills.Add(new CharacterSkillState(skill.SkillId, 1, 0));
            character.LearnedSkills.Sort((a, b) => string.CompareOrdinal(a.SkillId, b.SkillId));
            return true;
        }

        /// <summary>
        /// 为角色已习得技能增加熟练度并处理自动升级，返回本次升级次数。
        /// </summary>
        public static int AddProficiency(CharacterRecord character, string skillId, int amount, GlobalBalanceConfig balance)
        {
            if (balance == null) throw new ArgumentNullException(nameof(balance));
            if (amount <= 0) return 0;

            CharacterSkillState state = FindSkillState(character, skillId);
            if (state == null || state.Level >= balance.MaxSkillLevel)
            {
                return 0;
            }

            state.Proficiency += amount;
            int levelsGained = 0;

            while (state.Level < balance.MaxSkillLevel && state.Proficiency >= balance.SkillProficiencyPerLevel)
            {
                state.Proficiency -= balance.SkillProficiencyPerLevel;
                state.Level++;
                levelsGained++;
            }

            if (state.Level >= balance.MaxSkillLevel)
            {
                state.Proficiency = 0;
            }

            return levelsGained;
        }

        public static double GetEffectiveSkillMultiplier(double baseMultiplier, int skillLevel, GlobalBalanceConfig balance)
        {
            if (balance == null) throw new ArgumentNullException(nameof(balance));
            int effectiveLevel = skillLevel < 1 ? 1 : skillLevel;
            return baseMultiplier * (1.0 + ((effectiveLevel - 1) * balance.SkillLevelBonusPerLevel));
        }

        /// <summary>
        /// 计算角色已习得忍术的综合质量分，用于接入 PowerRatingCalculator。
        /// </summary>
        public static double ComputeCharacterSkillQualityScore(CharacterRecord character, SkillCatalog catalog, GlobalBalanceConfig balance)
        {
            if (character == null || catalog == null || balance == null || character.LearnedSkills == null || character.LearnedSkills.Count == 0)
            {
                return 0.0;
            }

            double total = 0.0;
            for (int i = 0; i < character.LearnedSkills.Count; i++)
            {
                CharacterSkillState state = character.LearnedSkills[i];
                if (!catalog.TryGet(state.SkillId, out SkillConfig skill))
                {
                    continue;
                }

                double rankWeight = ((int)skill.Rank + 1) * 5.0;
                double levelScale = 1.0 + ((Math.Max(1, state.Level) - 1) * 0.25);
                total += rankWeight * levelScale;
            }

            return total;
        }
    }
}
