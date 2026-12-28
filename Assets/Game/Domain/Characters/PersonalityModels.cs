using System;
using System.Collections.Generic;
using Nindoryu.Core.Common;

namespace Nindoryu.Domain.Characters
{
    public enum PersonalityTrait
    {
        Brave = 0,
        Cautious = 1,
        Ambitious = 2,
        Loyal = 3,
        Selfish = 4,
        Competitive = 5,
        Gentle = 6,
        Vengeful = 7
    }

    /// <summary>
    /// 角色性格档案（离散标签 + 连续倾向轴 0..100），驱动 NPC 效用评分决策。
    /// </summary>
    public sealed class PersonalityProfile
    {
        public List<PersonalityTrait> Traits { get; set; } = new List<PersonalityTrait>();
        public int Bravery { get; set; } = 50;
        public int Ambition { get; set; } = 50;
        public int Loyalty { get; set; } = 50;
        public int Sociability { get; set; } = 50;

        public bool HasTrait(PersonalityTrait trait)
        {
            for (int i = 0; i < Traits.Count; i++)
            {
                if (Traits[i] == trait) return true;
            }
            return false;
        }

        public void AddTrait(PersonalityTrait trait)
        {
            if (HasTrait(trait)) return;
            Traits.Add(trait);
            Traits.Sort();
        }

        public void WriteToHash(DeterministicHasher hasher)
        {
            List<PersonalityTrait> sorted = new List<PersonalityTrait>(Traits);
            sorted.Sort();
            hasher.Write(sorted.Count);
            for (int i = 0; i < sorted.Count; i++)
            {
                hasher.Write((int)sorted[i]);
            }
            hasher.Write(Bravery);
            hasher.Write(Ambition);
            hasher.Write(Loyalty);
            hasher.Write(Sociability);
        }
    }

    /// <summary>
    /// 角色结构化人生传记条目。
    /// </summary>
    public sealed class BiographyEntry
    {
        public long OccurredDay { get; set; }
        public string Category { get; set; } = string.Empty;
        public string Summary { get; set; } = string.Empty;
        public EntityId RelatedEntityId { get; set; } = EntityId.None;

        public BiographyEntry() { }

        public BiographyEntry(long occurredDay, string category, string summary, EntityId relatedEntityId = default)
        {
            OccurredDay = occurredDay;
            Category = category ?? string.Empty;
            Summary = summary ?? string.Empty;
            RelatedEntityId = relatedEntityId;
        }

        public void WriteToHash(DeterministicHasher hasher)
        {
            hasher.Write(OccurredDay);
            hasher.Write(Category ?? string.Empty);
            hasher.Write(Summary ?? string.Empty);
            hasher.Write(RelatedEntityId);
        }
    }
}
