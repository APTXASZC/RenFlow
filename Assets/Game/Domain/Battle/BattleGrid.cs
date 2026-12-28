using System;
using System.Collections.Generic;
using Nindoryu.Core.Common;
using Nindoryu.Domain.NinjaArts;
using Nindoryu.Domain.World;

namespace Nindoryu.Domain.Battle
{
    /// <summary>
    /// 战棋地图单个网格单元的运行时状态。
    /// </summary>
    public sealed class BattleCell
    {
        public GridCoord Coord { get; }
        public TerrainType Terrain { get; set; }
        public int Elevation { get; set; }
        public bool IsObstacle { get; set; }
        public int BurningRemainingTurns { get; set; }
        public EntityId OccupantUnitId { get; set; } = EntityId.None;

        public bool IsBurning => BurningRemainingTurns > 0;

        public BattleCell(GridCoord coord, TerrainType terrain, int elevation)
        {
            Coord = coord;
            Terrain = terrain;
            Elevation = elevation;
        }

        public void WriteToHash(DeterministicHasher hasher)
        {
            hasher.Write(Coord.X);
            hasher.Write(Coord.Y);
            hasher.Write((int)Terrain);
            hasher.Write(Elevation);
            hasher.Write(IsObstacle);
            hasher.Write(BurningRemainingTurns);
            hasher.Write(OccupantUnitId);
        }
    }

    /// <summary>
    /// 纯 C# 战棋网格地图（支持 4×4..30×30，默认 10×10..20×20），含地形动态变更、燃烧地块与高差视线遮挡（LOS）。
    /// </summary>
    public sealed class BattleGrid
    {
        public const int MinDimension = 4;
        public const int MaxDimension = 30;

        private readonly BattleCell[] _cells;

        public int Width { get; }
        public int Height { get; }

        public BattleGrid(
            int width,
            int height,
            TerrainCatalog terrains,
            TerrainType defaultTerrain = TerrainType.Plain)
        {
            if (terrains == null) throw new ArgumentNullException(nameof(terrains));
            if (width < MinDimension || width > MaxDimension)
                throw new ArgumentOutOfRangeException(nameof(width), "Grid width must be between 4 and 30.");
            if (height < MinDimension || height > MaxDimension)
                throw new ArgumentOutOfRangeException(nameof(height), "Grid height must be between 4 and 30.");

            Width = width;
            Height = height;
            _cells = new BattleCell[width * height];

            TerrainConfig defCfg = terrains.GetRequired(defaultTerrain);
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    _cells[Index(x, y)] = new BattleCell(new GridCoord(x, y), defaultTerrain, defCfg.DefaultElevation);
                }
            }
        }

        public bool InBounds(GridCoord coord)
        {
            return coord.X >= 0 && coord.X < Width && coord.Y >= 0 && coord.Y < Height;
        }

        public BattleCell GetCell(GridCoord coord)
        {
            if (!InBounds(coord))
            {
                throw new ArgumentOutOfRangeException(nameof(coord), "Coordinate out of grid bounds: " + coord);
            }

            return _cells[Index(coord.X, coord.Y)];
        }

        public BattleCell GetCell(int x, int y) => GetCell(new GridCoord(x, y));

        public void SetTerrain(GridCoord coord, TerrainType terrain, TerrainCatalog terrains, bool updateElevation = true)
        {
            if (terrains == null) throw new ArgumentNullException(nameof(terrains));
            BattleCell cell = GetCell(coord);
            TerrainConfig cfg = terrains.GetRequired(terrain);

            cell.Terrain = terrain;
            if (updateElevation)
            {
                cell.Elevation = cfg.DefaultElevation;
            }

            if (ElementRules.IsWaterTerrain(terrain) || !cfg.CanIgnite)
            {
                cell.BurningRemainingTurns = 0;
            }
        }

        public void SetElevation(GridCoord coord, int elevation)
        {
            BattleCell cell = GetCell(coord);
            cell.Elevation = Math.Max(0, elevation);
        }

        public void SetObstacle(GridCoord coord, bool isObstacle)
        {
            BattleCell cell = GetCell(coord);
            cell.IsObstacle = isObstacle;
        }

        public bool IgniteCell(GridCoord coord, int durationTurns, TerrainCatalog terrains)
        {
            if (terrains == null) throw new ArgumentNullException(nameof(terrains));
            if (durationTurns <= 0) return false;

            BattleCell cell = GetCell(coord);
            TerrainConfig cfg = terrains.GetRequired(cell.Terrain);
            if (!cfg.CanIgnite || cell.IsObstacle)
            {
                return false;
            }

            if (durationTurns > cell.BurningRemainingTurns)
            {
                cell.BurningRemainingTurns = durationTurns;
            }

            return true;
        }

        public void TickTileHazards()
        {
            for (int i = 0; i < _cells.Length; i++)
            {
                if (_cells[i].BurningRemainingTurns > 0)
                {
                    _cells[i].BurningRemainingTurns--;
                }
            }
        }

        /// <summary>
        /// 确定性高差感知视线遮挡（LOS）判定：障碍物直接阻挡；阻挡视线的地形（如山地）仅在高于视线时遮挡。
        /// </summary>
        public bool HasLineOfSight(GridCoord from, GridCoord to, TerrainCatalog terrains)
        {
            if (terrains == null) throw new ArgumentNullException(nameof(terrains));
            if (!InBounds(from) || !InBounds(to)) return false;
            if (from == to || from.ManhattanDistance(to) <= 1) return true;

            int fromElev = GetCell(from).Elevation;
            int toElev = GetCell(to).Elevation;

            double startX = from.X + 0.5;
            double startY = from.Y + 0.5;
            double endX = to.X + 0.5;
            double endY = to.Y + 0.5;
            double dx = endX - startX;
            double dy = endY - startY;

            int steps = Math.Max(Math.Abs(to.X - from.X), Math.Abs(to.Y - from.Y)) * 4;
            HashSet<GridCoord> visited = new HashSet<GridCoord>();

            for (int s = 1; s < steps; s++)
            {
                double t = (double)s / steps;
                int cx = (int)Math.Floor(startX + (dx * t));
                int cy = (int)Math.Floor(startY + (dy * t));
                GridCoord sample = new GridCoord(cx, cy);

                if (sample == from || sample == to || !visited.Add(sample))
                {
                    continue;
                }

                if (!InBounds(sample))
                {
                    return false;
                }

                BattleCell cell = GetCell(sample);
                if (cell.IsObstacle)
                {
                    return false;
                }

                double lineElevation = fromElev + ((toElev - fromElev) * t);
                TerrainConfig cfg = terrains.GetRequired(cell.Terrain);
                if (cfg.BlocksLineOfSight && cell.Elevation >= lineElevation + 0.5)
                {
                    return false;
                }
            }

            return true;
        }

        public void WriteToHash(DeterministicHasher hasher)
        {
            hasher.Write(Width);
            hasher.Write(Height);
            for (int i = 0; i < _cells.Length; i++)
            {
                _cells[i].WriteToHash(hasher);
            }
        }

        private int Index(int x, int y) => (y * Width) + x;
    }
}
