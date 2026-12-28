using System.Collections.Generic;
using Nindoryu.Domain.Battle;
using Nindoryu.Domain.Characters;
using Nindoryu.Domain.Configs;
using Nindoryu.Domain.Events;
using Nindoryu.Domain.Missions;
using Nindoryu.Domain.NinjaArts;
using Nindoryu.Domain.World;

namespace Nindoryu.Application.Ports
{
    /// <summary>
    /// 静态配置加载端口（由 Infrastructure 层实现）。
    /// </summary>
    public interface IConfigProvider
    {
        WorldGenerationConfig LoadWorldGenerationConfig();
        WorldGenerationConfig LoadMacroWorldGenerationConfig();
        GlobalBalanceConfig LoadGlobalBalanceConfig();
        SkillCatalog LoadSkillCatalog();
        SummonCatalog LoadSummonCatalog();
        TerrainCatalog LoadTerrainCatalog();
        MissionCatalog LoadMissionCatalog();
        WorldEventCatalog LoadWorldEventCatalog();
        BloodlineCatalog LoadBloodlineCatalog();
    }

    /// <summary>
    /// 存档清单元数据，用于槽位展示、版本迁移与状态完整性核对。
    /// </summary>
    public sealed class SaveManifest
    {
        public int SchemaVersion { get; set; }
        public string GameVersion { get; set; } = string.Empty;
        public string SlotName { get; set; } = string.Empty;
        public string WorldName { get; set; } = string.Empty;
        public int Seed { get; set; }
        public long CurrentDay { get; set; }
        public string SavedAtUtc { get; set; } = string.Empty;
        public string StateHash { get; set; } = string.Empty;
    }

    public sealed class SaveLoadResult
    {
        public WorldState World { get; }
        public SaveManifest Manifest { get; }
        public int MigratedFromVersion { get; }

        public SaveLoadResult(WorldState world, SaveManifest manifest, int migratedFromVersion)
        {
            World = world;
            Manifest = manifest;
            MigratedFromVersion = migratedFromVersion;
        }
    }

    /// <summary>
    /// 存档存储端口（M0 实现分域打包 JSON 原子写入，M4 可无缝切换 SQLite）。
    /// </summary>
    public interface ISaveStorage
    {
        SaveManifest Save(string slotName, WorldState world, string gameVersion);
        SaveLoadResult Load(string slotName);
        IReadOnlyList<SaveManifest> ListSlots();
        bool DeleteSlot(string slotName);
    }
}
