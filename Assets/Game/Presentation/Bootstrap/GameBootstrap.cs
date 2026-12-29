using System.IO;
using Nindoryu.Application.Coordinators;
using Nindoryu.Application.Presentation;
using Nindoryu.Core.Logging;
using Nindoryu.Infrastructure.Config;
using Nindoryu.Infrastructure.Persistence;
using UnityEngine;

namespace Nindoryu.Presentation.Bootstrap
{
    /// <summary>
    /// Unity 控制台日志适配器，使 Domain/Application 彻底不依赖 UnityEngine.Debug。
    /// </summary>
    public sealed class UnityGameLogger : IGameLogger
    {
        public void Log(LogLevel level, string category, string message)
        {
            string formatted = "[" + category + "] " + message;
            switch (level)
            {
                case LogLevel.Warning:
                    Debug.LogWarning(formatted);
                    break;
                case LogLevel.Error:
                    Debug.LogError(formatted);
                    break;
                default:
                    Debug.Log(formatted);
                    break;
            }
        }
    }

    /// <summary>
    /// Unity 表现层最小启动入口：仅负责路径解析、依赖组装与时钟驱动，不含任何游戏业务规则。
    /// </summary>
    public sealed class GameBootstrap : MonoBehaviour
    {
        [SerializeField] private int defaultSeed = 20261228;
        [SerializeField] private float secondsPerDayAt1x = 1.0f;
        [SerializeField] private bool useModLoader = true;
        [SerializeField] private bool useGzipSaves = true;
        [SerializeField] private bool useMacroWorld = false;
        [SerializeField] private int initialHistoryYears = 0;

        public GameSession Session { get; private set; }
        public float TimeScaleMultiplier { get; private set; }
        public bool IsPaused { get; private set; } = true;

        private float _dayAccumulator;

        private void Awake()
        {
            string configDir = Path.Combine(UnityEngine.Application.dataPath, "Game", "Content", "Configs");
            string modsDir = Path.Combine(UnityEngine.Application.persistentDataPath, "Mods");
            string savesDir = Path.Combine(UnityEngine.Application.persistentDataPath, "Saves");

            JsonConfigProvider configProvider = useModLoader
                ? (JsonConfigProvider)new ModConfigProvider(configDir, modsDir)
                : new JsonConfigProvider(configDir);
            FileSaveStorage saveStorage = new FileSaveStorage(savesDir, compressPayloads: useGzipSaves, compactJson: useGzipSaves);
            UnityGameLogger logger = new UnityGameLogger();

            Session = new GameSession(configProvider, saveStorage, logger);

            if (useMacroWorld)
            {
                var macroCfg = configProvider.LoadMacroWorldGenerationConfig();
                Session.StartNewWorldWithHistory(defaultSeed, macroCfg, initialHistoryYears);
            }
            else if (initialHistoryYears > 0)
            {
                Session.StartNewWorldWithHistory(defaultSeed, configProvider.LoadWorldGenerationConfig(), initialHistoryYears);
            }
            else
            {
                Session.StartNewWorld(defaultSeed);
            }

            TimeScaleMultiplier = 1.0f;
        }

        public GameHudPresenter CreateHudPresenter(IGameHudView view)
        {
            return new GameHudPresenter(Session, view);
        }

        private void Update()
        {
            if (IsPaused || Session == null || Session.ActiveWorld == null || TimeScaleMultiplier <= 0f)
            {
                return;
            }

            _dayAccumulator += Time.deltaTime * TimeScaleMultiplier;
            while (_dayAccumulator >= secondsPerDayAt1x)
            {
                _dayAccumulator -= secondsPerDayAt1x;
                Session.AdvanceDays(1);
            }
        }

        public void SetSimulationSpeed(float multiplier)
        {
            if (multiplier <= 0f)
            {
                IsPaused = true;
                TimeScaleMultiplier = 0f;
            }
            else
            {
                IsPaused = false;
                TimeScaleMultiplier = multiplier;
            }
        }
    }
}
