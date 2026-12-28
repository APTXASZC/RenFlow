using Nindoryu.Core.Common;

namespace Nindoryu.Domain.Characters
{
    public enum TrainingType
    {
        Rest = 0,
        BodyConditioning = 1,
        AgilityDrill = 2,
        MentalFocus = 3,
        SensoryTraining = 4,
        ChakraRefining = 5,
        ChakraControlPractice = 6,
        SkillProficiency = 7,
        CombatSparring = 8
    }

    public enum TrainingIntensity
    {
        Light = 0,
        Normal = 1,
        Intense = 2
    }

    /// <summary>
    /// 角色修炼队列中的单个任务项。
    /// </summary>
    public sealed class TrainingTask
    {
        public TrainingType Type { get; set; } = TrainingType.Rest;
        public TrainingIntensity Intensity { get; set; } = TrainingIntensity.Normal;
        public int RemainingDays { get; set; } = 1;
        public EntityId MentorId { get; set; } = EntityId.None;
        public string TargetSkillId { get; set; } = string.Empty;

        public TrainingTask() { }

        public TrainingTask(
            TrainingType type,
            int remainingDays,
            TrainingIntensity intensity = TrainingIntensity.Normal,
            EntityId mentorId = default,
            string targetSkillId = "")
        {
            Type = type;
            RemainingDays = remainingDays;
            Intensity = intensity;
            MentorId = mentorId;
            TargetSkillId = targetSkillId ?? string.Empty;
        }

        public void WriteToHash(DeterministicHasher hasher)
        {
            hasher.Write((int)Type);
            hasher.Write((int)Intensity);
            hasher.Write(RemainingDays);
            hasher.Write(MentorId);
            hasher.Write(TargetSkillId ?? string.Empty);
        }
    }

    public sealed class DailyTrainingReport
    {
        public TrainingType ExecutedType { get; set; }
        public bool ForcedRestDueToInjury { get; set; }
        public int ProgressGained { get; set; }
        public int AttributePointsGained { get; set; }
        public int SkillLevelsGained { get; set; }
        public int FatigueDelta { get; set; }
        public int InjuryDelta { get; set; }
        public bool SufferedNewInjury { get; set; }
        public bool TaskCompleted { get; set; }
    }
}
