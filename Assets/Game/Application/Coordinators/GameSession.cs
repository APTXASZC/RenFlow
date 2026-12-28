using System;
using System.Collections.Generic;
using Nindoryu.Application.Commands;
using Nindoryu.Application.Ports;
using Nindoryu.Application.Queries;
using Nindoryu.Core.Common;
using Nindoryu.Core.EventBus;
using Nindoryu.Core.GameTime;
using Nindoryu.Core.Logging;
using Nindoryu.Domain.Battle;
using Nindoryu.Domain.Characters;
using Nindoryu.Domain.Configs;
using Nindoryu.Domain.Events;
using Nindoryu.Domain.Missions;
using Nindoryu.Domain.NinjaArts;
using Nindoryu.Domain.Player;
using Nindoryu.Domain.World;

namespace Nindoryu.Application.Coordinators
{
    /// <summary>
    /// 只读世界摘要视图模型，供 UI 与 Headless CLI 展示，严禁暴露可变领域集合。
    /// </summary>
    public sealed class WorldSummaryDto
    {
        public EntityId WorldId { get; set; }
        public string WorldName { get; set; } = string.Empty;
        public int Seed { get; set; }
        public GameDate CurrentDate { get; set; }
        public int CountryCount { get; set; }
        public int RegionCount { get; set; }
        public int RegionLinkCount { get; set; }
        public int VillageCount { get; set; }
        public int ClanCount { get; set; }
        public int OrganizationCount { get; set; }
        public int CharacterCount { get; set; }
        public int HistoryCount { get; set; }
        public PlayerViewMode CurrentViewMode { get; set; }
        public EntityId ControlledCharacterId { get; set; }
        public string StateHash { get; set; } = string.Empty;
    }

    /// <summary>
    /// 应用层主会话协调器：统一编排世界生成、时间推进、命令分发与存档读写。
    /// </summary>
    public sealed class GameSession
    {
        public const string CurrentGameVersion = "0.1.0-m0";

        private readonly IConfigProvider _configProvider;
        private readonly ISaveStorage _saveStorage;
        private readonly IGameLogger _logger;
        private readonly WorldGenerator _worldGenerator = new WorldGenerator();

        public IEventBus EventBus { get; }
        public CommandDispatcher Commands { get; }
        public WorldGenerationConfig WorldConfig { get; private set; }
        public GlobalBalanceConfig BalanceConfig { get; private set; }
        public SkillCatalog SkillCatalog { get; private set; }
        public SummonCatalog SummonCatalog { get; private set; }
        public TerrainCatalog TerrainCatalog { get; private set; }
        public MissionCatalog MissionCatalog { get; private set; }
        public WorldEventCatalog EventCatalog { get; private set; }
        public BloodlineCatalog BloodlineCatalog { get; private set; }
        public WorldQueryService Queries { get; private set; }
        public WorldState ActiveWorld { get; private set; }

        private TickScheduler _scheduler;
        private WorldSimulationEngine _simulationEngine;

        public GameSession(IConfigProvider configProvider, ISaveStorage saveStorage, IGameLogger logger = null)
        {
            _configProvider = configProvider ?? throw new ArgumentNullException(nameof(configProvider));
            _saveStorage = saveStorage ?? throw new ArgumentNullException(nameof(saveStorage));
            _logger = logger ?? NullGameLogger.Instance;

            EventBus = new EventBus();
            Commands = new CommandDispatcher(new PlayerPermissionGuard());
            RegisterBuiltInHandlers();
            ReloadConfigs();
        }

        public void ReloadConfigs()
        {
            WorldConfig = _configProvider.LoadWorldGenerationConfig();
            BalanceConfig = _configProvider.LoadGlobalBalanceConfig();
            SkillCatalog = _configProvider.LoadSkillCatalog();
            SummonCatalog = _configProvider.LoadSummonCatalog();
            TerrainCatalog = _configProvider.LoadTerrainCatalog();
            MissionCatalog = _configProvider.LoadMissionCatalog();
            EventCatalog = _configProvider.LoadWorldEventCatalog();
            BloodlineCatalog = _configProvider.LoadBloodlineCatalog();
            _logger.Info("Session", "Loaded static configs (World v" + WorldConfig.SchemaVersion +
                ", Balance v" + BalanceConfig.SchemaVersion +
                ", Skills v" + SkillCatalog.SchemaVersion + " / " + SkillCatalog.AllSkills.Count + " skills" +
                ", Summons v" + SummonCatalog.SchemaVersion + " / " + SummonCatalog.AllSummons.Count + " summons" +
                ", Terrains v" + TerrainCatalog.SchemaVersion + " / " + TerrainCatalog.AllTerrains.Count + " terrains" +
                ", Missions v" + MissionCatalog.SchemaVersion + " / " + MissionCatalog.AllTemplates.Count + " templates" +
                ", Events v" + EventCatalog.SchemaVersion + " / " + EventCatalog.AllTemplates.Count + " events" +
                ", Bloodlines v" + BloodlineCatalog.SchemaVersion + " / " + BloodlineCatalog.AllBloodlines.Count + " bloodlines).");
        }

        public WorldState StartNewWorld(int seed, string customWorldName = null)
        {
            return StartNewWorld(seed, WorldConfig, customWorldName);
        }

        public WorldState StartNewWorld(int seed, WorldGenerationConfig overrideConfig, string customWorldName = null)
        {
            DetachSimulation();

            WorldGenerationConfig configToUse = overrideConfig ?? WorldConfig;
            WorldState world = _worldGenerator.Generate(seed, configToUse, BalanceConfig, SkillCatalog, MissionCatalog, BloodlineCatalog);
            if (!string.IsNullOrWhiteSpace(customWorldName))
            {
                world.WorldName = customWorldName;
            }

            BindWorld(world);
            EventBus.Publish(new WorldGeneratedEvent(world.WorldId, world.Seed, world.CurrentDay));
            _logger.Info("Session", "Generated world '" + world.WorldName + "' (Seed=" + seed + ", Countries=" + world.Countries.Count + ", Regions=" + world.Regions.Count + ", Characters=" + world.Characters.Count + ").");
            return world;
        }

        public WorldState StartNewWorldWithHistory(
            int seed,
            WorldGenerationConfig baseConfig,
            int historyYears,
            string customWorldName = null)
        {
            WorldGenerationConfig source = baseConfig ?? WorldConfig;
            WorldGenerationConfig copy = new WorldGenerationConfig
            {
                SchemaVersion = source.SchemaVersion,
                DefaultWorldName = source.DefaultWorldName,
                CountryCount = source.CountryCount,
                RegionCount = source.RegionCount,
                VillageCount = source.VillageCount,
                ClansPerVillage = source.ClansPerVillage,
                InitialMembersPerClan = source.InitialMembersPerClan,
                InitialHistoryYears = Math.Max(0, historyYears),
                CountryNamePool = new List<string>(source.CountryNamePool),
                ClanNamePool = new List<string>(source.ClanNamePool),
                VillageNamePool = new List<string>(source.VillageNamePool),
                RegionNamePool = new List<string>(source.RegionNamePool),
                GivenNamePool = new List<string>(source.GivenNamePool)
            };
            return StartNewWorld(seed, copy, customWorldName);
        }

        public void AdvanceDays(int days)
        {
            EnsureActiveWorld();
            _scheduler.AdvanceDays(days);
        }

        public CommandResult ExecuteCommand(IGameCommand command)
        {
            EnsureActiveWorld();
            return Commands.Dispatch(ActiveWorld, command);
        }

        public SaveManifest SaveToSlot(string slotName)
        {
            EnsureActiveWorld();
            SaveManifest manifest = _saveStorage.Save(slotName, ActiveWorld, CurrentGameVersion);
            _logger.Info("Save", "Saved slot '" + slotName + "' at " + ActiveWorld.CurrentDate + " (Hash=" + manifest.StateHash.Substring(0, 12) + "...).");
            return manifest;
        }

        public SaveLoadResult LoadFromSlot(string slotName)
        {
            DetachSimulation();
            SaveLoadResult result = _saveStorage.Load(slotName);
            BindWorld(result.World);
            _logger.Info("Save", "Loaded slot '" + slotName + "' at " + ActiveWorld.CurrentDate + " (Hash=" + result.Manifest.StateHash.Substring(0, 12) + "...).");
            return result;
        }

        public IReadOnlyList<SaveManifest> ListSaveSlots()
        {
            return _saveStorage.ListSlots();
        }

        public WorldSummaryDto GetWorldSummary()
        {
            EnsureActiveWorld();
            return new WorldSummaryDto
            {
                WorldId = ActiveWorld.WorldId,
                WorldName = ActiveWorld.WorldName,
                Seed = ActiveWorld.Seed,
                CurrentDate = ActiveWorld.CurrentDate,
                CountryCount = ActiveWorld.Countries.Count,
                RegionCount = ActiveWorld.Regions.Count,
                RegionLinkCount = ActiveWorld.RegionLinks.Count,
                VillageCount = ActiveWorld.Villages.Count,
                ClanCount = ActiveWorld.Clans.Count,
                OrganizationCount = ActiveWorld.Organizations.Count,
                CharacterCount = ActiveWorld.Characters.Count,
                HistoryCount = ActiveWorld.HistoryLog.Count,
                CurrentViewMode = ActiveWorld.PlayerProfile.CurrentViewMode,
                ControlledCharacterId = ActiveWorld.PlayerProfile.ControlledCharacterId,
                StateHash = ActiveWorld.ComputeDeterministicHash()
            };
        }

        public BattleEngine CreateBattleForPendingMission(EntityId missionId)
        {
            EnsureActiveWorld();
            return MissionSystem.CreateMissionBattle(ActiveWorld, missionId, BalanceConfig, SkillCatalog, TerrainCatalog, SummonCatalog);
        }

        private void RegisterBuiltInHandlers()
        {
            Commands.RegisterHandler(new SwitchViewModeHandler(EventBus));
            Commands.RegisterHandler(new GrantClanAllowanceHandler(() => BalanceConfig));
            Commands.RegisterHandler(new EnqueueTrainingHandler(() => BalanceConfig, () => SkillCatalog));
            Commands.RegisterHandler(new ClearTrainingQueueHandler());
            Commands.RegisterHandler(new DispatchMissionHandler(() => MissionCatalog, () => BalanceConfig));
            Commands.RegisterHandler(new SettleManualMissionBattleHandler(() => BalanceConfig, EventBus));
            Commands.RegisterHandler(new ResolveWorldEventHandler(() => EventCatalog, () => BalanceConfig, EventBus));
            Commands.RegisterHandler(new ArrangeMarriageHandler(() => BalanceConfig, EventBus));
            Commands.RegisterHandler(new DesignateClanHeirHandler());
            Commands.RegisterHandler(new AppointClanElderHandler(() => BalanceConfig, EventBus));
            Commands.RegisterHandler(new DismissClanElderHandler(EventBus));
            Commands.RegisterHandler(new ChangeSuccessionLawHandler(() => BalanceConfig, EventBus));
            Commands.RegisterHandler(new ConveneClanCouncilHandler(() => BalanceConfig, EventBus));
            Commands.RegisterHandler(new AppointDepartmentHeadHandler(EventBus));
            Commands.RegisterHandler(new SetVillageTaxRateHandler(() => BalanceConfig, EventBus));
            Commands.RegisterHandler(new UpgradeVillageDepartmentHandler(() => BalanceConfig, EventBus));
            Commands.RegisterHandler(new DelegatePermissionHandler(EventBus));
            Commands.RegisterHandler(new ReclaimDelegatedPermissionHandler(EventBus));
            Commands.RegisterHandler(new SwitchControlledCharacterHandler(EventBus));
            Commands.RegisterHandler(new ImproveVillageRelationHandler(EventBus));
            Commands.RegisterHandler(new FormVillageAllianceHandler(() => BalanceConfig, EventBus));
            Commands.RegisterHandler(new DeclareVillageWarHandler(() => BalanceConfig, EventBus));
            Commands.RegisterHandler(new MakeVillagePeaceHandler(() => BalanceConfig, EventBus));
            Commands.RegisterHandler(new DefectCharacterHandler(() => BalanceConfig, EventBus));
            Commands.RegisterHandler(new HuntRogueBountyHandler(() => BalanceConfig, EventBus));
            Commands.RegisterHandler(new ExploreSecretRealmHandler(() => BalanceConfig, EventBus));
            Commands.RegisterHandler(new SignSummonContractHandler(() => SummonCatalog, () => SkillCatalog, EventBus));
            Commands.RegisterHandler(new LearnNinjaSkillHandler(() => SkillCatalog));
        }

        private void BindWorld(WorldState world)
        {
            ActiveWorld = world;
            Queries = new WorldQueryService(world, BalanceConfig, SkillCatalog, MissionCatalog, EventCatalog, BloodlineCatalog, SummonCatalog);
            _scheduler = new TickScheduler(world.CurrentDate);
            _simulationEngine = new WorldSimulationEngine(world, BalanceConfig, EventBus, SkillCatalog, TerrainCatalog, MissionCatalog, EventCatalog, BloodlineCatalog, WorldConfig);
            _simulationEngine.Attach(_scheduler);
        }

        private void DetachSimulation()
        {
            if (_simulationEngine != null && _scheduler != null)
            {
                _simulationEngine.Detach(_scheduler);
            }

            Queries = null;
            _simulationEngine = null;
            _scheduler = null;
        }

        private void EnsureActiveWorld()
        {
            if (ActiveWorld == null || _scheduler == null)
            {
                throw new InvalidOperationException("No active world loaded. Call StartNewWorld or LoadFromSlot first.");
            }
        }
    }
}
