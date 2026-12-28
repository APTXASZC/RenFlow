using System;
using System.Collections.Generic;
using Nindoryu.Domain.NinjaArts;

namespace Nindoryu.Domain.Battle
{
    /// <summary>
    /// 技能施放射程与作用区域（Single/Self/Line/Cross/Circle/Cone）确定性计算器。
    /// </summary>
    public static class SkillAreaCalculator
    {
        public static IReadOnlyList<GridCoord> GetCastableTargetTiles(
            BattleGrid grid,
            GridCoord origin,
            SkillConfig skill,
            TerrainCatalog terrains,
            bool requireLineOfSight = true)
        {
            if (grid == null) throw new ArgumentNullException(nameof(grid));
            if (skill == null) throw new ArgumentNullException(nameof(skill));
            if (terrains == null) throw new ArgumentNullException(nameof(terrains));

            List<GridCoord> result = new List<GridCoord>();
            if (!grid.InBounds(origin)) return result;

            if (skill.AreaShape == AreaShape.Self || skill.TargetRule == SkillTargetRule.Self)
            {
                result.Add(origin);
                return result;
            }

            for (int y = 0; y < grid.Height; y++)
            {
                for (int x = 0; x < grid.Width; x++)
                {
                    GridCoord coord = new GridCoord(x, y);
                    int dist = origin.ManhattanDistance(coord);
                    if (dist < skill.MinRange || dist > skill.MaxRange)
                    {
                        continue;
                    }

                    if (requireLineOfSight && dist > 1 && !grid.HasLineOfSight(origin, coord, terrains))
                    {
                        continue;
                    }

                    result.Add(coord);
                }
            }

            result.Sort();
            return result;
        }

        public static IReadOnlyList<GridCoord> GetAffectedCells(
            BattleGrid grid,
            GridCoord casterPos,
            GridCoord targetPos,
            SkillConfig skill)
        {
            if (grid == null) throw new ArgumentNullException(nameof(grid));
            if (skill == null) throw new ArgumentNullException(nameof(skill));

            SortedSet<GridCoord> cells = new SortedSet<GridCoord>();

            switch (skill.AreaShape)
            {
                case AreaShape.Self:
                    TryAdd(grid, cells, casterPos);
                    break;

                case AreaShape.Single:
                    TryAdd(grid, cells, targetPos);
                    break;

                case AreaShape.Circle:
                    for (int dy = -skill.AreaRadius; dy <= skill.AreaRadius; dy++)
                    {
                        for (int dx = -skill.AreaRadius; dx <= skill.AreaRadius; dx++)
                        {
                            if (Math.Abs(dx) + Math.Abs(dy) <= skill.AreaRadius)
                            {
                                TryAdd(grid, cells, new GridCoord(targetPos.X + dx, targetPos.Y + dy));
                            }
                        }
                    }
                    break;

                case AreaShape.Cross:
                    TryAdd(grid, cells, targetPos);
                    for (int k = 1; k <= skill.AreaRadius; k++)
                    {
                        for (int d = 0; d < GridCoord.CardinalDirections.Length; d++)
                        {
                            GridCoord dir = GridCoord.CardinalDirections[d];
                            TryAdd(grid, cells, new GridCoord(targetPos.X + (dir.X * k), targetPos.Y + (dir.Y * k)));
                        }
                    }
                    break;

                case AreaShape.Line:
                {
                    GridCoord dir = ResolveCardinalDirection(casterPos, targetPos);
                    for (int k = 0; k <= skill.AreaRadius; k++)
                    {
                        TryAdd(grid, cells, new GridCoord(targetPos.X + (dir.X * k), targetPos.Y + (dir.Y * k)));
                    }
                    break;
                }

                case AreaShape.Cone:
                {
                    GridCoord dir = ResolveCardinalDirection(casterPos, targetPos);
                    GridCoord perp = new GridCoord(-dir.Y, dir.X);
                    for (int depth = 0; depth <= skill.AreaRadius; depth++)
                    {
                        for (int lateral = -depth; lateral <= depth; lateral++)
                        {
                            TryAdd(grid, cells, new GridCoord(
                                targetPos.X + (dir.X * depth) + (perp.X * lateral),
                                targetPos.Y + (dir.Y * depth) + (perp.Y * lateral)));
                        }
                    }
                    break;
                }
            }

            List<GridCoord> ordered = new List<GridCoord>(cells.Count);
            ordered.AddRange(cells);
            return ordered;
        }

        public static GridCoord ResolveCardinalDirection(GridCoord from, GridCoord to)
        {
            int dx = to.X - from.X;
            int dy = to.Y - from.Y;
            if (dx == 0 && dy == 0) return new GridCoord(1, 0);

            if (Math.Abs(dx) >= Math.Abs(dy))
            {
                return new GridCoord(dx > 0 ? 1 : -1, 0);
            }

            return new GridCoord(0, dy > 0 ? 1 : -1);
        }

        private static void TryAdd(BattleGrid grid, SortedSet<GridCoord> set, GridCoord coord)
        {
            if (grid.InBounds(coord))
            {
                set.Add(coord);
            }
        }
    }
}
