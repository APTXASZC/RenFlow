using System;
using System.Collections.Generic;
using Nindoryu.Core.Common;
using Nindoryu.Domain.Characters;
using Nindoryu.Domain.NinjaArts;

namespace Nindoryu.Domain.Battle
{
    public enum BattleTeam
    {
        Player = 0,
        Enemy = 1
    }

    public enum BattleOutcome
    {
        InProgress = 0,
        PlayerVictory = 1,
        EnemyVictory = 2,
        DrawTimeout = 3
    }

    public sealed class BattleUnitPlacement
    {
        public CharacterRecord Character { get; }
        public BattleTeam Team { get; }
        public GridCoord StartPosition { get; }

        public BattleUnitPlacement(CharacterRecord character, BattleTeam team, GridCoord startPosition)
        {
            Character = character ?? throw new ArgumentNullException(nameof(character));
            Team = team;
            StartPosition = startPosition;
        }
    }

    /// <summary>
    /// 战棋战场上的参战单位运行时状态，封装坐标、阵营、CT 行动条与本回合行动标记。
    /// </summary>
    public sealed class BattleUnit
    {
        public EntityId UnitId { get; }
        public BattleTeam Team { get; }
        public GridCoord Position { get; set; }
        public CombatActorState Actor { get; }
        public IReadOnlyList<CharacterSkillState> Skills { get; }
        public string SummonContractId { get; }
        public bool IsSummon { get; }
        public EntityId OwnerUnitId { get; }
        public int RemainingSummonTurns { get; set; }

        public int ChargeTime { get; set; }
        public bool HasMovedThisTurn { get; set; }
        public bool HasActedThisTurn { get; set; }
        public bool HasUsedFreeActionThisTurn { get; set; }

        public bool IsAlive => Actor.IsAlive;

        public BattleUnit(
            EntityId unitId,
            BattleTeam team,
            GridCoord startPosition,
            CombatActorState actor,
            IEnumerable<CharacterSkillState> skills,
            string summonContractId = null,
            bool isSummon = false,
            EntityId ownerUnitId = default,
            int remainingSummonTurns = 0)
        {
            UnitId = unitId;
            Team = team;
            Position = startPosition;
            Actor = actor ?? throw new ArgumentNullException(nameof(actor));
            SummonContractId = summonContractId ?? string.Empty;
            IsSummon = isSummon;
            OwnerUnitId = ownerUnitId;
            RemainingSummonTurns = remainingSummonTurns;

            List<CharacterSkillState> copy = new List<CharacterSkillState>();
            if (skills != null)
            {
                foreach (CharacterSkillState sk in skills)
                {
                    if (sk != null && !string.IsNullOrEmpty(sk.SkillId))
                    {
                        copy.Add(new CharacterSkillState(sk.SkillId, sk.Level, sk.Proficiency));
                    }
                }
            }
            copy.Sort((a, b) => string.CompareOrdinal(a.SkillId, b.SkillId));
            Skills = copy;
        }

        public bool HasSkill(string skillId)
        {
            return FindSkill(skillId) != null;
        }

        public int GetSkillLevel(string skillId)
        {
            CharacterSkillState state = FindSkill(skillId);
            return state != null ? state.Level : 1;
        }

        private CharacterSkillState FindSkill(string skillId)
        {
            if (string.IsNullOrEmpty(skillId)) return null;
            for (int i = 0; i < Skills.Count; i++)
            {
                if (string.Equals(Skills[i].SkillId, skillId, StringComparison.Ordinal))
                {
                    return Skills[i];
                }
            }
            return null;
        }

        public void WriteToHash(DeterministicHasher hasher)
        {
            hasher.Write(UnitId);
            hasher.Write((int)Team);
            hasher.Write(Position.X);
            hasher.Write(Position.Y);
            hasher.Write(Actor.CurrentHp);
            hasher.Write(Actor.CurrentChakra);
            hasher.Write(Actor.CurrentShield);
            hasher.Write(ChargeTime);
            hasher.Write(HasMovedThisTurn);
            hasher.Write(HasActedThisTurn);
            hasher.Write(HasUsedFreeActionThisTurn);
            hasher.Write(IsSummon);
            hasher.Write(OwnerUnitId);
            hasher.Write(RemainingSummonTurns);
            hasher.Write(SummonContractId ?? string.Empty);

            hasher.Write(Actor.ActiveStatuses.Count);
            for (int i = 0; i < Actor.ActiveStatuses.Count; i++)
            {
                ActiveStatusEffect s = Actor.ActiveStatuses[i];
                hasher.Write((int)s.Type);
                hasher.Write(s.RemainingTurns);
                hasher.Write(s.Magnitude);
            }
        }
    }
}
