using System;
using System.Collections.Generic;
using Nindoryu.Core.Common;
using Nindoryu.Core.Random;

namespace Nindoryu.Domain.World
{
    /// <summary>
    /// 大地图跨区域路径规划结果（全整数代价，确保跨平台确定性）。
    /// </summary>
    public sealed class WorldRouteResult
    {
        public bool IsReachable { get; set; }
        public IReadOnlyList<EntityId> RegionPath { get; set; } = new EntityId[0];
        public int TotalTravelCost { get; set; }
        public int EstimatedTravelDays { get; set; }
        public bool CrossesNationalBorder { get; set; }
    }

    /// <summary>
    /// 世界大地图拓扑构建与路径规划系统：
    /// 负责确定性坐标布局、气候/资源分布、Voronoi 国家与忍村疆域划分、单连通邻接图桥接、干道升级与 Dijkstra 寻路。
    /// </summary>
    public static class WorldMapTopology
    {
        private const int MapMinCoord = 40;
        private const int MapMaxCoord = 960;

        public static void BuildConnectedTopology(
            WorldState world,
            IReadOnlyList<EntityId> regionIds,
            IReadOnlyList<EntityId> countryIds,
            IReadOnlyList<EntityId> villageIds)
        {
            if (world == null) throw new ArgumentNullException(nameof(world));
            if (regionIds == null || regionIds.Count == 0) return;

            DeterministicRng rng = world.Rng;
            int n = regionIds.Count;
            int cols = (int)Math.Ceiling(Math.Sqrt(n));
            int rows = (int)Math.Ceiling((double)n / cols);

            int widthSpan = MapMaxCoord - MapMinCoord;
            int heightSpan = MapMaxCoord - MapMinCoord;
            int stepX = cols > 1 ? widthSpan / (cols - 1) : 0;
            int stepY = rows > 1 ? heightSpan / (rows - 1) : 0;
            int jitterX = stepX > 0 ? Math.Max(4, stepX / 4) : 0;
            int jitterY = stepY > 0 ? Math.Max(4, stepY / 4) : 0;

            Dictionary<int, EntityId> gridCellToRegion = new Dictionary<int, EntityId>();

            // 1) 生成抖动网格坐标与纬度气候/资源
            for (int i = 0; i < n; i++)
            {
                EntityId rId = regionIds[i];
                RegionRecord region = world.Regions[rId];
                int col = i % cols;
                int row = i / cols;

                int x = cols > 1 ? MapMinCoord + (col * stepX) : 500;
                int y = rows > 1 ? MapMinCoord + (row * stepY) : 500;

                if (jitterX > 0) x = ClampInt(x + rng.NextInt(-jitterX, jitterX + 1), MapMinCoord, MapMaxCoord);
                if (jitterY > 0) y = ClampInt(y + rng.NextInt(-jitterY, jitterY + 1), MapMinCoord, MapMaxCoord);

                region.MapX = x;
                region.MapY = y;
                region.Climate = ResolveClimate(y, region.Terrain, rng);
                region.PrimaryResource = ResolveResource(region.Terrain, region.Climate, rng);
                region.ResourceRichness = rng.NextInt(30, 96);

                gridCellToRegion[(row * cols) + col] = rId;
            }

            // 2) 重选忍村驻地（最远点采样分散布局，保证各忍村位置拉开距离）
            List<EntityId> seatRegionIds = new List<EntityId>(villageIds.Count);
            HashSet<EntityId> usedSeats = new HashSet<EntityId>();
            for (int v = 0; v < villageIds.Count; v++)
            {
                EntityId chosen = EntityId.None;
                if (v == 0)
                {
                    chosen = regionIds[0];
                }
                else
                {
                    long bestMinDistSq = -1;
                    for (int r = 0; r < n; r++)
                    {
                        EntityId candidate = regionIds[r];
                        if (usedSeats.Contains(candidate)) continue;
                        long minDistSq = long.MaxValue;
                        for (int s = 0; s < seatRegionIds.Count; s++)
                        {
                            long dSq = SquaredDistance(world.Regions[candidate], world.Regions[seatRegionIds[s]]);
                            if (dSq < minDistSq) minDistSq = dSq;
                        }

                        if (minDistSq > bestMinDistSq || (minDistSq == bestMinDistSq && (!chosen.IsValid || candidate < chosen)))
                        {
                            bestMinDistSq = minDistSq;
                            chosen = candidate;
                        }
                    }
                }

                if (chosen.IsValid)
                {
                    usedSeats.Add(chosen);
                    seatRegionIds.Add(chosen);
                    VillageRecord village = world.Villages[villageIds[v]];
                    village.RegionId = chosen;
                    RegionRecord host = world.Regions[chosen];
                    host.OwnerVillageId = village.Id;
                    host.CountryId = village.CountryId;
                    host.Terrain = TerrainType.Town;
                    host.TrafficQuality = 85;
                }
            }

            // 3) 设置各国家首都区域
            for (int c = 0; c < countryIds.Count; c++)
            {
                CountryRecord country = world.Countries[countryIds[c]];
                if (country.PrimaryVillageId.IsValid && world.Villages.TryGetValue(country.PrimaryVillageId, out VillageRecord primaryVillage))
                {
                    country.CapitalRegionId = primaryVillage.RegionId;
                }
            }

            // 4) 使用整数欧氏距离平方 Voronoi 划分其余区域的忍村辖区与所属国家
            for (int r = 0; r < n; r++)
            {
                EntityId rId = regionIds[r];
                if (usedSeats.Contains(rId)) continue;

                RegionRecord region = world.Regions[rId];
                EntityId nearestVillageId = EntityId.None;
                long nearestDistSq = long.MaxValue;

                for (int v = 0; v < villageIds.Count; v++)
                {
                    VillageRecord vRec = world.Villages[villageIds[v]];
                    long dSq = SquaredDistance(region, world.Regions[vRec.RegionId]);
                    if (dSq < nearestDistSq || (dSq == nearestDistSq && (!nearestVillageId.IsValid || vRec.Id < nearestVillageId)))
                    {
                        nearestDistSq = dSq;
                        nearestVillageId = vRec.Id;
                    }
                }

                if (nearestVillageId.IsValid)
                {
                    region.OwnerVillageId = nearestVillageId;
                    region.CountryId = world.Villages[nearestVillageId].CountryId;
                }
            }

            // 5) 建立平面网格邻接边（右、下、以及确定性对角边）
            world.RegionLinks.Clear();
            for (int row = 0; row < rows; row++)
            {
                for (int col = 0; col < cols; col++)
                {
                    int idx = (row * cols) + col;
                    if (!gridCellToRegion.TryGetValue(idx, out EntityId aId)) continue;

                    if (col + 1 < cols && gridCellToRegion.TryGetValue(idx + 1, out EntityId rightId))
                    {
                        AddOrUpdateLink(world, aId, rightId, RoadTier.Trail, isSeaRoute: false);
                    }

                    if (row + 1 < rows && gridCellToRegion.TryGetValue(idx + cols, out EntityId downId))
                    {
                        AddOrUpdateLink(world, aId, downId, RoadTier.Trail, isSeaRoute: false);
                    }

                    if (col + 1 < cols && row + 1 < rows && gridCellToRegion.TryGetValue(idx + cols + 1, out EntityId diagId))
                    {
                        if (rng.NextDouble() < 0.35)
                        {
                            AddOrUpdateLink(world, aId, diagId, RoadTier.Wilderness, isSeaRoute: false);
                        }
                    }
                }
            }

            // 6) 确保全图 100% 单连通（BFS 检查 + 跨分量最近桥接）
            world.RebuildIndex();
            EnsureSingleConnectedComponent(world, regionIds);
            world.RebuildIndex();

            // 7) 升级国家都城及忍村驻地间的干道为官道/驿道
            for (int i = 0; i < villageIds.Count; i++)
            {
                VillageRecord va = world.Villages[villageIds[i]];
                for (int j = i + 1; j < villageIds.Count; j++)
                {
                    VillageRecord vb = world.Villages[villageIds[j]];
                    bool sameCountry = va.CountryId == vb.CountryId;
                    bool bothPrimary = IsPrimaryVillage(world, va.Id) && IsPrimaryVillage(world, vb.Id);
                    if (!sameCountry && !bothPrimary) continue;

                    WorldRouteResult route = FindShortestRoute(world, va.RegionId, vb.RegionId);
                    if (!route.IsReachable || route.RegionPath.Count < 2) continue;

                    RoadTier upgradeTier = sameCountry ? RoadTier.PostRoad : RoadTier.Highway;
                    for (int p = 0; p < route.RegionPath.Count - 1; p++)
                    {
                        string key = RegionLinkRecord.BuildPairKey(route.RegionPath[p], route.RegionPath[p + 1], out _, out _);
                        if (world.RegionLinks.TryGetValue(key, out RegionLinkRecord link) && link.RoadTier < upgradeTier)
                        {
                            link.RoadTier = upgradeTier;
                        }
                    }
                }
            }

            // 8) 根据度数、路网等级、是否边境与驻地属性计算战略价值与交通度
            for (int i = 0; i < n; i++)
            {
                EntityId rId = regionIds[i];
                RegionRecord region = world.Regions[rId];
                IReadOnlyList<RegionLinkRecord> links = world.Index.GetRegionLinks(world, rId);

                int bestRoad = 0;
                bool isBorder = false;
                for (int l = 0; l < links.Count; l++)
                {
                    if ((int)links[l].RoadTier > bestRoad) bestRoad = (int)links[l].RoadTier;
                    EntityId otherId = links[l].GetOther(rId);
                    if (world.Regions[otherId].CountryId != region.CountryId)
                    {
                        isBorder = true;
                    }
                }

                int traffic = 30 + (links.Count * 8) + (bestRoad * 14);
                if (usedSeats.Contains(rId)) traffic += 15;
                region.TrafficQuality = ClampInt(traffic, 15, 100);

                int strategic = 25 + (region.ResourceRichness / 4) + (links.Count * 6) + (bestRoad * 5);
                if (isBorder) strategic += 18;
                if (usedSeats.Contains(rId)) strategic += 22;
                region.StrategicValue = ClampInt(strategic, 15, 100);
            }
        }

        public static int ComputeEdgeTravelCost(WorldState world, RegionLinkRecord link, EntityId destRegionId)
        {
            if (world == null || link == null) return 9999;

            int baseDist = Math.Max(10, link.Distance);
            int roadPercent;
            switch (link.RoadTier)
            {
                case RoadTier.PostRoad: roadPercent = 55; break;
                case RoadTier.Highway: roadPercent = 70; break;
                case RoadTier.Trail: roadPercent = 100; break;
                case RoadTier.Wilderness:
                default: roadPercent = 145; break;
            }

            int terrainPercent = 100;
            if (world.Regions.TryGetValue(destRegionId, out RegionRecord dest))
            {
                switch (dest.Terrain)
                {
                    case TerrainType.Mountain: terrainPercent = 135; break;
                    case TerrainType.Swamp:
                    case TerrainType.Snowfield: terrainPercent = 125; break;
                    case TerrainType.Desert: terrainPercent = 120; break;
                    case TerrainType.Forest: terrainPercent = 110; break;
                    case TerrainType.Town: terrainPercent = 85; break;
                    default: terrainPercent = 100; break;
                }
            }

            long cost = ((long)baseDist * roadPercent * terrainPercent) / 10000L;
            return (int)Math.Max(5L, cost);
        }

        public static WorldRouteResult FindShortestRoute(WorldState world, EntityId fromRegionId, EntityId toRegionId)
        {
            if (world == null) throw new ArgumentNullException(nameof(world));
            if (!world.Regions.ContainsKey(fromRegionId) || !world.Regions.ContainsKey(toRegionId))
            {
                return new WorldRouteResult { IsReachable = false };
            }

            if (fromRegionId == toRegionId)
            {
                return new WorldRouteResult
                {
                    IsReachable = true,
                    RegionPath = new[] { fromRegionId },
                    TotalTravelCost = 0,
                    EstimatedTravelDays = 0,
                    CrossesNationalBorder = false
                };
            }

            List<EntityId> allRegionIds = WorldState.SortedKeys(world.Regions);
            Dictionary<EntityId, int> dist = new Dictionary<EntityId, int>(allRegionIds.Count);
            Dictionary<EntityId, EntityId> prev = new Dictionary<EntityId, EntityId>(allRegionIds.Count);
            HashSet<EntityId> visited = new HashSet<EntityId>();

            for (int i = 0; i < allRegionIds.Count; i++)
            {
                dist[allRegionIds[i]] = int.MaxValue;
            }
            dist[fromRegionId] = 0;

            for (int iter = 0; iter < allRegionIds.Count; iter++)
            {
                EntityId current = EntityId.None;
                int currentBest = int.MaxValue;

                for (int i = 0; i < allRegionIds.Count; i++)
                {
                    EntityId id = allRegionIds[i];
                    if (visited.Contains(id)) continue;
                    int d = dist[id];
                    if (d < currentBest || (d == currentBest && d < int.MaxValue && (!current.IsValid || id < current)))
                    {
                        currentBest = d;
                        current = id;
                    }
                }

                if (!current.IsValid || currentBest == int.MaxValue) break;
                if (current == toRegionId) break;

                visited.Add(current);
                IReadOnlyList<RegionLinkRecord> links = world.Index.GetRegionLinks(world, current);
                for (int l = 0; l < links.Count; l++)
                {
                    RegionLinkRecord link = links[l];
                    EntityId neighbor = link.GetOther(current);
                    if (visited.Contains(neighbor)) continue;

                    int stepCost = ComputeEdgeTravelCost(world, link, neighbor);
                    int nextCost = currentBest + stepCost;
                    if (nextCost < dist[neighbor] ||
                        (nextCost == dist[neighbor] && (!prev.TryGetValue(neighbor, out EntityId curPrev) || current < curPrev)))
                    {
                        dist[neighbor] = nextCost;
                        prev[neighbor] = current;
                    }
                }
            }

            if (dist[toRegionId] == int.MaxValue)
            {
                return new WorldRouteResult { IsReachable = false };
            }

            List<EntityId> path = new List<EntityId>();
            EntityId trace = toRegionId;
            while (trace.IsValid)
            {
                path.Add(trace);
                if (trace == fromRegionId) break;
                trace = prev.TryGetValue(trace, out EntityId p) ? p : EntityId.None;
            }
            path.Reverse();

            bool crossesBorder = false;
            EntityId startCountry = world.Regions[fromRegionId].CountryId;
            for (int i = 1; i < path.Count; i++)
            {
                if (world.Regions[path[i]].CountryId != startCountry)
                {
                    crossesBorder = true;
                    break;
                }
            }

            int totalCost = dist[toRegionId];
            int days = Math.Max(1, (totalCost + 79) / 80);
            return new WorldRouteResult
            {
                IsReachable = true,
                RegionPath = path.AsReadOnly(),
                TotalTravelCost = totalCost,
                EstimatedTravelDays = days,
                CrossesNationalBorder = crossesBorder
            };
        }

        public static bool IsGraphConnected(WorldState world)
        {
            if (world == null) return false;
            List<EntityId> allIds = WorldState.SortedKeys(world.Regions);
            if (allIds.Count <= 1) return true;

            HashSet<EntityId> visited = new HashSet<EntityId>();
            Queue<EntityId> queue = new Queue<EntityId>();
            visited.Add(allIds[0]);
            queue.Enqueue(allIds[0]);

            while (queue.Count > 0)
            {
                EntityId cur = queue.Dequeue();
                IReadOnlyList<EntityId> neighbors = world.Index.GetNeighborRegionIds(cur);
                for (int i = 0; i < neighbors.Count; i++)
                {
                    if (visited.Add(neighbors[i]))
                    {
                        queue.Enqueue(neighbors[i]);
                    }
                }
            }

            return visited.Count == allIds.Count;
        }

        public static IReadOnlyList<EntityId> GetBorderRegions(WorldState world, EntityId countryId)
        {
            if (world == null || !countryId.IsValid) return new EntityId[0];
            IReadOnlyList<EntityId> regions = world.Index.GetCountryRegions(countryId);
            List<EntityId> borders = new List<EntityId>();

            for (int i = 0; i < regions.Count; i++)
            {
                EntityId rId = regions[i];
                IReadOnlyList<EntityId> neighbors = world.Index.GetNeighborRegionIds(rId);
                for (int n = 0; n < neighbors.Count; n++)
                {
                    if (world.Regions[neighbors[n]].CountryId != countryId)
                    {
                        borders.Add(rId);
                        break;
                    }
                }
            }

            return borders;
        }

        public static IReadOnlyList<EntityId> GetNeighborCountryIds(WorldState world, EntityId countryId)
        {
            if (world == null || !countryId.IsValid) return new EntityId[0];
            SortedSet<EntityId> result = new SortedSet<EntityId>();
            IReadOnlyList<EntityId> borders = GetBorderRegions(world, countryId);
            for (int i = 0; i < borders.Count; i++)
            {
                IReadOnlyList<EntityId> neighbors = world.Index.GetNeighborRegionIds(borders[i]);
                for (int n = 0; n < neighbors.Count; n++)
                {
                    EntityId otherCountry = world.Regions[neighbors[n]].CountryId;
                    if (otherCountry.IsValid && otherCountry != countryId)
                    {
                        result.Add(otherCountry);
                    }
                }
            }

            EntityId[] arr = new EntityId[result.Count];
            result.CopyTo(arr);
            return arr;
        }

        private static void EnsureSingleConnectedComponent(WorldState world, IReadOnlyList<EntityId> regionIds)
        {
            if (regionIds.Count <= 1) return;

            while (true)
            {
                HashSet<EntityId> visited = new HashSet<EntityId>();
                Queue<EntityId> queue = new Queue<EntityId>();
                visited.Add(regionIds[0]);
                queue.Enqueue(regionIds[0]);

                while (queue.Count > 0)
                {
                    EntityId cur = queue.Dequeue();
                    IReadOnlyList<EntityId> neighbors = world.Index.GetNeighborRegionIds(cur);
                    for (int i = 0; i < neighbors.Count; i++)
                    {
                        if (visited.Add(neighbors[i])) queue.Enqueue(neighbors[i]);
                    }
                }

                if (visited.Count == regionIds.Count) break;

                EntityId bestA = EntityId.None;
                EntityId bestB = EntityId.None;
                long bestDistSq = long.MaxValue;

                for (int i = 0; i < regionIds.Count; i++)
                {
                    EntityId u = regionIds[i];
                    if (!visited.Contains(u)) continue;
                    for (int j = 0; j < regionIds.Count; j++)
                    {
                        EntityId v = regionIds[j];
                        if (visited.Contains(v)) continue;
                        long dSq = SquaredDistance(world.Regions[u], world.Regions[v]);
                        if (dSq < bestDistSq)
                        {
                            bestDistSq = dSq;
                            bestA = u;
                            bestB = v;
                        }
                    }
                }

                if (!bestA.IsValid || !bestB.IsValid) break;
                RegionLinkRecord bridge = AddOrUpdateLink(world, bestA, bestB, RoadTier.Trail, isSeaRoute: false);
                world.Index.IndexRegionLink(bridge);
            }
        }

        private static RegionLinkRecord AddOrUpdateLink(
            WorldState world,
            EntityId a,
            EntityId b,
            RoadTier tier,
            bool isSeaRoute)
        {
            string key = RegionLinkRecord.BuildPairKey(a, b, out EntityId low, out EntityId high);
            if (world.RegionLinks.TryGetValue(key, out RegionLinkRecord existing))
            {
                if (tier > existing.RoadTier) existing.RoadTier = tier;
                return existing;
            }

            long distSq = SquaredDistance(world.Regions[low], world.Regions[high]);
            int dist = Math.Max(20, (int)Math.Round(Math.Sqrt(distSq), MidpointRounding.AwayFromZero));

            RegionLinkRecord link = new RegionLinkRecord
            {
                PairKey = key,
                RegionAId = low,
                RegionBId = high,
                Distance = dist,
                RoadTier = tier,
                IsSeaRoute = isSeaRoute
            };
            world.RegionLinks[key] = link;
            return link;
        }

        private static bool IsPrimaryVillage(WorldState world, EntityId villageId)
        {
            if (!world.Villages.TryGetValue(villageId, out VillageRecord v) || !v.CountryId.IsValid) return false;
            return world.Countries.TryGetValue(v.CountryId, out CountryRecord c) && c.PrimaryVillageId == villageId;
        }

        private static long SquaredDistance(RegionRecord a, RegionRecord b)
        {
            long dx = a.MapX - b.MapX;
            long dy = a.MapY - b.MapY;
            return (dx * dx) + (dy * dy);
        }

        private static ClimateType ResolveClimate(int mapY, TerrainType terrain, DeterministicRng rng)
        {
            if (terrain == TerrainType.Snowfield || mapY < 180) return ClimateType.Alpine;
            if (terrain == TerrainType.Desert) return ClimateType.Arid;
            if (terrain == TerrainType.Coast) return ClimateType.Coastal;
            if (terrain == TerrainType.Swamp || mapY > 780) return ClimateType.Subtropical;
            return rng.NextDouble() < 0.15 ? ClimateType.Arid : ClimateType.Temperate;
        }

        private static ResourceKind ResolveResource(TerrainType terrain, ClimateType climate, DeterministicRng rng)
        {
            switch (terrain)
            {
                case TerrainType.Forest: return ResourceKind.Timber;
                case TerrainType.Mountain: return rng.NextDouble() < 0.30 ? ResourceKind.ChakraCrystal : ResourceKind.Ore;
                case TerrainType.Swamp: return ResourceKind.Herbs;
                case TerrainType.Coast:
                case TerrainType.Town: return ResourceKind.TradeGoods;
                case TerrainType.Desert: return ResourceKind.Ore;
                case TerrainType.Snowfield: return climate == ClimateType.Alpine ? ResourceKind.ChakraCrystal : ResourceKind.Herbs;
                default: return rng.NextDouble() < 0.25 ? ResourceKind.Herbs : ResourceKind.Grain;
            }
        }

        private static int ClampInt(int value, int min, int max)
        {
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }
    }
}
