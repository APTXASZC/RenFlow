using System;
using System.Collections.Generic;
using Nindoryu.Core.Common;
using Nindoryu.Domain.Configs;

namespace Nindoryu.Domain.Battle
{
    /// <summary>
    /// 可达移动范围计算结果，支持查询消耗、可停留格与路径回溯。
    /// </summary>
    public sealed class ReachableMap
    {
        public GridCoord Origin { get; }
        public Dictionary<GridCoord, int> Costs { get; }
        public Dictionary<GridCoord, GridCoord> Parents { get; }

        public ReachableMap(GridCoord origin, Dictionary<GridCoord, int> costs, Dictionary<GridCoord, GridCoord> parents)
        {
            Origin = origin;
            Costs = costs;
            Parents = parents;
        }

        public bool CanStopAt(BattleGrid grid, GridCoord target)
        {
            if (grid == null || !grid.InBounds(target)) return false;
            if (!Costs.ContainsKey(target)) return false;
            if (target == Origin) return true;
            return !grid.GetCell(target).OccupantUnitId.IsValid;
        }

        public IReadOnlyList<GridCoord> GetStoppableCells(BattleGrid grid)
        {
            List<GridCoord> result = new List<GridCoord>();
            foreach (GridCoord coord in Costs.Keys)
            {
                if (CanStopAt(grid, coord))
                {
                    result.Add(coord);
                }
            }

            result.Sort();
            return result;
        }

        public IReadOnlyList<GridCoord> ReconstructPath(GridCoord goal)
        {
            if (!Costs.ContainsKey(goal))
            {
                return new GridCoord[0];
            }

            List<GridCoord> path = new List<GridCoord>();
            GridCoord cur = goal;
            path.Add(cur);
            while (cur != Origin && Parents.TryGetValue(cur, out GridCoord parent))
            {
                cur = parent;
                path.Add(cur);
            }

            path.Reverse();
            return path;
        }
    }

    public sealed class PathResult
    {
        public bool Found { get; }
        public int TotalCost { get; }
        public IReadOnlyList<GridCoord> Steps { get; }

        public PathResult(bool found, int totalCost, IReadOnlyList<GridCoord> steps)
        {
            Found = found;
            TotalCost = totalCost;
            Steps = steps ?? new GridCoord[0];
        }

        public static readonly PathResult NotFound = new PathResult(false, int.MaxValue, new GridCoord[0]);
    }

    /// <summary>
    /// 确定性加权寻路器：提供带地形消耗/高度差/友军穿行的 Dijkstra 移动范围与 A* 最短路径。
    /// </summary>
    public static class GridPathfinder
    {
        public static ReachableMap ComputeReachable(
            BattleGrid grid,
            GridCoord start,
            int moveRange,
            BattleTeam unitTeam,
            Func<EntityId, BattleTeam?> occupantTeamResolver,
            TerrainCatalog terrains,
            GlobalBalanceConfig balance)
        {
            if (grid == null) throw new ArgumentNullException(nameof(grid));
            if (terrains == null) throw new ArgumentNullException(nameof(terrains));
            if (balance == null) throw new ArgumentNullException(nameof(balance));

            Dictionary<GridCoord, int> costs = new Dictionary<GridCoord, int>();
            Dictionary<GridCoord, GridCoord> parents = new Dictionary<GridCoord, GridCoord>();

            if (!grid.InBounds(start) || moveRange < 0)
            {
                return new ReachableMap(start, costs, parents);
            }

            costs[start] = 0;
            List<GridCoord> open = new List<GridCoord> { start };
            HashSet<GridCoord> closed = new HashSet<GridCoord>();

            while (open.Count > 0)
            {
                int bestIndex = 0;
                GridCoord current = open[0];
                int bestCost = costs[current];

                for (int i = 1; i < open.Count; i++)
                {
                    GridCoord candidate = open[i];
                    int cCost = costs[candidate];
                    if (cCost < bestCost || (cCost == bestCost && candidate.CompareTo(current) < 0))
                    {
                        bestIndex = i;
                        current = candidate;
                        bestCost = cCost;
                    }
                }

                open.RemoveAt(bestIndex);
                if (!closed.Add(current)) continue;

                BattleCell curCell = grid.GetCell(current);

                for (int d = 0; d < GridCoord.CardinalDirections.Length; d++)
                {
                    GridCoord next = current + GridCoord.CardinalDirections[d];
                    if (!grid.InBounds(next) || closed.Contains(next)) continue;

                    BattleCell nextCell = grid.GetCell(next);
                    if (!CanEnterCell(curCell, nextCell, unitTeam, occupantTeamResolver, terrains, balance, allowAnyOccupant: false, out int stepCost))
                    {
                        continue;
                    }

                    int newCost = bestCost + stepCost;
                    if (newCost > moveRange) continue;

                    if (!costs.TryGetValue(next, out int oldCost) || newCost < oldCost)
                    {
                        costs[next] = newCost;
                        parents[next] = current;
                        if (!open.Contains(next))
                        {
                            open.Add(next);
                        }
                    }
                }
            }

            return new ReachableMap(start, costs, parents);
        }

        public static PathResult FindPath(
            BattleGrid grid,
            GridCoord start,
            GridCoord goal,
            BattleTeam unitTeam,
            Func<EntityId, BattleTeam?> occupantTeamResolver,
            TerrainCatalog terrains,
            GlobalBalanceConfig balance,
            int maxCost = int.MaxValue,
            bool allowOccupiedGoal = false)
        {
            if (grid == null) throw new ArgumentNullException(nameof(grid));
            if (terrains == null) throw new ArgumentNullException(nameof(terrains));
            if (balance == null) throw new ArgumentNullException(nameof(balance));

            if (!grid.InBounds(start) || !grid.InBounds(goal)) return PathResult.NotFound;
            if (start == goal) return new PathResult(true, 0, new[] { start });

            BattleCell goalCell = grid.GetCell(goal);
            if (goalCell.IsObstacle || !terrains.GetRequired(goalCell.Terrain).IsWalkable)
            {
                return PathResult.NotFound;
            }
            if (!allowOccupiedGoal && goalCell.OccupantUnitId.IsValid)
            {
                return PathResult.NotFound;
            }

            Dictionary<GridCoord, int> gScore = new Dictionary<GridCoord, int> { [start] = 0 };
            Dictionary<GridCoord, int> fScore = new Dictionary<GridCoord, int> { [start] = start.ManhattanDistance(goal) };
            Dictionary<GridCoord, GridCoord> parents = new Dictionary<GridCoord, GridCoord>();
            List<GridCoord> open = new List<GridCoord> { start };
            HashSet<GridCoord> closed = new HashSet<GridCoord>();

            while (open.Count > 0)
            {
                int bestIndex = 0;
                GridCoord current = open[0];
                int bestF = fScore[current];
                int bestH = current.ManhattanDistance(goal);

                for (int i = 1; i < open.Count; i++)
                {
                    GridCoord candidate = open[i];
                    int cF = fScore[candidate];
                    int cH = candidate.ManhattanDistance(goal);
                    if (cF < bestF ||
                        (cF == bestF && cH < bestH) ||
                        (cF == bestF && cH == bestH && candidate.CompareTo(current) < 0))
                    {
                        bestIndex = i;
                        current = candidate;
                        bestF = cF;
                        bestH = cH;
                    }
                }

                open.RemoveAt(bestIndex);
                if (current == goal)
                {
                    List<GridCoord> path = new List<GridCoord>();
                    GridCoord step = goal;
                    path.Add(step);
                    while (step != start && parents.TryGetValue(step, out GridCoord parent))
                    {
                        step = parent;
                        path.Add(step);
                    }
                    path.Reverse();
                    return new PathResult(true, gScore[goal], path);
                }

                if (!closed.Add(current)) continue;
                BattleCell curCell = grid.GetCell(current);
                int curG = gScore[current];

                for (int d = 0; d < GridCoord.CardinalDirections.Length; d++)
                {
                    GridCoord next = current + GridCoord.CardinalDirections[d];
                    if (!grid.InBounds(next) || closed.Contains(next)) continue;

                    BattleCell nextCell = grid.GetCell(next);
                    bool isGoal = next == goal;
                    if (!CanEnterCell(curCell, nextCell, unitTeam, occupantTeamResolver, terrains, balance, isGoal && allowOccupiedGoal, out int stepCost))
                    {
                        continue;
                    }

                    int tentativeG = curG + stepCost;
                    if (tentativeG > maxCost) continue;

                    if (!gScore.TryGetValue(next, out int oldG) || tentativeG < oldG)
                    {
                        parents[next] = current;
                        gScore[next] = tentativeG;
                        fScore[next] = tentativeG + next.ManhattanDistance(goal);
                        if (!open.Contains(next))
                        {
                            open.Add(next);
                        }
                    }
                }
            }

            return PathResult.NotFound;
        }

        private static bool CanEnterCell(
            BattleCell from,
            BattleCell to,
            BattleTeam unitTeam,
            Func<EntityId, BattleTeam?> occupantTeamResolver,
            TerrainCatalog terrains,
            GlobalBalanceConfig balance,
            bool allowAnyOccupant,
            out int moveCost)
        {
            moveCost = 0;
            if (to.IsObstacle) return false;

            TerrainConfig cfg = terrains.GetRequired(to.Terrain);
            if (!cfg.IsWalkable) return false;

            if (Math.Abs(to.Elevation - from.Elevation) > balance.MaxClimbHeight)
            {
                return false;
            }

            if (!allowAnyOccupant && to.OccupantUnitId.IsValid)
            {
                BattleTeam? occupantTeam = occupantTeamResolver != null ? occupantTeamResolver(to.OccupantUnitId) : null;
                if (!occupantTeam.HasValue || occupantTeam.Value != unitTeam)
                {
                    return false;
                }
            }

            moveCost = cfg.MoveCost;
            return true;
        }
    }
}
