using System;
using System.Collections.Generic;
using Nindoryu.Domain.Battle;
using Nindoryu.Domain.World;

namespace Nindoryu.Domain.NinjaArts
{
    public enum SkillType
    {
        BasicAttack = 0,
        Taijutsu = 1,
        Ninjutsu = 2,
        Genjutsu = 3,
        Medical = 4,
        Tactical = 5
    }

    public enum SkillRank
    {
        E = 0,
        D = 1,
        C = 2,
        B = 3,
        A = 4,
        S = 5
    }

    public enum AreaShape
    {
        Single = 0,
        Self = 1,
        Line = 2,
        Cross = 3,
        Circle = 4,
        Cone = 5
    }

    public enum SkillTargetRule
    {
        Enemy = 0,
        Ally = 1,
        Self = 2,
        AnyTile = 3
    }

    public enum SkillEffectKind
    {
        Damage = 0,
        Heal = 1,
        Shield = 2,
        ApplyStatus = 3,
        DispelDebuffs = 4,
        Knockback = 5,
        ChangeTerrain = 6,
        Summon = 7
    }

    public enum StatusEffectType
    {
        None = 0,
        Burn = 1,
        Paralyze = 2,
        Wet = 3,
        Stealth = 4,
        Substitution = 5,
        AttackUp = 6,
        DefenseUp = 7,
        SpeedDown = 8
    }

    public static class StatusEffectRules
    {
        public static bool IsDebuff(StatusEffectType type)
        {
            return type == StatusEffectType.Burn ||
                   type == StatusEffectType.Paralyze ||
                   type == StatusEffectType.Wet ||
                   type == StatusEffectType.SpeedDown;
        }
    }

    /// <summary>
    /// 技能单一模块化效果配置（纯 C# 只读配置 DTO，从 skills_base.json 加载）。
    /// </summary>
    public sealed class SkillEffectConfig
    {
        public SkillEffectKind Kind { get; set; }
        public DamageCategory DamageCategory { get; set; } = DamageCategory.Ninjutsu;
        public double PowerMultiplier { get; set; }
        public StatusEffectType StatusType { get; set; } = StatusEffectType.None;
        public double TriggerChance { get; set; } = 1.0;
        public int DurationTurns { get; set; }
        public int Magnitude { get; set; }
        public TerrainType TargetTerrain { get; set; } = TerrainType.Plain;
        public string SummonId { get; set; } = string.Empty;

        public void Validate(string skillId)
        {
            if (PowerMultiplier < 0.0)
                throw new InvalidOperationException("Skill " + skillId + " has negative PowerMultiplier.");
            if (TriggerChance < 0.0 || TriggerChance > 1.0)
                throw new InvalidOperationException("Skill " + skillId + " has TriggerChance outside [0, 1].");
            if (DurationTurns < 0)
                throw new InvalidOperationException("Skill " + skillId + " has negative DurationTurns.");
            if (Kind == SkillEffectKind.Damage && PowerMultiplier <= 0.0)
                throw new InvalidOperationException("Damage effect in skill " + skillId + " must have PowerMultiplier > 0.");
            if ((Kind == SkillEffectKind.Heal || Kind == SkillEffectKind.Shield) && PowerMultiplier <= 0.0)
                throw new InvalidOperationException(Kind + " effect in skill " + skillId + " must have PowerMultiplier > 0.");
            if (Kind == SkillEffectKind.ApplyStatus && (StatusType == StatusEffectType.None || DurationTurns < 1))
                throw new InvalidOperationException("ApplyStatus effect in skill " + skillId + " requires valid StatusType and DurationTurns >= 1.");
            if (Kind == SkillEffectKind.Knockback && Magnitude < 1)
                throw new InvalidOperationException("Knockback effect in skill " + skillId + " requires Magnitude >= 1.");
        }
    }

    /// <summary>
    /// 统一数据驱动技能定义（与运行时熟练度/冷却彻底分离）。
    /// </summary>
    public sealed class SkillConfig
    {
        public string SkillId { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public SkillType SkillType { get; set; } = SkillType.Ninjutsu;
        public ChakraElement Element { get; set; } = ChakraElement.None;
        public SkillRank Rank { get; set; } = SkillRank.C;
        public int ChakraCost { get; set; }
        public int Cooldown { get; set; }
        public int MinRange { get; set; }
        public int MaxRange { get; set; } = 1;
        public AreaShape AreaShape { get; set; } = AreaShape.Single;
        public int AreaRadius { get; set; }
        public SkillTargetRule TargetRule { get; set; } = SkillTargetRule.Enemy;
        public bool CanUseAfterMove { get; set; } = true;
        public bool EndsTurn { get; set; } = true;
        public int RequiredBody { get; set; }
        public int RequiredMind { get; set; }
        public int RequiredChakraControl { get; set; }
        public string RequiredBloodlineId { get; set; } = string.Empty;
        public bool RequiresSummonContract { get; set; }
        public List<SkillEffectConfig> Effects { get; set; } = new List<SkillEffectConfig>();

        public void Validate()
        {
            if (string.IsNullOrWhiteSpace(SkillId)) throw new InvalidOperationException("SkillId cannot be empty.");
            if (string.IsNullOrWhiteSpace(Name)) throw new InvalidOperationException("Skill " + SkillId + " Name cannot be empty.");
            if (ChakraCost < 0) throw new InvalidOperationException("Skill " + SkillId + " ChakraCost cannot be negative.");
            if (Cooldown < 0) throw new InvalidOperationException("Skill " + SkillId + " Cooldown cannot be negative.");
            if (MinRange < 0 || MaxRange < MinRange) throw new InvalidOperationException("Skill " + SkillId + " has invalid range.");
            if (AreaRadius < 0) throw new InvalidOperationException("Skill " + SkillId + " AreaRadius cannot be negative.");
            if (RequiredBody < 0 || RequiredMind < 0 || RequiredChakraControl < 0)
                throw new InvalidOperationException("Skill " + SkillId + " has negative attribute requirement.");
            if (Effects == null || Effects.Count == 0)
                throw new InvalidOperationException("Skill " + SkillId + " must declare at least one effect.");

            for (int i = 0; i < Effects.Count; i++)
            {
                if (Effects[i] == null)
                    throw new InvalidOperationException("Skill " + SkillId + " contains a null effect.");
                Effects[i].Validate(SkillId);
            }
        }
    }

    /// <summary>
    /// 只读技能目录，按 SkillId 确定性排序并支持按 ID / 元素检索。
    /// </summary>
    public sealed class SkillCatalog
    {
        private readonly Dictionary<string, SkillConfig> _byId;
        public int SchemaVersion { get; }
        public IReadOnlyList<SkillConfig> AllSkills { get; }

        public SkillCatalog(int schemaVersion, IEnumerable<SkillConfig> skills)
        {
            SchemaVersion = schemaVersion;
            _byId = new Dictionary<string, SkillConfig>(StringComparer.Ordinal);
            List<SkillConfig> ordered = new List<SkillConfig>();

            if (skills != null)
            {
                foreach (SkillConfig skill in skills)
                {
                    if (skill == null) continue;
                    skill.Validate();
                    if (_byId.ContainsKey(skill.SkillId))
                    {
                        throw new InvalidOperationException("Duplicate SkillId in SkillCatalog: " + skill.SkillId);
                    }

                    _byId[skill.SkillId] = skill;
                    ordered.Add(skill);
                }
            }

            ordered.Sort((a, b) => string.CompareOrdinal(a.SkillId, b.SkillId));
            AllSkills = ordered;
            Validate();
        }

        public void Validate()
        {
            if (SchemaVersion < 1) throw new InvalidOperationException("SkillCatalog.SchemaVersion must be >= 1.");
            if (AllSkills.Count == 0) throw new InvalidOperationException("SkillCatalog must contain at least one skill.");
        }

        public bool TryGet(string skillId, out SkillConfig skill)
        {
            if (string.IsNullOrEmpty(skillId))
            {
                skill = null;
                return false;
            }

            return _byId.TryGetValue(skillId, out skill);
        }

        public SkillConfig GetRequired(string skillId)
        {
            if (!TryGet(skillId, out SkillConfig skill))
            {
                throw new KeyNotFoundException("Skill not found in SkillCatalog: " + skillId);
            }

            return skill;
        }

        public IReadOnlyList<SkillConfig> GetByElement(ChakraElement element)
        {
            List<SkillConfig> result = new List<SkillConfig>();
            for (int i = 0; i < AllSkills.Count; i++)
            {
                if (AllSkills[i].Element == element)
                {
                    result.Add(AllSkills[i]);
                }
            }

            return result;
        }

        public IReadOnlyList<SkillConfig> GetByRank(SkillRank rank)
        {
            List<SkillConfig> result = new List<SkillConfig>();
            for (int i = 0; i < AllSkills.Count; i++)
            {
                if (AllSkills[i].Rank == rank)
                {
                    result.Add(AllSkills[i]);
                }
            }

            return result;
        }

        public IReadOnlyList<SkillConfig> GetByBloodline(string bloodlineId)
        {
            List<SkillConfig> result = new List<SkillConfig>();
            if (string.IsNullOrEmpty(bloodlineId)) return result;
            for (int i = 0; i < AllSkills.Count; i++)
            {
                if (string.Equals(AllSkills[i].RequiredBloodlineId, bloodlineId, StringComparison.Ordinal))
                {
                    result.Add(AllSkills[i]);
                }
            }

            return result;
        }
    }
}
