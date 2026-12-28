using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using Nindoryu.Application.Commands;
using Nindoryu.Application.Coordinators;
using Nindoryu.Core.Common;
using Nindoryu.Core.GameTime;
using Nindoryu.Core.Random;
using Nindoryu.Domain.Characters;
using Nindoryu.Domain.Configs;
using Nindoryu.Domain.NinjaArts;
using Nindoryu.Domain.World;
using Nindoryu.Infrastructure.Config;
using Nindoryu.Infrastructure.Persistence;

namespace Nindoryu.TestSpecs
{
    /// <summary>
    /// M2-01 纯 C# 自动化测试套件：覆盖生命周期倍率、修炼收益递减、导师加成、疲劳伤病、技能熟练度/实战训练与命令权限。
    /// </summary>
    public sealed class M2TrainingLifecycleTests
    {
        private readonly string _configDirectory;

        public M2TrainingLifecycleTests(string configDirectory)
        {
            _configDirectory = configDirectory ?? throw new ArgumentNullException(nameof(configDirectory));
        }

        public IReadOnlyList<TestCaseResult> RunAll()
        {
            List<KeyValuePair<string, Action>> cases = new List<KeyValuePair<string, Action>>
            {
                new KeyValuePair<string, Action>(nameof(LifeStage_MapsAgesAndLearningMultipliers_Accurately), LifeStage_MapsAgesAndLearningMultipliers_Accurately),
                new KeyValuePair<string, Action>(nameof(TrainingSystem_DiminishingReturns_TalentAndMentorBonus_ScaleGrowth), TrainingSystem_DiminishingReturns_TalentAndMentorBonus_ScaleGrowth),
                new KeyValuePair<string, Action>(nameof(TrainingSystem_FatigueAndInjuryRisk_ForcesRecoveryOnSevereInjury), TrainingSystem_FatigueAndInjuryRisk_ForcesRecoveryOnSevereInjury),
                new KeyValuePair<string, Action>(nameof(TrainingSystem_SkillProficiency_And_CombatSparring_AdvanceSkillAndExp), TrainingSystem_SkillProficiency_And_CombatSparring_AdvanceSkillAndExp),
                new KeyValuePair<string, Action>(nameof(TrainingCommands_EnforcePersonalAndClanPermissions_AndRunThroughSession), TrainingCommands_EnforcePersonalAndClanPermissions_AndRunThroughSession),
                new KeyValuePair<string, Action>(nameof(WorldSimulation_TrainingQueue_SaveLoadRoundtrip_ExactDeterminism), WorldSimulation_TrainingQueue_SaveLoadRoundtrip_ExactDeterminism)
            };

            List<TestCaseResult> results = new List<TestCaseResult>(cases.Count);
            for (int i = 0; i < cases.Count; i++)
            {
                Stopwatch sw = Stopwatch.StartNew();
                try
                {
                    cases[i].Value();
                    sw.Stop();
                    results.Add(new TestCaseResult(cases[i].Key, true, sw.ElapsedMilliseconds, string.Empty));
                }
                catch (Exception ex)
                {
                    sw.Stop();
                    results.Add(new TestCaseResult(cases[i].Key, false, sw.ElapsedMilliseconds, ex.ToString()));
                }
            }

            return results;
        }

        public void LifeStage_MapsAgesAndLearningMultipliers_Accurately()
        {
            GlobalBalanceConfig balance = LoadBalance();

            TestAssert.AreEqual(LifeStage.Childhood, LifeStageRules.ResolveStage(4));
            TestAssert.AreEqual(LifeStage.Learning, LifeStageRules.ResolveStage(12));
            TestAssert.AreEqual(LifeStage.Growth, LifeStageRules.ResolveStage(20));
            TestAssert.AreEqual(LifeStage.Prime, LifeStageRules.ResolveStage(30));
            TestAssert.AreEqual(LifeStage.Decline, LifeStageRules.ResolveStage(50));
            TestAssert.AreEqual(LifeStage.Elder, LifeStageRules.ResolveStage(65));

            TestAssert.AreEqual("学习期", LifeStage.Learning.ToDisplayName());
            double learningMult = LifeStageRules.GetLearningMultiplier(LifeStage.Learning, balance);
            double elderMult = LifeStageRules.GetLearningMultiplier(LifeStage.Elder, balance);
            TestAssert.IsTrue(learningMult > elderMult, "Learning stage must absorb faster than Elder stage.");
        }

        public void TrainingSystem_DiminishingReturns_TalentAndMentorBonus_ScaleGrowth()
        {
            GlobalBalanceConfig balance = LoadBalance();
            SkillCatalog skills = LoadSkills();
            WorldState world = new WorldState(123);

            CharacterRecord lowTalent = CreateChar(1, 20, body: 15, talent: 15);
            CharacterRecord highTalent = CreateChar(2, 20, body: 15, talent: 95);
            CharacterRecord highAttr = CreateChar(3, 20, body: 85, talent: 95);
            CharacterRecord mentor = CreateChar(4, 38, body: 60, talent: 70);

            world.Characters[lowTalent.Id] = lowTalent;
            world.Characters[highTalent.Id] = highTalent;
            world.Characters[highAttr.Id] = highAttr;
            world.Characters[mentor.Id] = mentor;

            GameDate date = GameDate.FromYmd(1, 1, 1);

            lowTalent.TrainingQueue.Add(new TrainingTask(TrainingType.BodyConditioning, 10));
            highTalent.TrainingQueue.Add(new TrainingTask(TrainingType.BodyConditioning, 10));
            highAttr.TrainingQueue.Add(new TrainingTask(TrainingType.BodyConditioning, 10));

            DailyTrainingReport rLow = TrainingSystem.ProcessDailyTraining(lowTalent, world, date, balance, skills, new DeterministicRng(100));
            DailyTrainingReport rHigh = TrainingSystem.ProcessDailyTraining(highTalent, world, date, balance, skills, new DeterministicRng(100));
            DailyTrainingReport rHighAttr = TrainingSystem.ProcessDailyTraining(highAttr, world, date, balance, skills, new DeterministicRng(100));

            TestAssert.IsTrue(rHigh.ProgressGained > rLow.ProgressGained, "Higher talent must gain more progress.");
            TestAssert.IsTrue(rHigh.ProgressGained > rHighAttr.ProgressGained, "Diminishing returns must reduce gain at higher attribute.");

            // 导师加成测试
            CharacterRecord mentored = CreateChar(5, 20, body: 15, talent: 95);
            world.Characters[mentored.Id] = mentored;
            mentored.TrainingQueue.Add(new TrainingTask(TrainingType.BodyConditioning, 10, TrainingIntensity.Normal, mentor.Id));
            DailyTrainingReport rMentored = TrainingSystem.ProcessDailyTraining(mentored, world, date, balance, skills, new DeterministicRng(100));
            TestAssert.IsTrue(rMentored.ProgressGained > rHigh.ProgressGained, "Mentor must boost training progress.");
        }

        public void TrainingSystem_FatigueAndInjuryRisk_ForcesRecoveryOnSevereInjury()
        {
            GlobalBalanceConfig balance = LoadBalance();
            SkillCatalog skills = LoadSkills();
            WorldState world = new WorldState(456);

            CharacterRecord student = CreateChar(1, 18, body: 25, talent: 60);
            student.Condition.Fatigue = balance.FatigueMax - 5;
            world.Characters[student.Id] = student;

            GameDate date = GameDate.FromYmd(1, 1, 1);

            // 高疲劳 + Intense 连续训练应触发伤病
            bool injuredAtLeastOnce = false;
            for (int day = 0; day < 40; day++)
            {
                student.Condition.Fatigue = balance.FatigueMax;
                student.TrainingQueue.Clear();
                student.TrainingQueue.Add(new TrainingTask(TrainingType.BodyConditioning, 5, TrainingIntensity.Intense));
                DailyTrainingReport rep = TrainingSystem.ProcessDailyTraining(student, world, date.AddDays(day), balance, skills, new DeterministicRng(8000 + day));
                if (rep.SufferedNewInjury)
                {
                    injuredAtLeastOnce = true;
                    break;
                }
            }
            TestAssert.IsTrue(injuredAtLeastOnce, "Repeated intense training at max fatigue must trigger injury risk.");

            // 重伤强制休养，不得继续执行非 Rest 训练并自然恢复伤势与疲劳
            student.Condition.InjurySeverity = balance.InjuryDisableThreshold + 15;
            student.Condition.Fatigue = 80;
            student.TrainingQueue.Clear();
            student.TrainingQueue.Add(new TrainingTask(TrainingType.BodyConditioning, 10, TrainingIntensity.Intense));

            int oldInjury = student.Condition.InjurySeverity;
            int oldFatigue = student.Condition.Fatigue;
            DailyTrainingReport forced = TrainingSystem.ProcessDailyTraining(student, world, date, balance, skills, new DeterministicRng(9001));

            TestAssert.IsTrue(forced.ForcedRestDueToInjury);
            TestAssert.AreEqual(TrainingType.Rest, forced.ExecutedType);
            TestAssert.IsTrue(student.Condition.InjurySeverity < oldInjury);
            TestAssert.IsTrue(student.Condition.Fatigue < oldFatigue);
        }

        public void TrainingSystem_SkillProficiency_And_CombatSparring_AdvanceSkillAndExp()
        {
            GlobalBalanceConfig balance = LoadBalance();
            SkillCatalog skills = LoadSkills();
            WorldState world = new WorldState(789);
            GameDate date = GameDate.FromYmd(1, 1, 1);

            CharacterRecord ninja = CreateChar(1, 18, body: 25, talent: 85);
            SkillConfig fireball = skills.GetRequired("sk_flame_fireball");
            SkillLearningService.LearnSkill(ninja, fireball, ignorePrerequisites: true);
            world.Characters[ninja.Id] = ninja;

            // 1) 技能熟练度修炼
            ninja.TrainingQueue.Add(new TrainingTask(TrainingType.SkillProficiency, 20, TrainingIntensity.Normal, EntityId.None, fireball.SkillId));
            int skillLevelsGained = 0;
            for (int d = 0; d < 20; d++)
            {
                ninja.Condition.Fatigue = 0;
                DailyTrainingReport rep = TrainingSystem.ProcessDailyTraining(ninja, world, date.AddDays(d), balance, skills, new DeterministicRng(300 + d));
                skillLevelsGained += rep.SkillLevelsGained;
            }
            CharacterSkillState skState = SkillLearningService.FindSkillState(ninja, fireball.SkillId);
            TestAssert.IsTrue(skillLevelsGained >= 1 || skState.Proficiency > 0, "Skill proficiency training must advance proficiency or level.");

            // 2) 实战对练增加 CombatExperience 与体魄/敏捷进度
            int expBefore = ninja.CombatExperience;
            ninja.TrainingQueue.Clear();
            ninja.TrainingQueue.Add(new TrainingTask(TrainingType.CombatSparring, 5));
            for (int d = 0; d < 5; d++)
            {
                ninja.Condition.Fatigue = 0;
                TrainingSystem.ProcessDailyTraining(ninja, world, date.AddDays(30 + d), balance, skills, new DeterministicRng(600 + d));
            }
            TestAssert.IsTrue(ninja.CombatExperience > expBefore);
            TestAssert.IsTrue(ninja.AttributeProgress.Body > 0 && ninja.AttributeProgress.Agility > 0);
        }

        public void TrainingCommands_EnforcePersonalAndClanPermissions_AndRunThroughSession()
        {
            string tempSaves = CreateTempDir("m2_cmd");
            try
            {
                GameSession session = CreateSession(tempSaves);
                WorldState world = session.StartNewWorld(202605);

                List<EntityId> clanIds = WorldState.SortedKeys(world.Clans);
                EntityId ownClanId = clanIds[0];
                EntityId otherClanId = clanIds[1];
                EntityId heroId = world.PlayerProfile.ControlledCharacterId;
                EntityId ownMemberId = world.Index.GetClanMembers(ownClanId)[1];
                EntityId otherMemberId = world.Index.GetClanMembers(otherClanId)[0];

                // 个人自控命令成功
                CommandResult selfOk = session.ExecuteCommand(
                    new EnqueueTrainingCommand(heroId, new TrainingTask(TrainingType.ChakraRefining, 5)));
                TestAssert.IsTrue(selfOk.Success, selfOk.Message);
                TestAssert.AreEqual(1, world.Characters[heroId].TrainingQueue.Count);

                // 族长管理本族成员成功（带自己作为导师）
                CommandResult clanOk = session.ExecuteCommand(
                    new EnqueueTrainingCommand(ownMemberId, new TrainingTask(TrainingType.BodyConditioning, 5, TrainingIntensity.Normal, heroId), ownClanId));
                TestAssert.IsTrue(clanOk.Success, clanOk.Message);

                // 越权管理其他忍族成员被拒
                CommandResult deniedOther = session.ExecuteCommand(
                    new EnqueueTrainingCommand(otherMemberId, new TrainingTask(TrainingType.BodyConditioning, 5), otherClanId));
                TestAssert.IsFalse(deniedOther.Success);
                TestAssert.AreEqual("PERMISSION_DENIED", deniedOther.ErrorCode);

                // 伪造本族授权给外族成员被拒
                CommandResult deniedFakeClan = session.ExecuteCommand(
                    new EnqueueTrainingCommand(otherMemberId, new TrainingTask(TrainingType.BodyConditioning, 5), ownClanId));
                TestAssert.IsFalse(deniedFakeClan.Success);
                TestAssert.AreEqual("NOT_CLAN_MEMBER", deniedFakeClan.ErrorCode);

                // 推进 6 天验证主控角色与族员任务消耗完成
                session.AdvanceDays(6);
                TestAssert.AreEqual(0, world.Characters[heroId].TrainingQueue.Count);
                TestAssert.IsTrue(world.Characters[heroId].TrainingProgress > 0);

                // 清空队列命令校验
                session.ExecuteCommand(new EnqueueTrainingCommand(heroId, new TrainingTask(TrainingType.AgilityDrill, 10)));
                CommandResult clearOk = session.ExecuteCommand(new ClearTrainingQueueCommand(heroId));
                TestAssert.IsTrue(clearOk.Success);
                TestAssert.AreEqual(0, world.Characters[heroId].TrainingQueue.Count);
            }
            finally
            {
                CleanupDir(tempSaves);
            }
        }

        public void WorldSimulation_TrainingQueue_SaveLoadRoundtrip_ExactDeterminism()
        {
            string tempSaves = CreateTempDir("m2_save");
            try
            {
                const int seed = 20260707;
                GameSession sCont = CreateSession(tempSaves);
                WorldState wCont = sCont.StartNewWorld(seed);
                EntityId heroId = wCont.PlayerProfile.ControlledCharacterId;

                sCont.ExecuteCommand(new EnqueueTrainingCommand(heroId, new TrainingTask(TrainingType.BodyConditioning, 20, TrainingIntensity.Intense)));
                sCont.ExecuteCommand(new EnqueueTrainingCommand(heroId, new TrainingTask(TrainingType.Rest, 5)));
                sCont.AdvanceDays(30);
                string contHash = sCont.GetWorldSummary().StateHash;

                // 中途第 10 天存档 -> 新会话读档 -> 再跑 20 天
                GameSession sA = CreateSession(tempSaves);
                WorldState wA = sA.StartNewWorld(seed);
                sA.ExecuteCommand(new EnqueueTrainingCommand(wA.PlayerProfile.ControlledCharacterId, new TrainingTask(TrainingType.BodyConditioning, 20, TrainingIntensity.Intense)));
                sA.ExecuteCommand(new EnqueueTrainingCommand(wA.PlayerProfile.ControlledCharacterId, new TrainingTask(TrainingType.Rest, 5)));
                sA.AdvanceDays(10);
                sA.SaveToSlot("m2_mid_training");

                GameSession sB = CreateSession(tempSaves);
                sB.LoadFromSlot("m2_mid_training");
                sB.AdvanceDays(20);
                string resumedHash = sB.GetWorldSummary().StateHash;

                TestAssert.AreEqual(contHash, resumedHash, "Training queue save/load mid-task must match continuous run 100%.");
            }
            finally
            {
                CleanupDir(tempSaves);
            }
        }

        private static CharacterRecord CreateChar(long seq, int ageYears, int body, int talent)
        {
            return new CharacterRecord
            {
                Id = new EntityId(EntityKind.Character, seq),
                Name = "测试忍" + seq,
                BirthDay = -((long)ageYears * GameDate.DaysPerYear),
                IsAlive = true,
                Attributes = new CoreAttributes(body, 20, 20, 20, 20, 20),
                Talents = new CharacterTalents(talent, talent, talent, talent, talent, talent)
            };
        }

        private GameSession CreateSession(string savesDir)
        {
            return new GameSession(new JsonConfigProvider(_configDirectory), new FileSaveStorage(savesDir));
        }

        private GlobalBalanceConfig LoadBalance() => new JsonConfigProvider(_configDirectory).LoadGlobalBalanceConfig();
        private SkillCatalog LoadSkills() => new JsonConfigProvider(_configDirectory).LoadSkillCatalog();

        private static string CreateTempDir(string prefix)
        {
            string path = Path.Combine(Path.GetTempPath(), "nindoryu_" + prefix + "_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(path);
            return path;
        }

        private static void CleanupDir(string path)
        {
            if (Directory.Exists(path))
            {
                try { Directory.Delete(path, true); } catch { }
            }
        }
    }
}
