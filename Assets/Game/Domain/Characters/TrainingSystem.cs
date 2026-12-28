using System;
using Nindoryu.Core.GameTime;
using Nindoryu.Core.Random;
using Nindoryu.Domain.Configs;
using Nindoryu.Domain.NinjaArts;
using Nindoryu.Domain.World;

namespace Nindoryu.Domain.Characters
{
    /// <summary>
    /// 角色修炼队列与收益结算系统：整合天赋、导师加成、人生阶段、边际递减、疲劳衰减与伤病风险。
    /// </summary>
    public static class TrainingSystem
    {
        public static bool EnqueueTask(
            CharacterRecord character,
            TrainingTask task,
            WorldState world,
            GlobalBalanceConfig balance,
            SkillCatalog skills,
            out string error)
        {
            error = string.Empty;
            if (character == null || task == null || world == null || balance == null)
            {
                error = "Invalid arguments.";
                return false;
            }

            if (!character.IsAlive)
            {
                error = "Character is not alive.";
                return false;
            }

            if (character.TrainingQueue.Count >= balance.MaxTrainingQueueLength)
            {
                error = "Training queue is full (max " + balance.MaxTrainingQueueLength + ").";
                return false;
            }

            if (task.RemainingDays < 1)
            {
                error = "RemainingDays must be >= 1.";
                return false;
            }

            if (task.MentorId.IsValid)
            {
                if (task.MentorId == character.Id)
                {
                    error = "Character cannot mentor themselves.";
                    return false;
                }

                if (!world.Characters.TryGetValue(task.MentorId, out CharacterRecord mentor) || !mentor.IsAlive)
                {
                    error = "Mentor does not exist or is not alive.";
                    return false;
                }
            }

            if (task.Type == TrainingType.SkillProficiency)
            {
                if (string.IsNullOrEmpty(task.TargetSkillId) || !SkillLearningService.HasSkill(character, task.TargetSkillId))
                {
                    error = "Character has not learned target skill: " + task.TargetSkillId;
                    return false;
                }
                if (skills != null && !skills.TryGet(task.TargetSkillId, out _))
                {
                    error = "Unknown skill ID: " + task.TargetSkillId;
                    return false;
                }
            }

            character.TrainingQueue.Add(new TrainingTask(
                task.Type,
                task.RemainingDays,
                task.Intensity,
                task.MentorId,
                task.TargetSkillId));
            return true;
        }

        public static double ComputeMentorBonus(
            CharacterRecord student,
            CharacterRecord mentor,
            TrainingType type,
            GlobalBalanceConfig balance)
        {
            if (student == null || mentor == null || balance == null || !mentor.IsAlive || student.Id == mentor.Id)
            {
                return 0.0;
            }

            int studentStat = GetRelevantAttribute(student, type);
            int mentorStat = GetRelevantAttribute(mentor, type);
            if (mentorStat <= studentStat)
            {
                return 0.0;
            }

            double bonus = 0.05 + ((mentorStat - studentStat) * 0.015);
            return Math.Min(balance.MentorMaxBonus, bonus);
        }

        public static DailyTrainingReport ProcessDailyTraining(
            CharacterRecord character,
            WorldState world,
            GameDate date,
            GlobalBalanceConfig balance,
            SkillCatalog skills,
            DeterministicRng subRng,
            double facilityBonus = 0.0,
            BloodlineCatalog bloodlineCatalog = null)
        {
            if (character == null) throw new ArgumentNullException(nameof(character));
            if (world == null) throw new ArgumentNullException(nameof(world));
            if (balance == null) throw new ArgumentNullException(nameof(balance));
            if (subRng == null) throw new ArgumentNullException(nameof(subRng));

            DailyTrainingReport report = new DailyTrainingReport();
            if (!character.IsAlive) return report;

            bool hasTask = character.TrainingQueue.Count > 0;
            TrainingTask topTask = hasTask ? character.TrainingQueue[0] : null;
            bool injuredCannotTrain = !character.Condition.CanTrain(balance);

            if (injuredCannotTrain || !hasTask || topTask.Type == TrainingType.Rest)
            {
                int oldFat = character.Condition.Fatigue;
                int oldInj = character.Condition.InjurySeverity;

                character.Condition.Fatigue = Math.Max(0, oldFat - balance.FatigueDailyRestRecovery);
                character.Condition.InjurySeverity = Math.Max(0, oldInj - balance.InjuryDailyHealRate);
                character.Condition.Morale = Math.Min(100, character.Condition.Morale + 2);

                report.ExecutedType = TrainingType.Rest;
                report.ForcedRestDueToInjury = injuredCannotTrain && hasTask && topTask.Type != TrainingType.Rest;
                report.FatigueDelta = character.Condition.Fatigue - oldFat;
                report.InjuryDelta = character.Condition.InjurySeverity - oldInj;

                if (hasTask && topTask.Type == TrainingType.Rest)
                {
                    topTask.RemainingDays--;
                    if (topTask.RemainingDays <= 0)
                    {
                        character.TrainingQueue.RemoveAt(0);
                        report.TaskCompleted = true;
                    }
                }

                return report;
            }

            // 执行实际修炼任务
            report.ExecutedType = topTask.Type;

            int ageYears = date.CalculateAgeYears(character.BirthDay);
            LifeStage stage = LifeStageRules.ResolveStage(ageYears);
            double stageMult = LifeStageRules.GetLearningMultiplier(stage, balance);

            double intensityGainMult = topTask.Intensity == TrainingIntensity.Light ? 0.75
                : (topTask.Intensity == TrainingIntensity.Intense ? 1.35 : 1.0);
            double intensityFatigueMult = topTask.Intensity == TrainingIntensity.Light ? 0.50
                : (topTask.Intensity == TrainingIntensity.Intense ? 1.60 : 1.0);

            int talentScore = GetRelevantTalentScore(character, topTask.Type);
            double talentMult = 0.5 + (talentScore / 100.0);

            int currentAttr = GetRelevantAttribute(character, topTask.Type);
            double diminishing = 1.0 / (1.0 + (balance.TrainingDiminishingLambda * currentAttr));

            double mentorBonus = 0.0;
            if (topTask.MentorId.IsValid && world.Characters.TryGetValue(topTask.MentorId, out CharacterRecord mentor))
            {
                mentorBonus = ComputeMentorBonus(character, mentor, topTask.Type, balance);
            }

            double fatiguePenalty = 0.0;
            if (character.Condition.Fatigue > balance.FatigueWarningThreshold)
            {
                double excess = (double)(character.Condition.Fatigue - balance.FatigueWarningThreshold) /
                                Math.Max(1, balance.FatigueMax - balance.FatigueWarningThreshold);
                fatiguePenalty = Math.Min(balance.MaxFatigueTrainingPenalty, excess * balance.MaxFatigueTrainingPenalty);
            }

            double injuryPenalty = (character.Condition.InjurySeverity / 100.0) * 0.5;
            double variance = subRng.NextRange(0.92, 1.08);

            double bloodlineBonus = BloodlineSystem.GetActiveTrainingBonus(character, bloodlineCatalog);
            double rawGain =
                balance.BaseDailyTrainingGain *
                intensityGainMult *
                talentMult *
                (1.0 + mentorBonus + Math.Max(0.0, facilityBonus) + bloodlineBonus) *
                stageMult *
                diminishing *
                (1.0 - fatiguePenalty) *
                (1.0 - injuryPenalty) *
                variance;

            int gain = Math.Max(1, RoundInt(rawGain));
            report.ProgressGained = gain;
            character.TrainingProgress += gain;

            ApplyTrainingGain(character, topTask, gain, balance, report);

            // 更新疲劳度
            int oldFatigue = character.Condition.Fatigue;
            int fatigueCost = RoundInt(balance.TrainingBaseFatigueCost * intensityFatigueMult * (topTask.Type == TrainingType.CombatSparring ? 1.2 : 1.0));
            character.Condition.Fatigue = Math.Min(balance.FatigueMax, oldFatigue + fatigueCost);
            report.FatigueDelta = character.Condition.Fatigue - oldFatigue;

            // 高疲劳下判定训练伤病风险
            if (character.Condition.Fatigue > balance.FatigueWarningThreshold)
            {
                double excessRatio = (double)(character.Condition.Fatigue - balance.FatigueWarningThreshold) /
                                     Math.Max(1, balance.FatigueMax - balance.FatigueWarningThreshold);
                double injuryRisk = excessRatio * balance.InjuryBaseRiskAtMaxFatigue *
                                    (topTask.Intensity == TrainingIntensity.Intense ? 1.5 : 1.0);
                if (injuryRisk > 1.0) injuryRisk = 1.0;

                if (subRng.Chance(injuryRisk))
                {
                    int oldInjury = character.Condition.InjurySeverity;
                    int severityAdd = subRng.NextInt(12, 28);
                    character.Condition.InjurySeverity = Math.Min(100, oldInjury + severityAdd);
                    report.InjuryDelta = character.Condition.InjurySeverity - oldInjury;
                    report.SufferedNewInjury = true;
                }
            }

            topTask.RemainingDays--;
            if (topTask.RemainingDays <= 0)
            {
                character.TrainingQueue.RemoveAt(0);
                report.TaskCompleted = true;
            }

            return report;
        }

        private static void ApplyTrainingGain(
            CharacterRecord character,
            TrainingTask task,
            int gain,
            GlobalBalanceConfig balance,
            DailyTrainingReport report)
        {
            switch (task.Type)
            {
                case TrainingType.BodyConditioning:
                    report.AttributePointsGained += AddProgressToAttr(
                        character.AttributeProgress.Body + gain,
                        v => character.AttributeProgress.Body = v,
                        () => character.Attributes.Body,
                        v => character.Attributes.Body = v,
                        balance);
                    break;
                case TrainingType.AgilityDrill:
                    report.AttributePointsGained += AddProgressToAttr(
                        character.AttributeProgress.Agility + gain,
                        v => character.AttributeProgress.Agility = v,
                        () => character.Attributes.Agility,
                        v => character.Attributes.Agility = v,
                        balance);
                    break;
                case TrainingType.MentalFocus:
                    report.AttributePointsGained += AddProgressToAttr(
                        character.AttributeProgress.Mind + gain,
                        v => character.AttributeProgress.Mind = v,
                        () => character.Attributes.Mind,
                        v => character.Attributes.Mind = v,
                        balance);
                    break;
                case TrainingType.SensoryTraining:
                    report.AttributePointsGained += AddProgressToAttr(
                        character.AttributeProgress.Perception + gain,
                        v => character.AttributeProgress.Perception = v,
                        () => character.Attributes.Perception,
                        v => character.Attributes.Perception = v,
                        balance);
                    break;
                case TrainingType.ChakraRefining:
                    report.AttributePointsGained += AddProgressToAttr(
                        character.AttributeProgress.ChakraPool + gain,
                        v => character.AttributeProgress.ChakraPool = v,
                        () => character.Attributes.ChakraPool,
                        v => character.Attributes.ChakraPool = v,
                        balance);
                    break;
                case TrainingType.ChakraControlPractice:
                    report.AttributePointsGained += AddProgressToAttr(
                        character.AttributeProgress.ChakraControl + gain,
                        v => character.AttributeProgress.ChakraControl = v,
                        () => character.Attributes.ChakraControl,
                        v => character.Attributes.ChakraControl = v,
                        balance);
                    break;
                case TrainingType.SkillProficiency:
                    int profGain = Math.Max(1, gain / 4);
                    report.SkillLevelsGained += SkillLearningService.AddProficiency(character, task.TargetSkillId, profGain, balance);
                    break;
                case TrainingType.CombatSparring:
                    character.CombatExperience += Math.Max(1, gain / 5);
                    int split = Math.Max(1, gain / 2);
                    report.AttributePointsGained += AddProgressToAttr(
                        character.AttributeProgress.Body + split,
                        v => character.AttributeProgress.Body = v,
                        () => character.Attributes.Body,
                        v => character.Attributes.Body = v,
                        balance);
                    report.AttributePointsGained += AddProgressToAttr(
                        character.AttributeProgress.Agility + split,
                        v => character.AttributeProgress.Agility = v,
                        () => character.Attributes.Agility,
                        v => character.Attributes.Agility = v,
                        balance);
                    break;
            }
        }

        private static int AddProgressToAttr(
            int newProgress,
            Action<int> setProgress,
            Func<int> getAttr,
            Action<int> setAttr,
            GlobalBalanceConfig balance)
        {
            int gained = 0;
            int threshold = balance.TrainingPointsPerAttribute;
            while (newProgress >= threshold)
            {
                newProgress -= threshold;
                int current = getAttr();
                if (current < balance.BaseAttributeSoftCap)
                {
                    setAttr(current + 1);
                    gained++;
                }
            }

            setProgress(newProgress);
            return gained;
        }

        private static int GetRelevantAttribute(CharacterRecord c, TrainingType type)
        {
            switch (type)
            {
                case TrainingType.BodyConditioning: return c.Attributes.Body;
                case TrainingType.AgilityDrill: return c.Attributes.Agility;
                case TrainingType.MentalFocus: return c.Attributes.Mind;
                case TrainingType.SensoryTraining: return c.Attributes.Perception;
                case TrainingType.ChakraRefining: return c.Attributes.ChakraPool;
                case TrainingType.ChakraControlPractice: return c.Attributes.ChakraControl;
                case TrainingType.SkillProficiency: return (c.Attributes.Mind + c.Attributes.ChakraControl) / 2;
                case TrainingType.CombatSparring: return (c.Attributes.Body + c.Attributes.Agility) / 2;
                default: return 0;
            }
        }

        private static int GetRelevantTalentScore(CharacterRecord c, TrainingType type)
        {
            CharacterTalents t = c.Talents ?? new CharacterTalents();
            switch (type)
            {
                case TrainingType.BodyConditioning: return t.BodyPotential;
                case TrainingType.AgilityDrill: return t.TaijutsuPotential;
                case TrainingType.MentalFocus: return t.GenjutsuPotential;
                case TrainingType.SensoryTraining: return t.CombatPotential;
                case TrainingType.ChakraRefining: return t.ChakraPotential;
                case TrainingType.ChakraControlPractice: return t.ChakraPotential;
                case TrainingType.SkillProficiency: return t.NinjutsuPotential;
                case TrainingType.CombatSparring: return t.CombatPotential;
                default: return 30;
            }
        }

        private static int RoundInt(double value)
        {
            return (int)Math.Round(value, MidpointRounding.AwayFromZero);
        }
    }
}
