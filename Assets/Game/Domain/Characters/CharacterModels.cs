using System;
using System.Collections.Generic;
using Nindoryu.Core.Common;
using Nindoryu.Domain.Clans;
using Nindoryu.Domain.NinjaArts;

namespace Nindoryu.Domain.Characters
{
    /// <summary>
    /// 人物模拟 LOD 分级：Tier1 完整每日模拟，Tier2 轻量月度推演，Tier3 统计人口池。
    /// </summary>
    public enum SimulationTier
    {
        Tier1Full = 1,
        Tier2Light = 2,
        Tier3Statistical = 3
    }

    /// <summary>
    /// 社会身份维度（与组织身份、职级身份解耦）。
    /// </summary>
    public enum SocialIdentity
    {
        Civilian = 0,
        Ninja = 1,
        Merchant = 2,
        Noble = 3
    }

    /// <summary>
    /// 忍者职级维度。
    /// </summary>
    public enum NinjaRank
    {
        None = 0,
        Academy = 1,
        Genin = 2,
        Chunin = 3,
        SpecialJonin = 4,
        Jonin = 5,
        Kage = 6
    }

    /// <summary>
    /// 精简 6 维基础属性模型（整数存储杜绝跨平台浮点漂移）。
    /// </summary>
    public sealed class CoreAttributes
    {
        public int Body { get; set; }
        public int Agility { get; set; }
        public int Mind { get; set; }
        public int Perception { get; set; }
        public int ChakraPool { get; set; }
        public int ChakraControl { get; set; }

        public CoreAttributes() { }

        public CoreAttributes(int body, int agility, int mind, int perception, int chakraPool, int chakraControl)
        {
            Body = body;
            Agility = agility;
            Mind = mind;
            Perception = perception;
            ChakraPool = chakraPool;
            ChakraControl = chakraControl;
        }

        public int Sum => Body + Agility + Mind + Perception + ChakraPool + ChakraControl;

        public void WriteToHash(DeterministicHasher hasher)
        {
            hasher.Write(Body);
            hasher.Write(Agility);
            hasher.Write(Mind);
            hasher.Write(Perception);
            hasher.Write(ChakraPool);
            hasher.Write(ChakraControl);
        }
    }

    /// <summary>
    /// 角色持久化实体记录（单一事实来源：仅保存归属单向 ID，年龄由 BirthDay 派生）。
    /// </summary>
    public sealed class CharacterRecord
    {
        public EntityId Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public long BirthDay { get; set; }
        public bool IsAlive { get; set; } = true;
        public SimulationTier SimulationTier { get; set; } = SimulationTier.Tier1Full;
        public SocialIdentity SocialRole { get; set; } = SocialIdentity.Ninja;
        public NinjaRank NinjaRank { get; set; } = NinjaRank.Genin;

        public EntityId ClanId { get; set; } = EntityId.None;
        public EntityId VillageId { get; set; } = EntityId.None;
        public EntityId RegionId { get; set; } = EntityId.None;
        public EntityId OrganizationId { get; set; } = EntityId.None;
        public bool IsRogue { get; set; }
        public long Bounty { get; set; }
        public string SummonContractId { get; set; } = string.Empty;

        public EntityId FatherId { get; set; } = EntityId.None;
        public EntityId MotherId { get; set; } = EntityId.None;
        public long DeathDay { get; set; } = -1;
        public string CauseOfDeath { get; set; } = string.Empty;
        public int Generation { get; set; } = 1;
        public CharacterBloodlineState Bloodline { get; set; } = new CharacterBloodlineState();
        public ClanRole ClanRole { get; set; } = ClanRole.Member;
        public ClanFactionType ClanFaction { get; set; } = ClanFactionType.None;
        public int ClanLoyalty { get; set; } = 70;

        public CoreAttributes Attributes { get; set; } = new CoreAttributes();
        public CharacterTalents Talents { get; set; } = new CharacterTalents();
        public ChakraAffinities ChakraAffinities { get; set; } = new ChakraAffinities();
        public List<CharacterSkillState> LearnedSkills { get; set; } = new List<CharacterSkillState>();
        public CharacterCondition Condition { get; set; } = new CharacterCondition();
        public AttributeProgress AttributeProgress { get; set; } = new AttributeProgress();
        public List<TrainingTask> TrainingQueue { get; set; } = new List<TrainingTask>();
        public PersonalityProfile Personality { get; set; } = new PersonalityProfile();
        public List<BiographyEntry> Biography { get; set; } = new List<BiographyEntry>();
        public int CombatExperience { get; set; }
        public long Wealth { get; set; }
        public long TrainingProgress { get; set; }

        public const int MaxBiographyEntries = 60;

        public void AddBiography(long day, string category, string summary, EntityId relatedEntityId = default)
        {
            Biography.Add(new BiographyEntry(day, category, summary, relatedEntityId));
            if (Biography.Count > MaxBiographyEntries)
            {
                Biography.RemoveRange(0, Biography.Count - MaxBiographyEntries);
            }
        }

        public void WriteToHash(DeterministicHasher hasher)
        {
            hasher.Write(Id);
            hasher.Write(Name);
            hasher.Write(BirthDay);
            hasher.Write(IsAlive);
            hasher.Write((int)SimulationTier);
            hasher.Write((int)SocialRole);
            hasher.Write((int)NinjaRank);
            hasher.Write(ClanId);
            hasher.Write(VillageId);
            hasher.Write(RegionId);
            hasher.Write(OrganizationId);
            hasher.Write(IsRogue);
            hasher.Write(Bounty);
            hasher.Write(SummonContractId ?? string.Empty);
            hasher.Write(FatherId);
            hasher.Write(MotherId);
            hasher.Write(DeathDay);
            hasher.Write(CauseOfDeath ?? string.Empty);
            hasher.Write(Generation);
            (Bloodline ?? new CharacterBloodlineState()).WriteToHash(hasher);
            hasher.Write((int)ClanRole);
            hasher.Write((int)ClanFaction);
            hasher.Write(ClanLoyalty);
            Attributes.WriteToHash(hasher);
            Talents.WriteToHash(hasher);
            ChakraAffinities.WriteToHash(hasher);

            List<CharacterSkillState> sortedSkills = new List<CharacterSkillState>(LearnedSkills);
            sortedSkills.Sort((a, b) => string.CompareOrdinal(a.SkillId, b.SkillId));
            hasher.Write(sortedSkills.Count);
            for (int i = 0; i < sortedSkills.Count; i++)
            {
                sortedSkills[i].WriteToHash(hasher);
            }

            Condition.WriteToHash(hasher);
            AttributeProgress.WriteToHash(hasher);
            hasher.Write(TrainingQueue.Count);
            for (int i = 0; i < TrainingQueue.Count; i++)
            {
                TrainingQueue[i].WriteToHash(hasher);
            }

            Personality.WriteToHash(hasher);
            hasher.Write(Biography.Count);
            for (int i = 0; i < Biography.Count; i++)
            {
                Biography[i].WriteToHash(hasher);
            }

            hasher.Write(CombatExperience);
            hasher.Write(Wealth);
            hasher.Write(TrainingProgress);
        }
    }
}
