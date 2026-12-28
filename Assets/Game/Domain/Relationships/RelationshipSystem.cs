using System;
using Nindoryu.Core.Common;
using Nindoryu.Core.EventBus;
using Nindoryu.Domain.Characters;
using Nindoryu.Domain.World;

namespace Nindoryu.Domain.Relationships
{
    /// <summary>
    /// 人物关系维护系统（单一事实来源）：自动规范键序、更新反向索引、触发关系升级并写入传记。
    /// </summary>
    public static class RelationshipSystem
    {
        public static RelationshipRecord GetOrCreate(WorldState world, EntityId a, EntityId b, long currentDay)
        {
            if (world == null) throw new ArgumentNullException(nameof(world));
            string key = RelationshipRecord.BuildPairKey(a, b, out EntityId low, out EntityId high);

            if (world.Relationships.TryGetValue(key, out RelationshipRecord existing))
            {
                return existing;
            }

            RelationshipRecord rec = new RelationshipRecord
            {
                PairKey = key,
                CharacterAId = low,
                CharacterBId = high,
                Kind = RelationshipKind.Acquaintance,
                Affinity = 0,
                MentorId = EntityId.None,
                LastInteractionDay = currentDay
            };

            world.Relationships[key] = rec;
            world.Index.IndexRelationship(rec);
            return rec;
        }

        public static RelationshipRecord ModifyAffinity(
            WorldState world,
            EntityId a,
            EntityId b,
            int delta,
            long currentDay,
            string reason = "",
            IEventBus eventBus = null)
        {
            RelationshipRecord rec = GetOrCreate(world, a, b, currentDay);
            RelationshipKind prevKind = rec.Kind;
            int nextAffinity = rec.Affinity + delta;
            if (nextAffinity > 100) nextAffinity = 100;
            if (nextAffinity < -100) nextAffinity = -100;
            rec.Affinity = nextAffinity;
            rec.LastInteractionDay = currentDay;

            if (rec.Kind == RelationshipKind.Acquaintance)
            {
                if (rec.Affinity >= 40)
                {
                    rec.Kind = RelationshipKind.Friend;
                }
                else if (rec.Affinity <= -40)
                {
                    rec.Kind = RelationshipKind.Enemy;
                }
            }

            if (rec.Kind != prevKind)
            {
                if (world.Characters.TryGetValue(rec.CharacterAId, out CharacterRecord chA) &&
                    world.Characters.TryGetValue(rec.CharacterBId, out CharacterRecord chB))
                {
                    string label = rec.Kind == RelationshipKind.Friend ? "挚友" : "仇敌";
                    string suffix = string.IsNullOrEmpty(reason) ? "" : "（" + reason + "）";
                    chA.AddBiography(currentDay, "Relationship", "与 " + chB.Name + " 成为" + label + suffix, chB.Id);
                    chB.AddBiography(currentDay, "Relationship", "与 " + chA.Name + " 成为" + label + suffix, chA.Id);
                }
            }

            eventBus?.Publish(new RelationshipChangedEvent(currentDay, rec.CharacterAId, rec.CharacterBId, rec.Kind, rec.Affinity));
            return rec;
        }

        public static RelationshipRecord EstablishMentorBond(WorldState world, EntityId mentorId, EntityId studentId, long currentDay)
        {
            RelationshipRecord rec = GetOrCreate(world, mentorId, studentId, currentDay);
            rec.Kind = RelationshipKind.MentorStudent;
            rec.MentorId = mentorId;
            if (rec.Affinity < 25) rec.Affinity = 25;
            rec.LastInteractionDay = currentDay;

            if (world.Characters.TryGetValue(mentorId, out CharacterRecord mentor) &&
                world.Characters.TryGetValue(studentId, out CharacterRecord student))
            {
                mentor.AddBiography(currentDay, "Mentor", "收 " + student.Name + " 为弟子。", studentId);
                student.AddBiography(currentDay, "Mentor", "拜 " + mentor.Name + " 为师。", mentorId);
            }

            return rec;
        }

        public static RelationshipRecord EstablishKinBond(WorldState world, EntityId a, EntityId b, long currentDay, int initialAffinity = 35)
        {
            RelationshipRecord rec = GetOrCreate(world, a, b, currentDay);
            rec.Kind = RelationshipKind.Kin;
            rec.Affinity = Math.Max(-100, Math.Min(100, initialAffinity));
            rec.LastInteractionDay = currentDay;
            world.Index.OnRelationshipChanged(rec);
            return rec;
        }

        public static RelationshipRecord EstablishSpouseBond(
            WorldState world,
            EntityId a,
            EntityId b,
            long currentDay,
            int minAffinity = 50,
            IEventBus eventBus = null)
        {
            RelationshipRecord rec = GetOrCreate(world, a, b, currentDay);
            rec.Kind = RelationshipKind.Spouse;
            if (rec.Affinity < minAffinity) rec.Affinity = minAffinity;
            if (rec.Affinity > 100) rec.Affinity = 100;
            rec.LastInteractionDay = currentDay;
            world.Index.OnRelationshipChanged(rec);
            eventBus?.Publish(new RelationshipChangedEvent(currentDay, rec.CharacterAId, rec.CharacterBId, rec.Kind, rec.Affinity));
            return rec;
        }
    }
}
