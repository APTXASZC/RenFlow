using System;
using System.Collections.Generic;
using Nindoryu.Domain.World;

namespace Nindoryu.Domain.Battle
{
    /// <summary>
    /// 战棋地形静态配置 DTO（从 terrains.json 加载，运行时只读）。
    /// </summary>
    public sealed class TerrainConfig
    {
        public TerrainType Terrain { get; set; }
        public string DisplayName { get; set; } = string.Empty;
        public bool IsWalkable { get; set; } = true;
        public int MoveCost { get; set; } = 1;
        public int DefaultElevation { get; set; }
        public bool BlocksLineOfSight { get; set; }
        public int DefenseBonus { get; set; }
        public double EvasionBonus { get; set; }
        public bool CanIgnite { get; set; }

        public void Validate()
        {
            if (string.IsNullOrWhiteSpace(DisplayName))
                throw new InvalidOperationException("TerrainConfig " + Terrain + " DisplayName cannot be empty.");
            if (MoveCost < 1)
                throw new InvalidOperationException("TerrainConfig " + Terrain + " MoveCost must be >= 1.");
            if (DefaultElevation < 0)
                throw new InvalidOperationException("TerrainConfig " + Terrain + " DefaultElevation cannot be negative.");
            if (DefenseBonus < 0)
                throw new InvalidOperationException("TerrainConfig " + Terrain + " DefenseBonus cannot be negative.");
            if (EvasionBonus < 0.0)
                throw new InvalidOperationException("TerrainConfig " + Terrain + " EvasionBonus cannot be negative.");
        }
    }

    /// <summary>
    /// 战棋地形只读目录，强制覆盖全部 TerrainType 枚举值。
    /// </summary>
    public sealed class TerrainCatalog
    {
        private readonly Dictionary<TerrainType, TerrainConfig> _byType;

        public int SchemaVersion { get; }
        public IReadOnlyList<TerrainConfig> AllTerrains { get; }

        public TerrainCatalog(int schemaVersion, IEnumerable<TerrainConfig> terrains)
        {
            SchemaVersion = schemaVersion;
            _byType = new Dictionary<TerrainType, TerrainConfig>();
            List<TerrainConfig> ordered = new List<TerrainConfig>();

            if (terrains != null)
            {
                foreach (TerrainConfig cfg in terrains)
                {
                    if (cfg == null) continue;
                    cfg.Validate();
                    if (_byType.ContainsKey(cfg.Terrain))
                    {
                        throw new InvalidOperationException("Duplicate TerrainType in TerrainCatalog: " + cfg.Terrain);
                    }

                    _byType[cfg.Terrain] = cfg;
                    ordered.Add(cfg);
                }
            }

            ordered.Sort((a, b) => ((int)a.Terrain).CompareTo((int)b.Terrain));
            AllTerrains = ordered;
            Validate();
        }

        public void Validate()
        {
            if (SchemaVersion < 1) throw new InvalidOperationException("TerrainCatalog.SchemaVersion must be >= 1.");

            TerrainType[] allTypes = (TerrainType[])Enum.GetValues(typeof(TerrainType));
            for (int i = 0; i < allTypes.Length; i++)
            {
                if (!_byType.ContainsKey(allTypes[i]))
                {
                    throw new InvalidOperationException("TerrainCatalog missing required TerrainType entry: " + allTypes[i]);
                }
            }
        }

        public bool TryGet(TerrainType terrain, out TerrainConfig config)
        {
            return _byType.TryGetValue(terrain, out config);
        }

        public TerrainConfig GetRequired(TerrainType terrain)
        {
            if (!_byType.TryGetValue(terrain, out TerrainConfig cfg))
            {
                throw new KeyNotFoundException("TerrainType not found in TerrainCatalog: " + terrain);
            }

            return cfg;
        }
    }
}
