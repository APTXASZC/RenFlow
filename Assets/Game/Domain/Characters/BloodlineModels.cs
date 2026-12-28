using System;
using System.Collections.Generic;
using Nindoryu.Core.Common;
using Nindoryu.Domain.NinjaArts;

namespace Nindoryu.Domain.Characters
{
    /// <summary>
    /// 血统四层等级（普通 / 优秀 / 特殊 / 传承）。
    /// </summary>
    public enum BloodlineTier
    {
        Common = 0,
        Superior = 1,
        Special = 2,
        Legacy = 3
    }

    /// <summary>
    /// 血统层级显示名称扩展方法。
    /// </summary>
    public static class BloodlineTierExtensions
    {
        public static string ToDisplayName(this BloodlineTier tier)
        {
            switch (tier)
            {
                case BloodlineTier.Common: return "普通血统";
                case BloodlineTier.Superior: return "优秀血统";
                case BloodlineTier.Special: return "特殊血统";
                case BloodlineTier.Legacy: return "传承血统";
                default: return "未知";
            }
        }
    }

    /// <summary>
    /// 血统静态配置 DTO（从 bloodlines.json 加载，运行时只读）。
    /// </summary>
    public sealed class BloodlineConfig
    {
        public string BloodlineId { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public BloodlineTier Tier { get; set; } = BloodlineTier.Common;

        public double InheritChance { get; set; }
        public double ManifestChance { get; set; }
        public double AtavismChance { get; set; }
        public int DecayPerGeneration { get; set; }
        public int AwakeningMinAge { get; set; }
        public int AwakeningMinCombatExp { get; set; }
        public ChakraElement PrimaryElementBias { get; set; } = ChakraElement.None;

        public int BodyTalentBonus { get; set; }
        public int ChakraTalentBonus { get; set; }
        public int NinjutsuTalentBonus { get; set; }
        public int TaijutsuTalentBonus { get; set; }
        public int GenjutsuTalentBonus { get; set; }
        public int CombatTalentBonus { get; set; }
        public double TrainingSpeedBonus { get; set; }

        public int BonusMaxHp { get; set; }
        public int BonusMaxChakra { get; set; }
        public int BonusPhysicalAttack { get; set; }
        public int BonusNinjutsuAttack { get; set; }
        public int BonusPhysicalDefense { get; set; }
        public int BonusNinjutsuDefense { get; set; }
        public int BonusActionSpeed { get; set; }
        public double BonusAccuracy { get; set; }
        public double BonusEvasion { get; set; }
        public double BonusCritChance { get; set; }

        public StatBonus ToStatBonus()
        {
            return new StatBonus(
                maxHp: BonusMaxHp,
                maxChakra: BonusMaxChakra,
                physicalAttack: BonusPhysicalAttack,
                ninjutsuAttack: BonusNinjutsuAttack,
                physicalDefense: BonusPhysicalDefense,
                ninjutsuDefense: BonusNinjutsuDefense,
                accuracy: BonusAccuracy,
                evasion: BonusEvasion,
                critChance: BonusCritChance,
                actionSpeed: BonusActionSpeed);
        }

        public void Validate()
        {
            if (string.IsNullOrWhiteSpace(BloodlineId))
                throw new InvalidOperationException("BloodlineConfig.BloodlineId cannot be empty.");
            if (string.IsNullOrWhiteSpace(Name))
                throw new InvalidOperationException("Bloodline " + BloodlineId + " Name cannot be empty.");
            if (InheritChance < 0.0 || InheritChance > 1.0)
                throw new InvalidOperationException("Bloodline " + BloodlineId + " InheritChance must be in [0, 1].");
            if (ManifestChance < 0.0 || ManifestChance > 1.0)
                throw new InvalidOperationException("Bloodline " + BloodlineId + " ManifestChance must be in [0, 1].");
            if (AtavismChance < 0.0 || AtavismChance > 1.0)
                throw new InvalidOperationException("Bloodline " + BloodlineId + " AtavismChance must be in [0, 1].");
            if (DecayPerGeneration < 0 || DecayPerGeneration > 100)
                throw new InvalidOperationException("Bloodline " + BloodlineId + " DecayPerGeneration must be in [0, 100].");
            if (AwakeningMinAge < 0)
                throw new InvalidOperationException("Bloodline " + BloodlineId + " AwakeningMinAge cannot be negative.");
            if (AwakeningMinCombatExp < 0)
                throw new InvalidOperationException("Bloodline " + BloodlineId + " AwakeningMinCombatExp cannot be negative.");
            if (TrainingSpeedBonus < 0.0 || TrainingSpeedBonus > 2.0)
                throw new InvalidOperationException("Bloodline " + BloodlineId + " TrainingSpeedBonus must be in [0, 2].");
        }
    }

    /// <summary>
    /// 血统静态配置目录（只读索引，必须包含凡脉 bl_common）。
    /// </summary>
    public sealed class BloodlineCatalog
    {
        public const string CommonBloodlineId = "bl_common";

        private readonly Dictionary<string, BloodlineConfig> _byId;
        public int SchemaVersion { get; }
        public IReadOnlyList<BloodlineConfig> AllBloodlines { get; }

        public BloodlineCatalog(int schemaVersion, IEnumerable<BloodlineConfig> bloodlines)
        {
            SchemaVersion = schemaVersion;
            _byId = new Dictionary<string, BloodlineConfig>(StringComparer.Ordinal);
            List<BloodlineConfig> ordered = new List<BloodlineConfig>();

            if (bloodlines != null)
            {
                foreach (BloodlineConfig cfg in bloodlines)
                {
                    if (cfg == null) continue;
                    cfg.Validate();
                    if (_byId.ContainsKey(cfg.BloodlineId))
                    {
                        throw new InvalidOperationException("Duplicate BloodlineId in BloodlineCatalog: " + cfg.BloodlineId);
                    }
                    _byId[cfg.BloodlineId] = cfg;
                    ordered.Add(cfg);
                }
            }

            ordered.Sort((a, b) => string.CompareOrdinal(a.BloodlineId, b.BloodlineId));
            AllBloodlines = ordered;
            Validate();
        }

        public void Validate()
        {
            if (SchemaVersion < 1)
                throw new InvalidOperationException("BloodlineCatalog.SchemaVersion must be >= 1.");
            if (!_byId.ContainsKey(CommonBloodlineId))
                throw new InvalidOperationException("BloodlineCatalog must define common bloodline: " + CommonBloodlineId);
        }

        public bool TryGet(string bloodlineId, out BloodlineConfig config)
        {
            if (string.IsNullOrEmpty(bloodlineId))
            {
                config = null;
                return false;
            }
            return _byId.TryGetValue(bloodlineId, out config);
        }

        public BloodlineConfig GetRequired(string bloodlineId)
        {
            if (!TryGet(bloodlineId, out BloodlineConfig cfg))
            {
                throw new KeyNotFoundException("Bloodline not found: " + bloodlineId);
            }
            return cfg;
        }
    }

    /// <summary>
    /// 角色持久化血统运行态（单显性主血统 + 可选隐性血统支持隔代遗传，杜绝父母双血统叠加）。
    /// </summary>
    public sealed class CharacterBloodlineState
    {
        public string BloodlineId { get; set; } = BloodlineCatalog.CommonBloodlineId;
        public string RecessiveBloodlineId { get; set; } = string.Empty;
        public int Purity { get; set; } = 100;
        public bool IsAwakened { get; set; }
        public int AwakeningPotential { get; set; } = 50;

        public void WriteToHash(DeterministicHasher hasher)
        {
            hasher.Write(BloodlineId ?? BloodlineCatalog.CommonBloodlineId);
            hasher.Write(RecessiveBloodlineId ?? string.Empty);
            hasher.Write(Purity);
            hasher.Write(IsAwakened);
            hasher.Write(AwakeningPotential);
        }
    }
}
