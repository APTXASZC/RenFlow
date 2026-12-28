using System;
using System.Collections.Generic;
using Nindoryu.Core.Common;
using Nindoryu.Core.Random;
using Nindoryu.Domain.Characters;
using Nindoryu.Domain.Configs;

namespace Nindoryu.Domain.NinjaArts
{
    /// <summary>
    /// 战斗单位身上的活跃状态效果实例。
    /// </summary>
    public sealed class ActiveStatusEffect
    {
        public StatusEffectType Type { get; }
        public int RemainingTurns { get; set; }
        public int Magnitude { get; set; }
        public EntityId SourceActorId { get; set; }
        public bool IsDebuff => StatusEffectRules.IsDebuff(Type);

        public ActiveStatusEffect(StatusEffectType type, int remainingTurns, int magnitude, EntityId sourceActorId)
        {
            Type = type;
            RemainingTurns = remainingTurns;
            Magnitude = magnitude;
            SourceActorId = sourceActorId;
        }
    }

    /// <summary>
    /// 战斗运行时单位状态（从 CharacterRecord 初始化，可独立用于单挑管道测试与后续 SRPG 战棋）。
    /// </summary>
    public sealed class CombatActorState
    {
        private readonly List<ActiveStatusEffect> _statuses = new List<ActiveStatusEffect>();
        private readonly Dictionary<string, int> _cooldowns = new Dictionary<string, int>(StringComparer.Ordinal);

        public EntityId ActorId { get; }
        public string Name { get; }
        public ChakraElement PrimaryElement { get; }
        public DerivedCombatStats BaseStats { get; }

        public int CurrentHp { get; set; }
        public int CurrentChakra { get; set; }
        public int CurrentShield { get; set; }
        public bool IsAlive => CurrentHp > 0;

        public IReadOnlyList<ActiveStatusEffect> ActiveStatuses => _statuses;

        public CombatActorState(
            EntityId actorId,
            string name,
            ChakraElement primaryElement,
            DerivedCombatStats baseStats)
        {
            ActorId = actorId;
            Name = name ?? string.Empty;
            PrimaryElement = primaryElement;
            BaseStats = baseStats ?? throw new ArgumentNullException(nameof(baseStats));
            CurrentHp = baseStats.MaxHp;
            CurrentChakra = baseStats.MaxChakra;
            CurrentShield = 0;
        }

        public static CombatActorState FromCharacter(CharacterRecord character, GlobalBalanceConfig balance, StatBonus bonus = default)
        {
            if (character == null) throw new ArgumentNullException(nameof(character));
            if (balance == null) throw new ArgumentNullException(nameof(balance));

            DerivedCombatStats stats = CharacterStatCalculator.Calculate(character.Attributes, balance, bonus);
            ChakraElement primary = character.ChakraAffinities != null ? character.ChakraAffinities.PrimaryElement : ChakraElement.None;
            return new CombatActorState(character.Id, character.Name, primary, stats);
        }

        public bool HasStatus(StatusEffectType type)
        {
            return TryGetStatus(type, out _);
        }

        public bool TryGetStatus(StatusEffectType type, out ActiveStatusEffect effect)
        {
            for (int i = 0; i < _statuses.Count; i++)
            {
                if (_statuses[i].Type == type)
                {
                    effect = _statuses[i];
                    return true;
                }
            }

            effect = null;
            return false;
        }

        public void ApplyOrRefreshStatus(StatusEffectType type, int durationTurns, int magnitude, EntityId sourceActorId)
        {
            if (type == StatusEffectType.None || durationTurns <= 0)
            {
                return;
            }

            if (TryGetStatus(type, out ActiveStatusEffect existing))
            {
                if (durationTurns > existing.RemainingTurns) existing.RemainingTurns = durationTurns;
                if (magnitude > existing.Magnitude) existing.Magnitude = magnitude;
                existing.SourceActorId = sourceActorId;
                return;
            }

            _statuses.Add(new ActiveStatusEffect(type, durationTurns, magnitude, sourceActorId));
            _statuses.Sort((a, b) => ((int)a.Type).CompareTo((int)b.Type));
        }

        public bool ConsumeStatus(StatusEffectType type)
        {
            for (int i = _statuses.Count - 1; i >= 0; i--)
            {
                if (_statuses[i].Type == type)
                {
                    _statuses.RemoveAt(i);
                    return true;
                }
            }

            return false;
        }

        public int RemoveDebuffs()
        {
            int removed = 0;
            for (int i = _statuses.Count - 1; i >= 0; i--)
            {
                if (_statuses[i].IsDebuff)
                {
                    _statuses.RemoveAt(i);
                    removed++;
                }
            }

            return removed;
        }

        /// <summary>
        /// 结合当前增益/减益状态计算生效战斗属性。
        /// </summary>
        public DerivedCombatStats GetEffectiveStats(GlobalBalanceConfig balance)
        {
            if (balance == null) throw new ArgumentNullException(nameof(balance));

            double atkMult = HasStatus(StatusEffectType.AttackUp) ? (1.0 + balance.AttackUpPercent) : 1.0;
            double defMult = HasStatus(StatusEffectType.DefenseUp) ? (1.0 + balance.DefenseUpPercent) : 1.0;
            double speedMult = HasStatus(StatusEffectType.SpeedDown) ? (1.0 - balance.SpeedDownPercent) : 1.0;
            double evasionBonus = HasStatus(StatusEffectType.Stealth) ? balance.StealthEvasionBonus : 0.0;

            return new DerivedCombatStats(
                BaseStats.MaxHp,
                BaseStats.MaxChakra,
                BaseStats.ChakraRegenPerTurn,
                Math.Max(1, RoundInt(BaseStats.PhysicalAttack * atkMult)),
                Math.Max(1, RoundInt(BaseStats.NinjutsuAttack * atkMult)),
                Math.Max(0, RoundInt(BaseStats.PhysicalDefense * defMult)),
                Math.Max(0, RoundInt(BaseStats.NinjutsuDefense * defMult)),
                BaseStats.Accuracy,
                BaseStats.Evasion + evasionBonus,
                BaseStats.CritChance,
                Math.Max(1, RoundInt(BaseStats.ActionSpeed * speedMult)),
                BaseStats.MoveRange,
                BaseStats.ChakraCostMultiplier);
        }

        public int GetEffectiveChakraCost(SkillConfig skill, GlobalBalanceConfig balance)
        {
            if (skill == null) throw new ArgumentNullException(nameof(skill));
            if (balance == null) throw new ArgumentNullException(nameof(balance));
            if (skill.ChakraCost <= 0) return 0;

            return Math.Max(0, RoundInt(skill.ChakraCost * BaseStats.ChakraCostMultiplier));
        }

        public int GetCooldown(string skillId)
        {
            if (string.IsNullOrEmpty(skillId)) return 0;
            return _cooldowns.TryGetValue(skillId, out int turns) ? turns : 0;
        }

        public void SetCooldown(string skillId, int turns)
        {
            if (string.IsNullOrEmpty(skillId)) return;
            if (turns <= 0)
            {
                _cooldowns.Remove(skillId);
            }
            else
            {
                _cooldowns[skillId] = turns;
            }
        }

        public void TickCooldowns()
        {
            if (_cooldowns.Count == 0) return;

            List<string> keys = new List<string>(_cooldowns.Keys);
            for (int i = 0; i < keys.Count; i++)
            {
                string key = keys[i];
                int next = _cooldowns[key] - 1;
                if (next <= 0)
                {
                    _cooldowns.Remove(key);
                }
                else
                {
                    _cooldowns[key] = next;
                }
            }
        }

        internal void DecrementStatusDurations(List<StatusEffectType> expired)
        {
            for (int i = _statuses.Count - 1; i >= 0; i--)
            {
                _statuses[i].RemainingTurns--;
                if (_statuses[i].RemainingTurns <= 0)
                {
                    expired.Add(_statuses[i].Type);
                    _statuses.RemoveAt(i);
                }
            }
        }

        internal int ApplyDamageInternal(int damage, out int shieldAbsorbed)
        {
            int dmg = Math.Max(0, damage);
            shieldAbsorbed = Math.Min(Math.Max(0, CurrentShield), dmg);
            CurrentShield -= shieldAbsorbed;
            int hpLoss = dmg - shieldAbsorbed;
            CurrentHp = Math.Max(0, CurrentHp - hpLoss);
            return hpLoss;
        }

        private static int RoundInt(double value)
        {
            return (int)Math.Round(value, MidpointRounding.AwayFromZero);
        }
    }

    public sealed class TurnStartReport
    {
        public int BurnDamageTaken { get; set; }
        public int ChakraRestored { get; set; }
        public bool SkippedTurnDueToParalyze { get; set; }
        public List<StatusEffectType> ExpiredStatuses { get; } = new List<StatusEffectType>();
    }

    /// <summary>
    /// 战斗回合开始时的持续状态结算器（灼烧、查克拉回复、麻痹判定、冷却递减）。
    /// </summary>
    public static class StatusEffectProcessor
    {
        public static TurnStartReport ProcessTurnStart(CombatActorState actor, GlobalBalanceConfig balance, DeterministicRng rng)
        {
            if (actor == null) throw new ArgumentNullException(nameof(actor));
            if (balance == null) throw new ArgumentNullException(nameof(balance));
            if (rng == null) throw new ArgumentNullException(nameof(rng));

            TurnStartReport report = new TurnStartReport();

            if (!actor.IsAlive)
            {
                return report;
            }

            if (actor.TryGetStatus(StatusEffectType.Burn, out ActiveStatusEffect burn) && burn.Magnitude > 0)
            {
                report.BurnDamageTaken = actor.ApplyDamageInternal(burn.Magnitude, out _);
            }

            if (actor.IsAlive)
            {
                int beforeChakra = actor.CurrentChakra;
                actor.CurrentChakra = Math.Min(actor.BaseStats.MaxChakra, actor.CurrentChakra + actor.BaseStats.ChakraRegenPerTurn);
                report.ChakraRestored = actor.CurrentChakra - beforeChakra;

                if (actor.HasStatus(StatusEffectType.Paralyze))
                {
                    report.SkippedTurnDueToParalyze = rng.Chance(balance.ParalyzeSkipTurnChance);
                }
            }

            actor.DecrementStatusDurations(report.ExpiredStatuses);
            actor.TickCooldowns();

            return report;
        }
    }
}
