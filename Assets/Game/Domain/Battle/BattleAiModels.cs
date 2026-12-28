namespace Nindoryu.Domain.Battle
{
    /// <summary>
    /// 三层战斗 AI 战术层姿态。
    /// </summary>
    public enum TacticalPosture
    {
        Aggressive = 0,
        Balanced = 1,
        Defensive = 2,
        ProtectWounded = 3,
        Retreat = 4
    }

    /// <summary>
    /// 单个单位的完整回合行动决策方案（含自由行动、移动目标、主技能与结后防御技）。
    /// </summary>
    public sealed class BattleAiPlan
    {
        public TacticalPosture Posture { get; set; }
        public GridCoord MoveDestination { get; set; }
        public bool ShouldMove { get; set; }
        public string PreActionFreeSkillId { get; set; }
        public string MainSkillId { get; set; }
        public GridCoord MainTargetCell { get; set; }
        public bool HasMainAction { get; set; }
        public string PostActionFreeSkillId { get; set; }
        public double TotalScore { get; set; }
    }

    /// <summary>
    /// 自动推演整场战斗后的摘要结果（可同时服务自动结算与压测统计）。
    /// </summary>
    public sealed class AutoBattleSummary
    {
        public BattleOutcome Outcome { get; set; }
        public int Rounds { get; set; }
        public int TurnsElapsed { get; set; }
        public int PlayerSurvivors { get; set; }
        public int EnemySurvivors { get; set; }
        public string FinalHash { get; set; } = string.Empty;
    }
}
