using System;
using System.Collections.Generic;
using Nindoryu.Application.Commands;
using Nindoryu.Application.Coordinators;
using Nindoryu.Application.Queries;
using Nindoryu.Core.Common;
using Nindoryu.Domain.World;
using UnityEngine;

namespace Nindoryu.Presentation.Greybox
{
    /// <summary>
    /// 2D 大地图零美术灰盒控制器：完全基于只读 WorldMapDto 绘制 5 国疆域、区域路网与 Dijkstra 最短路线，
    /// 并支持直接发起秘境探索命令。
    /// </summary>
    public sealed class UnityWorldMapGreyboxController
    {
        private enum MapColorMode
        {
            Country = 0,
            Security = 1,
            Terrain = 2,
            Richness = 3
        }

        private MapColorMode _colorMode = MapColorMode.Country;
        private EntityId _selectedRegionId = EntityId.None;
        private EntityId _routeStartId = EntityId.None;
        private EntityId _routeEndId = EntityId.None;
        private WorldRouteDto _activeRoute;
        private Vector2 _sideScroll;

        public void Draw(Rect area, GameSession session, GreyboxGuiStyles styles, Action<CommandResult> onCommandResult)
        {
            if (session == null || session.Queries == null) return;

            WorldMapDto map = session.Queries.GetWorldMap();
            if (map == null || map.Regions.Count == 0)
            {
                GUI.Label(area, "暂无大地图数据。", styles.LabelStyle);
                return;
            }

            if (!_selectedRegionId.IsValid)
            {
                _selectedRegionId = map.Regions[0].RegionId;
            }

            IReadOnlyList<RogueOrganizationDto> orgs = session.Queries.GetOrganizations();
            Dictionary<EntityId, RogueOrganizationDto> orgByRegion = new Dictionary<EntityId, RogueOrganizationDto>();
            for (int i = 0; i < orgs.Count; i++)
            {
                if (orgs[i].HideoutRegionId.IsValid && !orgByRegion.ContainsKey(orgs[i].HideoutRegionId))
                {
                    orgByRegion[orgs[i].HideoutRegionId] = orgs[i];
                }
            }

            Dictionary<EntityId, int> countryIndex = new Dictionary<EntityId, int>();
            for (int i = 0; i < map.Countries.Count; i++)
            {
                countryIndex[map.Countries[i].CountryId] = i;
            }

            Dictionary<EntityId, RegionMapNodeDto> regionById = new Dictionary<EntityId, RegionMapNodeDto>();
            HashSet<EntityId> hostRegions = new HashSet<EntityId>();
            for (int i = 0; i < map.Regions.Count; i++)
            {
                RegionMapNodeDto r = map.Regions[i];
                regionById[r.RegionId] = r;
            }
            for (int i = 0; i < map.Countries.Count; i++)
            {
                if (map.Countries[i].CapitalRegionId.IsValid)
                {
                    hostRegions.Add(map.Countries[i].CapitalRegionId);
                }
            }

            float mapWidth = Mathf.Max(320f, area.width - 290f);
            Rect mapRect = new Rect(area.x, area.y + 30f, mapWidth, area.height - 34f);
            Rect sideRect = new Rect(area.x + mapWidth + 10f, area.y, 280f, area.height);

            // 顶部模式条
            Rect toolbarRect = new Rect(area.x, area.y, mapWidth, 26f);
            GUILayout.BeginArea(toolbarRect);
            GUILayout.BeginHorizontal();
            DrawModeButton("国家疆域", MapColorMode.Country, styles);
            DrawModeButton("治安", MapColorMode.Security, styles);
            DrawModeButton("地形", MapColorMode.Terrain, styles);
            DrawModeButton("富饶度", MapColorMode.Richness, styles);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("清除路线", styles.SmallButtonStyle))
            {
                _routeStartId = EntityId.None;
                _routeEndId = EntityId.None;
                _activeRoute = null;
            }
            GUILayout.EndHorizontal();
            GUILayout.EndArea();

            // 地图底板
            styles.DrawSolidRect(mapRect, styles.BgInset);
            styles.DrawOutlineRect(mapRect, styles.Border, 1f);

            // 路线边集合
            HashSet<string> routeEdges = new HashSet<string>(StringComparer.Ordinal);
            HashSet<EntityId> routeNodes = new HashSet<EntityId>();
            if (_activeRoute != null && _activeRoute.IsReachable)
            {
                for (int i = 0; i < _activeRoute.RegionPath.Count; i++)
                {
                    routeNodes.Add(_activeRoute.RegionPath[i]);
                    if (i > 0)
                    {
                        EntityId a = _activeRoute.RegionPath[i - 1];
                        EntityId b = _activeRoute.RegionPath[i];
                        string key = a < b ? a + "|" + b : b + "|" + a;
                        routeEdges.Add(key);
                    }
                }
            }

            float pad = 22f;
            // 绘制连接边
            for (int i = 0; i < map.Links.Count; i++)
            {
                RegionLinkDto link = map.Links[i];
                if (!regionById.TryGetValue(link.RegionAId, out RegionMapNodeDto ra)) continue;
                if (!regionById.TryGetValue(link.RegionBId, out RegionMapNodeDto rb)) continue;

                Vector2 pa = ToScreenPos(mapRect, pad, ra.MapX, ra.MapY);
                Vector2 pb = ToScreenPos(mapRect, pad, rb.MapX, rb.MapY);
                string key = link.RegionAId < link.RegionBId
                    ? link.RegionAId + "|" + link.RegionBId
                    : link.RegionBId + "|" + link.RegionAId;

                if (routeEdges.Contains(key))
                {
                    styles.DrawLine(pa, pb, styles.AccentWarm, 3.2f);
                }
                else
                {
                    float width = link.RoadTier == RoadTier.Highway ? 1.8f : (link.RoadTier == RoadTier.PostRoad ? 1.3f : 0.8f);
                    Color col = link.RoadTier == RoadTier.Highway
                        ? new Color(0.28f, 0.56f, 0.96f, 0.55f)
                        : new Color(0.36f, 0.40f, 0.48f, 0.45f);
                    styles.DrawLine(pa, pb, col, width);
                }
            }

            // 绘制节点并检测点击
            Event ev = Event.current;
            bool clicked = ev != null && ev.type == EventType.MouseDown && ev.button == 0 && mapRect.Contains(ev.mousePosition);
            EntityId closestId = EntityId.None;
            float closestDist = 14f;

            for (int i = 0; i < map.Regions.Count; i++)
            {
                RegionMapNodeDto r = map.Regions[i];
                Vector2 p = ToScreenPos(mapRect, pad, r.MapX, r.MapY);
                if (clicked)
                {
                    float d = Vector2.Distance(p, ev.mousePosition);
                    if (d < closestDist)
                    {
                        closestDist = d;
                        closestId = r.RegionId;
                    }
                }

                bool isCapital = hostRegions.Contains(r.RegionId);
                bool hasOrg = orgByRegion.ContainsKey(r.RegionId);
                float radius = isCapital ? 6.5f : (hasOrg ? 5.5f : 3.8f);

                if (r.RegionId == _selectedRegionId || r.RegionId == _routeStartId || r.RegionId == _routeEndId || routeNodes.Contains(r.RegionId))
                {
                    Color ringCol = r.RegionId == _routeStartId ? styles.Good : (r.RegionId == _routeEndId ? styles.Bad : styles.AccentWarm);
                    styles.DrawSolidRect(new Rect(p.x - radius - 3f, p.y - radius - 3f, (radius + 3f) * 2f, (radius + 3f) * 2f), ringCol);
                }

                Color fill = ResolveRegionColor(r, countryIndex, styles);
                if (hasOrg && !isCapital) fill = styles.Bad;
                styles.DrawSolidRect(new Rect(p.x - radius, p.y - radius, radius * 2f, radius * 2f), fill);

                if (isCapital || r.RegionId == _selectedRegionId)
                {
                    GUI.Label(new Rect(p.x - 42f, p.y - radius - 16f, 84f, 16f), r.Name, styles.MutedStyle);
                }
            }

            if (clicked && closestId.IsValid)
            {
                _selectedRegionId = closestId;
                ev.Use();
            }

            // 右侧详情面板
            GUILayout.BeginArea(sideRect, styles.CardStyle);
            _sideScroll = GUILayout.BeginScrollView(_sideScroll);
            GUILayout.Label("区域情报", styles.SubHeaderStyle);

            if (regionById.TryGetValue(_selectedRegionId, out RegionMapNodeDto sel))
            {
                GUILayout.Label(sel.Name + "  (" + sel.RegionId + ")", styles.HeaderStyle);
                GUILayout.Label("国家: " + sel.CountryName, styles.LabelStyle);
                GUILayout.Label("归属忍村: " + sel.OwnerVillageName, styles.LabelStyle);
                GUILayout.Label("地形 / 气候: " + sel.Terrain + " / " + sel.Climate.ToDisplayName(), styles.LabelStyle);
                GUILayout.Label("资源: " + sel.PrimaryResource.ToDisplayName() + " (富饶 " + sel.ResourceRichness + ")", styles.LabelStyle);
                GUILayout.Label("治安: " + sel.Security + "  战略: " + sel.StrategicValue + "  交通: " + sel.TrafficQuality, styles.LabelStyle);
                GUILayout.Label("平民人口: " + sel.CivilianPopulation.ToString("N0"), styles.LabelStyle);

                if (orgByRegion.TryGetValue(sel.RegionId, out RogueOrganizationDto hideoutOrg))
                {
                    GUILayout.Space(4);
                    GUILayout.Label("据点组织: " + hideoutOrg.Name + " (恶名 " + hideoutOrg.Notoriety + " / 成员 " + hideoutOrg.MemberCount + ")", styles.LabelStyle);
                }

                GUILayout.Space(6);
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("设为起点", styles.ButtonStyle))
                {
                    _routeStartId = sel.RegionId;
                    RecalculateRoute(session);
                }
                if (GUILayout.Button("设为终点", styles.ButtonStyle))
                {
                    _routeEndId = sel.RegionId;
                    RecalculateRoute(session);
                }
                GUILayout.EndHorizontal();

                GUILayout.Space(4);
                PlayerDashboardDto player = session.Queries.GetPlayerDashboard();
                if (player != null && player.ControlledCharacterId.IsValid)
                {
                    if (GUILayout.Button("探索此地秘境", styles.ActiveButtonStyle))
                    {
                        CommandResult res = session.ExecuteCommand(new ExploreSecretRealmCommand(player.ControlledCharacterId, sel.RegionId));
                        onCommandResult?.Invoke(res);
                    }
                }
            }

            if (_activeRoute != null && _activeRoute.IsReachable)
            {
                GUILayout.Space(8);
                GUILayout.Label("Dijkstra 最短路线", styles.SubHeaderStyle);
                GUILayout.Label("节点数: " + _activeRoute.RegionPath.Count + "  预计: " + _activeRoute.EstimatedTravelDays + " 日" +
                    (_activeRoute.CrossesNationalBorder ? " (跨国)" : string.Empty), styles.LabelStyle);
            }

            GUILayout.Space(8);
            GUILayout.Label("国家总览 (" + map.Countries.Count + ")", styles.SubHeaderStyle);
            for (int i = 0; i < map.Countries.Count; i++)
            {
                CountrySummaryDto c = map.Countries[i];
                GUILayout.Label(c.Name + " · " + c.RegionCount + "域 · 军力 " + c.MilitaryPower + " · 库 " + c.Treasury, styles.MutedStyle);
            }

            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        private void DrawModeButton(string label, MapColorMode mode, GreyboxGuiStyles styles)
        {
            GUIStyle st = _colorMode == mode ? styles.ActiveButtonStyle : styles.SmallButtonStyle;
            if (GUILayout.Button(label, st))
            {
                _colorMode = mode;
            }
        }

        private void RecalculateRoute(GameSession session)
        {
            if (_routeStartId.IsValid && _routeEndId.IsValid && _routeStartId != _routeEndId)
            {
                _activeRoute = session.Queries.FindRegionRoute(_routeStartId, _routeEndId);
            }
            else
            {
                _activeRoute = null;
            }
        }

        private static Vector2 ToScreenPos(Rect rect, float pad, int mapX, int mapY)
        {
            float tx = Mathf.Clamp01((mapX - 30f) / 940f);
            float ty = Mathf.Clamp01((mapY - 30f) / 940f);
            return new Vector2(
                rect.x + pad + (tx * (rect.width - pad * 2f)),
                rect.y + pad + (ty * (rect.height - pad * 2f)));
        }

        private Color ResolveRegionColor(RegionMapNodeDto r, Dictionary<EntityId, int> countryIndex, GreyboxGuiStyles styles)
        {
            switch (_colorMode)
            {
                case MapColorMode.Security:
                    return r.Security >= 80 ? styles.Good : (r.Security >= 70 ? styles.AccentWarm : styles.Bad);
                case MapColorMode.Richness:
                    return r.ResourceRichness >= 75 ? styles.Good : (r.ResourceRichness >= 50 ? styles.Accent : styles.TextMuted);
                case MapColorMode.Terrain:
                    if (r.Terrain == TerrainType.Town) return styles.AccentWarm;
                    if (r.Terrain == TerrainType.Forest || r.Terrain == TerrainType.Plain) return styles.Good;
                    if (r.Terrain == TerrainType.River || r.Terrain == TerrainType.Lake || r.Terrain == TerrainType.Coast) return styles.Accent;
                    return styles.TextMuted;
                case MapColorMode.Country:
                default:
                    int idx = countryIndex.TryGetValue(r.CountryId, out int ci) ? ci : 0;
                    return styles.CountryColors[idx % styles.CountryColors.Length];
            }
        }
    }
}
