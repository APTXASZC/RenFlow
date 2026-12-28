using System;
using System.Collections.Generic;
using Nindoryu.Core.Common;
using Nindoryu.Core.EventBus;
using Nindoryu.Core.GameTime;
using Nindoryu.Core.Random;
using Nindoryu.Domain.Battle;
using Nindoryu.Domain.Characters;
using Nindoryu.Domain.Clans;
using Nindoryu.Domain.Configs;
using Nindoryu.Domain.Events;
using Nindoryu.Domain.Missions;
using Nindoryu.Domain.NinjaArts;

namespace Nindoryu.Domain.World
{
    /// <summary>
    /// 领域层世界模拟引擎：订阅日/月/年 Tick，以确定性顺序推进角色日常、任务结算、随机事件链、月度财政与年度编年史。
    /// </summary>
    public sealed class WorldSimulationEngine
    {
        private const uint DailyTrainingSalt = 0x5452414Eu;
        private const long TrainingProgressThreshold = 1000;

        private readonly WorldState _world;
        private readonly GlobalBalanceConfig _balance;
        private readonly IEventBus _eventBus;
        private readonly SkillCatalog _skillCatalog;
        private readonly TerrainCatalog _terrainCatalog;
        private readonly MissionCatalog _missionCatalog;
        private readonly WorldEventCatalog _eventCatalog;
        private readonly BloodlineCatalog _bloodlineCatalog;
        private readonly WorldGenerationConfig _worldConfig;

        private readonly ITickListener _dailyListener;
        private readonly ITickListener _monthlyListener;
        private readonly ITickListener _yearlyListener;

        public WorldSimulationEngine(
            WorldState world,
            GlobalBalanceConfig balance,
            IEventBus eventBus,
            SkillCatalog skillCatalog = null,
            TerrainCatalog terrainCatalog = null,
            MissionCatalog missionCatalog = null,
            WorldEventCatalog eventCatalog = null,
            BloodlineCatalog bloodlineCatalog = null,
            WorldGenerationConfig worldConfig = null)
        {
            _world = world ?? throw new ArgumentNullException(nameof(world));
            _balance = balance ?? throw new ArgumentNullException(nameof(balance));
            _eventBus = eventBus ?? throw new ArgumentNullException(nameof(eventBus));
            _skillCatalog = skillCatalog;
            _terrainCatalog = terrainCatalog;
            _missionCatalog = missionCatalog;
            _eventCatalog = eventCatalog;
            _bloodlineCatalog = bloodlineCatalog;
            _worldConfig = worldConfig;

            _dailyListener = new DelegateTickListener(100, TickGranularity.Daily, OnDailyTick);
            _monthlyListener = new DelegateTickListener(200, TickGranularity.Monthly, OnMonthlyTick);
            _yearlyListener = new DelegateTickListener(300, TickGranularity.Yearly, OnYearlyTick);
        }

        public void Attach(TickScheduler scheduler)
        {
            if (scheduler == null) throw new ArgumentNullException(nameof(scheduler));
            scheduler.Register(_dailyListener);
            scheduler.Register(_monthlyListener);
            scheduler.Register(_yearlyListener);
        }

        public void Detach(TickScheduler scheduler)
        {
            if (scheduler == null) return;
            scheduler.Unregister(_dailyListener);
            scheduler.Unregister(_monthlyListener);
            scheduler.Unregister(_yearlyListener);
        }

        private void OnDailyTick(GameDate date)
        {
            _world.CurrentDay = date.TotalDays;

            // 记录当日出发/仍在任务中的角色，避免任务结算返回当天又在驻地重复结算修炼/休养
            HashSet<EntityId> busyOnMissionToday = new HashSet<EntityId>();
            IReadOnlyList<EntityId> tier1Ids = _world.Index.GetAliveTier1Characters();
            for (int i = 0; i < tier1Ids.Count; i++)
            {
                if (_world.Index.IsCharacterOnMission(tier1Ids[i]))
                {
                    busyOnMissionToday.Add(tier1Ids[i]);
                }
            }

            if (_eventCatalog != null)
            {
                WorldEventSystem.ProcessDailyScheduledEvents(_world, date, _eventCatalog, _eventBus);
            }

            if (_missionCatalog != null && _skillCatalog != null && _terrainCatalog != null)
            {
                MissionSystem.ProcessDailyMissions(
                    _world, date, _balance, _missionCatalog, _skillCatalog, _terrainCatalog, _eventBus);
            }

            for (int i = 0; i < tier1Ids.Count; i++)
            {
                CharacterRecord character = _world.Characters[tier1Ids[i]];
                if (!character.IsAlive)
                {
                    continue;
                }

                // 执行任务或任务返程当天跳过驻地修炼与休养
                if (busyOnMissionToday.Contains(character.Id) || _world.Index.IsCharacterOnMission(character.Id))
                {
                    continue;
                }

                // 使用实体独立确定性子流推进修炼队列/休养恢复
                DeterministicRng subRng = DeterministicRng.DeriveSubStream(
                    _world.Seed, character.Id, date.TotalDays, DailyTrainingSalt);

                // 非玩家主控角色在空闲时经由性格效用评分 AI 自主决策
                if (character.Id != _world.PlayerProfile.ControlledCharacterId &&
                    character.TrainingQueue.Count == 0)
                {
                    NpcDecisionResult decision = NpcUtilityAi.EvaluateDecision(
                        _world, character, date, _balance, _missionCatalog, subRng);
                    NpcUtilityAi.ExecuteDecision(
                        _world, character, decision, date, _balance, _missionCatalog, subRng, _eventBus);

                    if (decision.Action == NpcActionKind.TakeMission && _world.Index.IsCharacterOnMission(character.Id))
                    {
                        continue;
                    }
                }

                DailyTrainingReport report = TrainingSystem.ProcessDailyTraining(
                    character, _world, date, _balance, _skillCatalog, subRng, bloodlineCatalog: _bloodlineCatalog);

                if (report.AttributePointsGained > 0)
                {
                    _eventBus.Publish(new CharacterAttributeImprovedEvent(
                        date.TotalDays, character.Id, report.ExecutedType, report.AttributePointsGained));
                }

                if (report.SufferedNewInjury)
                {
                    _eventBus.Publish(new CharacterInjuredEvent(
                        date.TotalDays, character.Id, character.Condition.InjurySeverity));
                }
            }

            _eventBus.Publish(new DayAdvancedEvent(date));
        }

        private void OnMonthlyTick(GameDate date)
        {
            // 按确定性顺序结算区域税收与忍村月度薪资
            List<EntityId> regionIds = WorldState.SortedKeys(_world.Regions);
            for (int i = 0; i < regionIds.Count; i++)
            {
                RegionRecord region = _world.Regions[regionIds[i]];
                if (region.OwnerVillageId.IsValid && _world.Villages.TryGetValue(region.OwnerVillageId, out VillageRecord village))
                {
                    long tax = (region.CivilianPopulation / 25) * Math.Max(1, region.Security) / 50;
                    village.Treasury += tax;
                }
            }

            List<EntityId> villageIds = WorldState.SortedKeys(_world.Villages);
            for (int i = 0; i < villageIds.Count; i++)
            {
                VillageRecord village = _world.Villages[villageIds[i]];
                IReadOnlyList<EntityId> residents = _world.Index.GetVillageResidents(village.Id);
                for (int r = 0; r < residents.Count; r++)
                {
                    CharacterRecord resident = _world.Characters[residents[r]];
                    if (!resident.IsAlive || resident.SocialRole != SocialIdentity.Ninja)
                    {
                        continue;
                    }

                    long salary = CalculateMonthlySalary(resident.NinjaRank, _balance.BaseMonthlyNinjaSalary);
                    if (village.Treasury >= salary)
                    {
                        village.Treasury -= salary;
                        resident.Wealth += salary;
                    }
                }
            }

            // Tier 2 轻量活跃角色月度抽象成长
            List<EntityId> allCharIds = WorldState.SortedKeys(_world.Characters);
            for (int i = 0; i < allCharIds.Count; i++)
            {
                CharacterRecord character = _world.Characters[allCharIds[i]];
                if (!character.IsAlive || character.SimulationTier != SimulationTier.Tier2Light)
                {
                    continue;
                }

                character.TrainingProgress += _world.Rng.NextInt(240, 460);
                if (character.TrainingProgress >= TrainingProgressThreshold)
                {
                    character.TrainingProgress -= TrainingProgressThreshold;
                    ApplyAttributePoint(character.Attributes, _world.Rng.NextInt(0, 6), _balance.BaseAttributeSoftCap);
                }
            }

            if (_missionCatalog != null)
            {
                for (int i = 0; i < villageIds.Count; i++)
                {
                    MissionSystem.GenerateVillageMissions(
                        _world, villageIds[i], _balance.MissionBoardTargetPerVillage, _missionCatalog, _world.Rng);
                }
            }

            if (_eventCatalog != null)
            {
                WorldEventSystem.TryTriggerPeriodicEvent(_world, date, _eventCatalog, _world.Rng, _eventBus);
            }

            ClanPoliticsSystem.ProcessMonthlyClanPolitics(_world, date, _balance, _eventBus);

            _eventBus.Publish(new MonthAdvancedEvent(date));
        }

        private void OnYearlyTick(GameDate date)
        {
            List<EntityId> regionIds = WorldState.SortedKeys(_world.Regions);
            for (int i = 0; i < regionIds.Count; i++)
            {
                RegionRecord region = _world.Regions[regionIds[i]];
                int growthPermille = _world.Rng.NextInt(5, 21); // 0.5% ~ 2.0% 年度自然人口增长
                region.CivilianPopulation += (region.CivilianPopulation * growthPermille) / 1000;
            }

            LineageSystem.ProcessYearlyLifecycle(
                _world, date, _balance, _bloodlineCatalog, _skillCatalog, _worldConfig, _eventBus);

            int aliveCount = 0;
            List<EntityId> allCharIds = WorldState.SortedKeys(_world.Characters);
            for (int i = 0; i < allCharIds.Count; i++)
            {
                if (_world.Characters[allCharIds[i]].IsAlive) aliveCount++;
            }

            _world.AddHistory(
                "AnnualChronicle",
                "忍界步入第" + date.Year + "年，在世忍者" + aliveCount + "人。",
                _world.WorldId,
                EntityId.None);

            _eventBus.Publish(new YearAdvancedEvent(date));
        }

        private static long CalculateMonthlySalary(NinjaRank rank, long baseSalary)
        {
            switch (rank)
            {
                case NinjaRank.Genin: return baseSalary;
                case NinjaRank.Chunin: return baseSalary * 2;
                case NinjaRank.SpecialJonin: return baseSalary * 3;
                case NinjaRank.Jonin: return baseSalary * 4;
                case NinjaRank.Kage: return baseSalary * 6;
                default: return 0;
            }
        }

        private static void ApplyAttributePoint(CoreAttributes attrs, int index, int softCap)
        {
            switch (index)
            {
                case 0: if (attrs.Body < softCap) attrs.Body++; break;
                case 1: if (attrs.Agility < softCap) attrs.Agility++; break;
                case 2: if (attrs.Mind < softCap) attrs.Mind++; break;
                case 3: if (attrs.Perception < softCap) attrs.Perception++; break;
                case 4: if (attrs.ChakraPool < softCap) attrs.ChakraPool++; break;
                case 5: if (attrs.ChakraControl < softCap) attrs.ChakraControl++; break;
            }
        }

        private sealed class DelegateTickListener : ITickListener
        {
            private readonly Action<GameDate> _callback;
            public int Order { get; }
            public TickGranularity Granularity { get; }

            public DelegateTickListener(int order, TickGranularity granularity, Action<GameDate> callback)
            {
                Order = order;
                Granularity = granularity;
                _callback = callback;
            }

            public void OnTick(GameDate currentDate) => _callback(currentDate);
        }
    }
}
