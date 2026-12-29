using System;
using System.Collections.Generic;
using Nindoryu.Application.Commands;
using Nindoryu.Application.Coordinators;
using Nindoryu.Application.Queries;
using Nindoryu.Core.Common;
using Nindoryu.Domain.World;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Nindoryu.Presentation.UI
{
    /// <summary>
    /// 转发 RawImage 点击事件到 ProceduralWorldMapView 的轻量组件。
    /// </summary>
    public sealed class MapPointerRelay : MonoBehaviour, IPointerClickHandler
    {
        public Action<PointerEventData> Clicked;

        public void OnPointerClick(PointerEventData eventData)
        {
            Clicked?.Invoke(eventData);
        }
    }

    /// <summary>
    /// 程序化和风 Voronoi 忍界大地图视图（1024×640 Texture2D）。
    /// 支持 5 国疆域着色、国界线描边、212 条道路分级、悬赏组织据点、Dijkstra 金色高亮路线与秘境探索命令。
    /// 仅读取 WorldQueryService 只读 DTO，所有状态变更经 GameSession.ExecuteCommand 提交。
    /// </summary>
    public sealed class ProceduralWorldMapView : MonoBehaviour
    {
        private enum MapColorMode
        {
            Country = 0,
            Security = 1,
            Terrain = 2,
            Richness = 3
        }

        private const int TexWidth = 1024;
        private const int TexHeight = 640;
        private const float MapPadX = 44f;
        private const float MapPadY = 44f;

        private WafuUiFactory _ui;
        private GameSession _session;
        private Action<CommandResult> _onCommandResult;

        private Texture2D _mapTexture;
        private Color32[] _pixels;
        private RawImage _mapImage;
        private RectTransform _labelOverlay;
        private RectTransform _intelContent;
        private RectTransform _toolbarModeRow;
        private Texture2D _parchmentTex;

        private MapColorMode _colorMode = MapColorMode.Country;
        private EntityId _selectedRegionId = EntityId.None;
        private EntityId _routeStartId = EntityId.None;
        private EntityId _routeEndId = EntityId.None;
        private WorldRouteDto _activeRoute;
        private WorldMapDto _cachedMap;

        public void Initialize(WafuUiFactory ui, GameSession session, Action<CommandResult> onCommandResult, Texture2D parchmentTex = null)
        {
            _ui = ui;
            _session = session;
            _onCommandResult = onCommandResult;
            _parchmentTex = parchmentTex;

            if (_mapTexture == null)
            {
                _mapTexture = new Texture2D(TexWidth, TexHeight, TextureFormat.RGBA32, false);
                _mapTexture.hideFlags = HideFlags.HideAndDontSave;
                _mapTexture.filterMode = FilterMode.Bilinear;
                _mapTexture.wrapMode = TextureWrapMode.Clamp;
                _pixels = new Color32[TexWidth * TexHeight];
            }

            BuildLayout();
            RefreshView();
        }

        public void RebindSession(GameSession session)
        {
            _session = session;
            _selectedRegionId = EntityId.None;
            _routeStartId = EntityId.None;
            _routeEndId = EntityId.None;
            _activeRoute = null;
            RefreshView();
        }

        private void OnDestroy()
        {
            if (_mapTexture != null)
            {
                Destroy(_mapTexture);
                _mapTexture = null;
            }
        }

        private void BuildLayout()
        {
            WafuUiFactory.ClearChildren(transform);
            HorizontalLayoutGroup rootLayout = _ui.AddHorizontalLayout(gameObject, 14f, new RectOffset(0, 0, 0, 0), TextAnchor.UpperLeft, false, true);
            rootLayout.childForceExpandHeight = true;

            // 左侧：工具栏 + Voronoi 地图主体
            RectTransform leftCol = _ui.CreateContainer(transform, "MapLeftCol");
            WafuUiFactory.SetLayout(leftCol.gameObject, flexW: 1f, flexH: 1f);
            VerticalLayoutGroup leftVlg = _ui.AddVerticalLayout(leftCol.gameObject, 10f, null, TextAnchor.UpperLeft, true, false);
            leftVlg.childForceExpandHeight = false;

            // 模式工具栏
            Image toolbar = _ui.CreatePanel(leftCol, "MapToolbar", WafuPalette.BgCard, _ui.RoundedCardSprite, true, false);
            WafuUiFactory.SetLayout(toolbar.gameObject, minH: 48f, prefH: 48f);
            _toolbarModeRow = toolbar.rectTransform;
            _ui.AddHorizontalLayout(toolbar.gameObject, 8f, new RectOffset(12, 12, 7, 7), TextAnchor.MiddleLeft, false, false);

            // 地图卡片容器
            Image mapCard = _ui.CreatePanel(leftCol, "MapCard", WafuPalette.BgInset, _ui.RoundedCardSprite, true, false);
            WafuUiFactory.SetLayout(mapCard.gameObject, flexW: 1f, flexH: 1f, minH: 420f);
            Image mapBorder = _ui.CreatePanel(mapCard.transform, "Border", WafuPalette.Hairline, _ui.RoundedBorderSprite, true, false);
            WafuUiFactory.StretchFill(mapBorder.rectTransform);
            WafuUiFactory.IgnoreLayout(mapBorder.gameObject);

            // 保持地图纵横比的内部容器
            RectTransform mapAspectHolder = _ui.CreateContainer(mapCard.transform, "MapAspect");
            WafuUiFactory.StretchFill(mapAspectHolder, 4f, 4f, 4f, 4f);
            AspectRatioFitter arf = mapAspectHolder.gameObject.AddComponent<AspectRatioFitter>();
            arf.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            arf.aspectRatio = (float)TexWidth / TexHeight;

            GameObject rawGo = new GameObject("VoronoiRawImage", typeof(RectTransform), typeof(RawImage), typeof(MapPointerRelay));
            rawGo.transform.SetParent(mapAspectHolder, false);
            _mapImage = rawGo.GetComponent<RawImage>();
            _mapImage.texture = _mapTexture;
            _mapImage.raycastTarget = true;
            WafuUiFactory.StretchFill(_mapImage.rectTransform);
            rawGo.GetComponent<MapPointerRelay>().Clicked = OnMapClicked;

            _labelOverlay = _ui.CreateContainer(mapAspectHolder, "LabelOverlay");
            WafuUiFactory.StretchFill(_labelOverlay);

            // 图例栏
            Image legend = _ui.CreatePanel(leftCol, "MapLegend", WafuPalette.BgCard, _ui.RoundedCardSprite, true, false);
            WafuUiFactory.SetLayout(legend.gameObject, minH: 36f, prefH: 36f);
            _ui.AddHorizontalLayout(legend.gameObject, 18f, new RectOffset(14, 14, 4, 4), TextAnchor.MiddleLeft, false, false);
            CreateLegendItem(legend.transform, "★ 忍村/国都", WafuPalette.AccentGold);
            CreateLegendItem(legend.transform, "◆ 叛忍组织据点", WafuPalette.BadCrimson);
            CreateLegendItem(legend.transform, "━ 官道/干线", WafuPalette.ChakraBlue);
            CreateLegendItem(legend.transform, "━ Dijkstra 最短路线", WafuPalette.Hex("#F5C76B"));
            CreateLegendItem(legend.transform, "点击节点查看情报与规划路线", WafuPalette.TextMuted);

            // 右侧：情报与行动抽屉
            Image sideFrame = _ui.CreatePanel(transform, "MapIntelDrawer", WafuPalette.BgSecondary, _ui.RoundedCardSprite, true, false);
            WafuUiFactory.SetLayout(sideFrame.gameObject, minW: 340f, prefW: 340f, flexH: 1f);
            Image sideBorder = _ui.CreatePanel(sideFrame.transform, "Border", WafuPalette.Hairline, _ui.RoundedBorderSprite, true, false);
            WafuUiFactory.StretchFill(sideBorder.rectTransform);
            WafuUiFactory.IgnoreLayout(sideBorder.gameObject);

            ScrollRect intelScroll = _ui.CreateScrollView(sideFrame.transform, "IntelScroll", spacing: 10f, padding: 12);
            WafuUiFactory.StretchFill(intelScroll.GetComponent<RectTransform>());
            _intelContent = intelScroll.content;
        }

        private void CreateLegendItem(Transform parent, string text, Color dotColor)
        {
            RectTransform item = _ui.CreateContainer(parent, "Leg_" + text);
            _ui.AddHorizontalLayout(item.gameObject, 6f, null, TextAnchor.MiddleLeft, false, false);
            Image dot = _ui.CreatePanel(item, "Dot", dotColor, _ui.CircleSprite, false, false);
            WafuUiFactory.SetLayout(dot.gameObject, minW: 10f, prefW: 10f, minH: 10f, prefH: 10f);
            _ui.CreateText(item, "Txt", text, 12, WafuPalette.TextSecondary, FontStyle.Normal, TextAnchor.MiddleLeft, false);
        }

        public void RefreshView()
        {
            if (_ui == null || _session == null || _session.Queries == null) return;

            RebuildToolbar();

            WorldMapDto map = _session.Queries.GetWorldMap();
            _cachedMap = map;
            if (map == null || map.Regions.Count == 0)
            {
                WafuUiFactory.ClearChildren(_intelContent);
                _ui.CreateText(_intelContent, "Empty", "暂无大地图数据。", 14, WafuPalette.TextMuted);
                return;
            }

            if (!_selectedRegionId.IsValid)
            {
                _selectedRegionId = map.Regions[0].RegionId;
            }

            IReadOnlyList<RogueOrganizationDto> orgs = _session.Queries.GetOrganizations();
            Dictionary<EntityId, RogueOrganizationDto> orgByRegion = new Dictionary<EntityId, RogueOrganizationDto>();
            for (int i = 0; i < orgs.Count; i++)
            {
                if (orgs[i].HideoutRegionId.IsValid && !orgByRegion.ContainsKey(orgs[i].HideoutRegionId))
                {
                    orgByRegion[orgs[i].HideoutRegionId] = orgs[i];
                }
            }

            Dictionary<EntityId, int> countryIndex = new Dictionary<EntityId, int>();
            HashSet<EntityId> capitalRegions = new HashSet<EntityId>();
            for (int i = 0; i < map.Countries.Count; i++)
            {
                countryIndex[map.Countries[i].CountryId] = i;
                if (map.Countries[i].CapitalRegionId.IsValid)
                {
                    capitalRegions.Add(map.Countries[i].CapitalRegionId);
                }
            }

            Dictionary<EntityId, RegionMapNodeDto> regionById = new Dictionary<EntityId, RegionMapNodeDto>();
            for (int i = 0; i < map.Regions.Count; i++)
            {
                regionById[map.Regions[i].RegionId] = map.Regions[i];
            }

            BakeVoronoiMapTexture(map, countryIndex, regionById, capitalRegions, orgByRegion);
            RebuildLabelOverlay(map, capitalRegions, orgByRegion);
            RebuildIntelDrawer(map, countryIndex, regionById, orgByRegion);
        }

        private void RebuildToolbar()
        {
            WafuUiFactory.ClearChildren(_toolbarModeRow);
            _ui.CreateText(_toolbarModeRow, "ModeLbl", "着色图层:", 13, WafuPalette.TextMuted, FontStyle.Bold, TextAnchor.MiddleLeft, false);
            CreateModeButton("国家疆域", MapColorMode.Country);
            CreateModeButton("治安分布", MapColorMode.Security);
            CreateModeButton("地形地貌", MapColorMode.Terrain);
            CreateModeButton("资源富饶", MapColorMode.Richness);

            RectTransform spacer = _ui.CreateContainer(_toolbarModeRow, "Spacer");
            WafuUiFactory.SetLayout(spacer.gameObject, flexW: 1f);

            if (_activeRoute != null && _activeRoute.IsReachable)
            {
                _ui.CreateBadge(_toolbarModeRow,
                    "路线 " + _activeRoute.RegionPath.Count + "域 · " + _activeRoute.EstimatedTravelDays + "日",
                    WafuPalette.AccentGoldDim, WafuPalette.AccentGold, 12);
            }

            _ui.CreateButton(_toolbarModeRow, "ClearRoute", "清除路线", WafuPalette.BgCardElevated, WafuPalette.TextSecondary, () =>
            {
                _routeStartId = EntityId.None;
                _routeEndId = EntityId.None;
                _activeRoute = null;
                RefreshView();
            }, 13, 30f, 92f, WafuPalette.BorderSubtle);
        }

        private void CreateModeButton(string label, MapColorMode mode)
        {
            bool active = _colorMode == mode;
            _ui.CreateButton(
                _toolbarModeRow,
                "Mode_" + mode,
                label,
                active ? WafuPalette.AccentVermilion : WafuPalette.BgCardElevated,
                active ? WafuPalette.TextPrimary : WafuPalette.TextSecondary,
                () =>
                {
                    _colorMode = mode;
                    RefreshView();
                },
                13,
                30f,
                88f,
                active ? WafuPalette.BorderGold : WafuPalette.BorderSubtle,
                pill: true);
        }

        private void BakeVoronoiMapTexture(
            WorldMapDto map,
            Dictionary<EntityId, int> countryIndex,
            Dictionary<EntityId, RegionMapNodeDto> regionById,
            HashSet<EntityId> capitalRegions,
            Dictionary<EntityId, RogueOrganizationDto> orgByRegion)
        {
            int count = map.Regions.Count;
            float[] rx = new float[count];
            float[] ry = new float[count];
            int[] rcIdx = new int[count];
            Color[] rColors = new Color[count];

            for (int i = 0; i < count; i++)
            {
                RegionMapNodeDto r = map.Regions[i];
                Vector2 p = ToTexCoord(r.MapX, r.MapY);
                rx[i] = p.x;
                ry[i] = p.y;
                rcIdx[i] = countryIndex.TryGetValue(r.CountryId, out int ci) ? ci : 0;
                rColors[i] = ResolveRegionColor(r, rcIdx[i]);
            }

            // 1. Voronoi 2x2 快速采样填充 + 国家边界暗墨描边
            int halfW = TexWidth / 2;
            int halfH = TexHeight / 2;
            int[] nearest = new int[halfW * halfH];
            for (int by = 0; by < halfH; by++)
            {
                float py = by * 2f + 1f;
                for (int bx = 0; bx < halfW; bx++)
                {
                    float px = bx * 2f + 1f;
                    int bestIdx = 0;
                    float bestDistSq = float.MaxValue;
                    for (int i = 0; i < count; i++)
                    {
                        float dx = px - rx[i];
                        float dy = py - ry[i];
                        float dSq = dx * dx + dy * dy;
                        if (dSq < bestDistSq)
                        {
                            bestDistSq = dSq;
                            bestIdx = i;
                        }
                    }
                    nearest[by * halfW + bx] = bestIdx;
                }
            }

            Color oceanBase = new Color(0.055f, 0.075f, 0.115f, 1f);
            Color countryBorderCol = new Color(0.04f, 0.05f, 0.07f, 1f);
            Color subBorderCol = new Color(0.18f, 0.22f, 0.30f, 1f);

            for (int by = 0; by < halfH; by++)
            {
                for (int bx = 0; bx < halfW; bx++)
                {
                    int idx = nearest[by * halfW + bx];
                    int myCountry = rcIdx[idx];
                    bool isCountryBorder = false;
                    bool isSubBorder = false;

                    if (bx + 1 < halfW)
                    {
                        int nIdx = nearest[by * halfW + bx + 1];
                        if (rcIdx[nIdx] != myCountry) isCountryBorder = true;
                        else if (nIdx != idx) isSubBorder = true;
                    }
                    if (by + 1 < halfH)
                    {
                        int nIdx = nearest[(by + 1) * halfW + bx];
                        if (rcIdx[nIdx] != myCountry) isCountryBorder = true;
                        else if (nIdx != idx) isSubBorder = true;
                    }

                    // 宣纸暗墨肌理 + 水墨波纹（若挂载了真实羊皮纸纹理则优先融合）
                    Color tint = Color.Lerp(oceanBase, rColors[idx], 0.34f);
                    float grain;
                    if (_parchmentTex != null)
                    {
                        Color pc = _parchmentTex.GetPixelBilinear((bx * 2f) / TexWidth, (by * 2f) / TexHeight);
                        grain = (pc.r - 0.12f) * 0.25f;
                    }
                    else
                    {
                        float fbm = Mathf.Sin(bx * 0.045f + by * 0.025f) * 0.5f + Mathf.Cos(bx * 0.018f - by * 0.052f) * 0.5f;
                        float speck = (((bx * 37 + by * 17) & 15) / 15f - 0.5f) * 0.03f;
                        grain = fbm * 0.024f + speck;
                    }
                    tint.r = Mathf.Clamp01(tint.r + grain);
                    tint.g = Mathf.Clamp01(tint.g + grain * 0.92f);
                    tint.b = Mathf.Clamp01(tint.b + grain * 0.80f);

                    if (isCountryBorder)
                    {
                        tint = Color.Lerp(countryBorderCol, WafuPalette.BorderGold, 0.28f);
                    }
                    else if (isSubBorder)
                    {
                        tint = Color.Lerp(tint, subBorderCol, 0.45f);
                    }

                    // 外缘墨色暗角
                    float ex = (bx * 2f) / TexWidth - 0.5f;
                    float ey = (by * 2f) / TexHeight - 0.5f;
                    float vig = Mathf.Clamp01(1f - (ex * ex + ey * ey) * 0.9f);
                    tint = Color.Lerp(oceanBase * 0.65f, tint, Mathf.Lerp(0.45f, 1f, vig));

                    Color32 c32 = tint;
                    int px0 = bx * 2;
                    int py0 = by * 2;
                    _pixels[py0 * TexWidth + px0] = c32;
                    _pixels[py0 * TexWidth + px0 + 1] = c32;
                    _pixels[(py0 + 1) * TexWidth + px0] = c32;
                    _pixels[(py0 + 1) * TexWidth + px0 + 1] = c32;
                }
            }

            // 2. 收集 Dijkstra 最短路径边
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
                        routeEdges.Add(a < b ? a + "|" + b : b + "|" + a);
                    }
                }
            }

            // 3. 先画普通道路，再叠加高亮路线
            for (int i = 0; i < map.Links.Count; i++)
            {
                RegionLinkDto link = map.Links[i];
                if (!regionById.TryGetValue(link.RegionAId, out RegionMapNodeDto ra)) continue;
                if (!regionById.TryGetValue(link.RegionBId, out RegionMapNodeDto rb)) continue;
                string key = link.RegionAId < link.RegionBId ? link.RegionAId + "|" + link.RegionBId : link.RegionBId + "|" + link.RegionAId;
                if (routeEdges.Contains(key)) continue;

                Vector2 pa = ToTexCoord(ra.MapX, ra.MapY);
                Vector2 pb = ToTexCoord(rb.MapX, rb.MapY);
                float width = link.RoadTier == RoadTier.Highway ? 2.2f : (link.RoadTier == RoadTier.PostRoad ? 1.4f : 0.9f);
                Color col = link.RoadTier == RoadTier.Highway
                    ? new Color(0.45f, 0.72f, 0.98f)
                    : (link.RoadTier == RoadTier.PostRoad ? new Color(0.62f, 0.68f, 0.78f) : new Color(0.32f, 0.36f, 0.44f));
                float alpha = link.RoadTier == RoadTier.Highway ? 0.68f : (link.RoadTier == RoadTier.PostRoad ? 0.40f : 0.25f);
                DrawLine(pa.x, pa.y, pb.x, pb.y, col, width, alpha);
            }

            if (_activeRoute != null && _activeRoute.IsReachable)
            {
                Color routeGlow = WafuPalette.Hex("#F5C76B");
                for (int i = 1; i < _activeRoute.RegionPath.Count; i++)
                {
                    if (!regionById.TryGetValue(_activeRoute.RegionPath[i - 1], out RegionMapNodeDto ra)) continue;
                    if (!regionById.TryGetValue(_activeRoute.RegionPath[i], out RegionMapNodeDto rb)) continue;
                    Vector2 pa = ToTexCoord(ra.MapX, ra.MapY);
                    Vector2 pb = ToTexCoord(rb.MapX, rb.MapY);
                    DrawLine(pa.x, pa.y, pb.x, pb.y, routeGlow, 8f, 0.26f);
                    DrawLine(pa.x, pa.y, pb.x, pb.y, routeGlow, 3.4f, 0.96f);
                }
            }

            // 4. 绘制区域节点、国都徽章、叛忍据点与选中光环
            for (int i = 0; i < count; i++)
            {
                RegionMapNodeDto r = map.Regions[i];
                float px = rx[i];
                float py = ry[i];
                bool isCapital = capitalRegions.Contains(r.RegionId);
                bool hasOrg = orgByRegion.ContainsKey(r.RegionId);
                bool isSelected = r.RegionId == _selectedRegionId;
                bool isStart = r.RegionId == _routeStartId;
                bool isEnd = r.RegionId == _routeEndId;
                bool inRoute = routeNodes.Contains(r.RegionId);

                float rad = isCapital ? 9f : (hasOrg ? 7.5f : 4.8f);

                if (isSelected || isStart || isEnd || inRoute)
                {
                    Color ringCol = isStart ? WafuPalette.GoodJade : (isEnd ? WafuPalette.BadCrimson : WafuPalette.Hex("#F5C76B"));
                    DrawCircle(px, py, rad + 6f, ringCol, 0.35f);
                    DrawRing(px, py, rad + 4f, 2f, ringCol, 0.95f);
                }

                if (isCapital)
                {
                    DrawCircle(px, py, rad + 1.8f, new Color(0.06f, 0.08f, 0.12f), 0.95f);
                    DrawCircle(px, py, rad, WafuPalette.AccentGold, 1f);
                    DrawCircle(px, py, rad - 3.2f, rColors[i], 1f);
                    DrawCircle(px, py, 2.5f, Color.white, 0.92f);
                }
                else if (hasOrg)
                {
                    DrawCircle(px, py, rad + 1.5f, new Color(0.08f, 0.04f, 0.04f), 0.95f);
                    DrawCircle(px, py, rad, WafuPalette.BadCrimson, 1f);
                    DrawCircle(px, py, 2.6f, WafuPalette.AccentGold, 0.9f);
                }
                else
                {
                    DrawCircle(px, py, rad + 1.2f, new Color(0.05f, 0.07f, 0.10f), 0.85f);
                    DrawCircle(px, py, rad, Color.Lerp(rColors[i], Color.white, 0.25f), 0.95f);
                }
            }

            _mapTexture.SetPixels32(_pixels);
            _mapTexture.Apply(false, false);
        }

        private void RebuildLabelOverlay(
            WorldMapDto map,
            HashSet<EntityId> capitalRegions,
            Dictionary<EntityId, RogueOrganizationDto> orgByRegion)
        {
            WafuUiFactory.ClearChildren(_labelOverlay);

            for (int i = 0; i < map.Regions.Count; i++)
            {
                RegionMapNodeDto r = map.Regions[i];
                bool isCapital = capitalRegions.Contains(r.RegionId);
                bool isSelected = r.RegionId == _selectedRegionId;
                bool hasOrg = orgByRegion.ContainsKey(r.RegionId);
                if (!isCapital && !isSelected && !hasOrg) continue;

                Vector2 texPos = ToTexCoord(r.MapX, r.MapY);
                float nx = texPos.x / TexWidth;
                float ny = texPos.y / TexHeight;

                string caption = isCapital ? "★ " + r.Name : (hasOrg ? "◆ " + r.Name : r.Name);
                Color textCol = isSelected ? WafuPalette.AccentGold : (hasOrg ? WafuPalette.Hex("#FF9E98") : WafuPalette.TextPrimary);

                Image pill = _ui.CreatePanel(_labelOverlay, "Lbl_" + r.RegionId, new Color(0.05f, 0.07f, 0.11f, isSelected ? 0.90f : 0.72f), _ui.RoundedPillSprite, true, false);
                RectTransform rt = pill.rectTransform;
                rt.anchorMin = new Vector2(nx, ny);
                rt.anchorMax = new Vector2(nx, ny);
                rt.pivot = new Vector2(0.5f, 0f);
                rt.anchoredPosition = new Vector2(0f, isCapital ? 13f : 10f);
                rt.sizeDelta = new Vector2(Mathf.Max(68f, caption.Length * 13f + 16f), 20f);

                Text t = _ui.CreateText(pill.transform, "Txt", caption, isSelected ? 12 : 11, textCol, isCapital || isSelected ? FontStyle.Bold : FontStyle.Normal, TextAnchor.MiddleCenter, false);
                WafuUiFactory.StretchFill(t.rectTransform, 4f, 0f, 4f, 0f);
            }
        }

        private void RebuildIntelDrawer(
            WorldMapDto map,
            Dictionary<EntityId, int> countryIndex,
            Dictionary<EntityId, RegionMapNodeDto> regionById,
            Dictionary<EntityId, RogueOrganizationDto> orgByRegion)
        {
            WafuUiFactory.ClearChildren(_intelContent);

            if (regionById.TryGetValue(_selectedRegionId, out RegionMapNodeDto sel))
            {
                int ci = countryIndex.TryGetValue(sel.CountryId, out int idx) ? idx : 0;
                Color countryCol = WafuPalette.CountryColors[ci % WafuPalette.CountryColors.Length];

                RectTransform card = _ui.CreateCard(_intelContent, "SelectedRegionCard", WafuPalette.BgCardElevated, WafuPalette.BorderGold, padding: 14, spacing: 8f);
                _ui.CreateSectionTitle(card, sel.Name, sel.RegionId.ToString(), countryCol);

                RectTransform badges = _ui.CreateContainer(card, "Badges");
                _ui.AddHorizontalLayout(badges.gameObject, 6f, null, TextAnchor.MiddleLeft, false, false);
                _ui.CreateBadge(badges, sel.CountryName, WafuPalette.WithAlpha(countryCol, 0.25f), WafuPalette.TextPrimary, 11);
                _ui.CreateBadge(badges, WafuDisplayLocalization.Terrain(sel.Terrain), WafuPalette.BgInset, WafuPalette.TextSecondary, 11);
                _ui.CreateBadge(badges, sel.Climate.ToDisplayName(), WafuPalette.BgInset, WafuPalette.TextSecondary, 11);

                _ui.CreateText(card, "Owner", "归属忍村: <color=#F2EFE9>" + sel.OwnerVillageName + "</color>", 13, WafuPalette.TextMuted);
                _ui.CreateText(card, "Res", "主要资源: <color=#E0B366>" + sel.PrimaryResource.ToDisplayName() + "</color>  ·  平民 " + sel.CivilianPopulation.ToString("N0"), 13, WafuPalette.TextMuted);

                _ui.CreateProgressBar(card, "治安度", sel.Security / 100f, sel.Security.ToString(), sel.Security >= 75 ? WafuPalette.GoodJade : WafuPalette.WarnAmber, 7f, 12);
                _ui.CreateProgressBar(card, "资源富饶", sel.ResourceRichness / 100f, sel.ResourceRichness.ToString(), WafuPalette.AccentGold, 7f, 12);
                _ui.CreateProgressBar(card, "战略与交通", (sel.StrategicValue + sel.TrafficQuality) / 200f, sel.StrategicValue + "/" + sel.TrafficQuality, WafuPalette.ChakraBlue, 7f, 12);

                if (orgByRegion.TryGetValue(sel.RegionId, out RogueOrganizationDto hideout))
                {
                    RectTransform orgAlert = _ui.CreateCard(card, "OrgAlert", WafuPalette.BadCrimsonDim, WafuPalette.BorderVermilion, padding: 8, spacing: 2f);
                    _ui.CreateText(orgAlert, "OrgName", "◆ 叛忍据点: " + hideout.Name, 12, WafuPalette.Hex("#FFACA6"), FontStyle.Bold);
                    _ui.CreateText(orgAlert, "OrgInfo", "恶名 " + hideout.Notoriety + "  ·  成员 " + hideout.MemberCount, 11, WafuPalette.TextSecondary);
                }

                RectTransform routeBtnRow = _ui.CreateContainer(card, "RouteBtns");
                _ui.AddHorizontalLayout(routeBtnRow.gameObject, 8f, null, TextAnchor.MiddleCenter, true, false);
                _ui.CreateButton(routeBtnRow, "SetStart", "设为起点", WafuPalette.BgCard, WafuPalette.GoodJade, () =>
                {
                    _routeStartId = sel.RegionId;
                    RecalculateRoute();
                    RefreshView();
                }, 13, 32f, -1f, WafuPalette.GoodJade);
                _ui.CreateButton(routeBtnRow, "SetEnd", "设为终点", WafuPalette.BgCard, WafuPalette.BadCrimson, () =>
                {
                    _routeEndId = sel.RegionId;
                    RecalculateRoute();
                    RefreshView();
                }, 13, 32f, -1f, WafuPalette.BadCrimson);

                PlayerDashboardDto player = _session.Queries.GetPlayerDashboard();
                if (player != null && player.ControlledCharacterId.IsValid)
                {
                    _ui.CreateButton(card, "ExploreBtn", "探索此地秘境", WafuPalette.AccentVermilion, WafuPalette.TextPrimary, () =>
                    {
                        CommandResult res = _session.ExecuteCommand(new ExploreSecretRealmCommand(player.ControlledCharacterId, sel.RegionId));
                        _onCommandResult?.Invoke(res);
                        RefreshView();
                    }, 13, 36f, -1f, WafuPalette.BorderGold);
                }
            }

            if (_activeRoute != null && _activeRoute.IsReachable)
            {
                RectTransform routeCard = _ui.CreateCard(_intelContent, "RouteCard", WafuPalette.BgCardElevated, WafuPalette.BorderGold, padding: 12, spacing: 4f);
                _ui.CreateSectionTitle(routeCard, "Dijkstra 最短路线", _activeRoute.CrossesNationalBorder ? "跨国通行" : "本国内陆", WafuPalette.AccentGold);
                _ui.CreateText(routeCard, "RouteStats", "途径节点: " + _activeRoute.RegionPath.Count + " 域   ·   预计耗时: " + _activeRoute.EstimatedTravelDays + " 游戏日", 13, WafuPalette.TextSecondary);
            }

            RectTransform countryCard = _ui.CreateCard(_intelContent, "CountryOverview", WafuPalette.BgCard, WafuPalette.BorderSubtle, padding: 12, spacing: 6f);
            _ui.CreateSectionTitle(countryCard, "五大忍国总览", map.Countries.Count + " 国", WafuPalette.ChakraBlue);
            for (int i = 0; i < map.Countries.Count; i++)
            {
                CountrySummaryDto c = map.Countries[i];
                Color col = WafuPalette.CountryColors[i % WafuPalette.CountryColors.Length];
                RectTransform row = _ui.CreateContainer(countryCard, "C_" + c.CountryId);
                _ui.AddHorizontalLayout(row.gameObject, 8f, null, TextAnchor.MiddleLeft, false, false);
                WafuUiFactory.SetLayout(row.gameObject, minH: 24f, prefH: 24f);
                Image dot = _ui.CreatePanel(row, "Dot", col, _ui.CircleSprite, false, false);
                WafuUiFactory.SetLayout(dot.gameObject, minW: 10f, prefW: 10f, minH: 10f, prefH: 10f);
                Text nameT = _ui.CreateText(row, "Name", c.Name, 13, WafuPalette.TextPrimary, FontStyle.Bold, TextAnchor.MiddleLeft, false);
                WafuUiFactory.SetLayout(nameT.gameObject, flexW: 1f);
                _ui.CreateText(row, "Stats", c.RegionCount + "域 · 军" + c.MilitaryPower + " · 库" + c.Treasury, 12, WafuPalette.TextMuted, FontStyle.Normal, TextAnchor.MiddleRight, false);
            }
        }

        private void OnMapClicked(PointerEventData eventData)
        {
            if (_cachedMap == null || _mapImage == null) return;
            RectTransform rt = _mapImage.rectTransform;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, eventData.position, eventData.pressEventCamera, out Vector2 local))
            {
                return;
            }

            Rect rect = rt.rect;
            float nx = (local.x - rect.x) / rect.width;
            float ny = (local.y - rect.y) / rect.height;
            float clickX = nx * TexWidth;
            float clickY = ny * TexHeight;

            EntityId bestId = EntityId.None;
            float bestDist = 42f;
            for (int i = 0; i < _cachedMap.Regions.Count; i++)
            {
                RegionMapNodeDto r = _cachedMap.Regions[i];
                Vector2 p = ToTexCoord(r.MapX, r.MapY);
                float d = Vector2.Distance(p, new Vector2(clickX, clickY));
                if (d < bestDist)
                {
                    bestDist = d;
                    bestId = r.RegionId;
                }
            }

            if (bestId.IsValid)
            {
                _selectedRegionId = bestId;
                RefreshView();
            }
        }

        private void RecalculateRoute()
        {
            if (_session != null && _routeStartId.IsValid && _routeEndId.IsValid && _routeStartId != _routeEndId)
            {
                _activeRoute = _session.Queries.FindRegionRoute(_routeStartId, _routeEndId);
            }
            else
            {
                _activeRoute = null;
            }
        }

        private static Vector2 ToTexCoord(int mapX, int mapY)
        {
            float tx = Mathf.Clamp01((mapX - 30f) / 940f);
            float ty = Mathf.Clamp01((mapY - 30f) / 940f);
            // 翻转 Y 使北侧靠上
            return new Vector2(
                MapPadX + tx * (TexWidth - MapPadX * 2f),
                (TexHeight - MapPadY) - ty * (TexHeight - MapPadY * 2f));
        }

        private Color ResolveRegionColor(RegionMapNodeDto r, int countryIdx)
        {
            switch (_colorMode)
            {
                case MapColorMode.Security:
                    return r.Security >= 80 ? WafuPalette.GoodJade : (r.Security >= 68 ? WafuPalette.WarnAmber : WafuPalette.BadCrimson);
                case MapColorMode.Richness:
                    return r.ResourceRichness >= 75 ? WafuPalette.GoodJade : (r.ResourceRichness >= 50 ? WafuPalette.AccentGold : WafuPalette.ChakraBlue);
                case MapColorMode.Terrain:
                    if (r.Terrain == TerrainType.Town) return WafuPalette.AccentGold;
                    if (r.Terrain == TerrainType.Forest || r.Terrain == TerrainType.Plain) return WafuPalette.GoodJade;
                    if (r.Terrain == TerrainType.River || r.Terrain == TerrainType.Lake || r.Terrain == TerrainType.Coast) return WafuPalette.ChakraBlue;
                    return new Color(0.58f, 0.50f, 0.44f);
                case MapColorMode.Country:
                default:
                    return WafuPalette.CountryColors[countryIdx % WafuPalette.CountryColors.Length];
            }
        }

        private void DrawLine(float x0, float y0, float x1, float y1, Color col, float width, float alpha)
        {
            int minX = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(x0, x1) - width - 1f));
            int maxX = Mathf.Min(TexWidth - 1, Mathf.CeilToInt(Mathf.Max(x0, x1) + width + 1f));
            int minY = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(y0, y1) - width - 1f));
            int maxY = Mathf.Min(TexHeight - 1, Mathf.CeilToInt(Mathf.Max(y0, y1) + width + 1f));

            float vx = x1 - x0;
            float vy = y1 - y0;
            float lenSq = vx * vx + vy * vy;
            if (lenSq < 0.001f) return;
            float halfW = width * 0.5f;

            for (int y = minY; y <= maxY; y++)
            {
                for (int x = minX; x <= maxX; x++)
                {
                    float t = Mathf.Clamp01(((x - x0) * vx + (y - y0) * vy) / lenSq);
                    float px = x0 + vx * t;
                    float py = y0 + vy * t;
                    float d = Mathf.Sqrt((x - px) * (x - px) + (y - py) * (y - py));
                    if (d < halfW + 0.9f)
                    {
                        float a = Mathf.Clamp01((halfW + 0.9f - d)) * alpha;
                        BlendPixel(x, y, col, a);
                    }
                }
            }
        }

        private void DrawCircle(float cx, float cy, float radius, Color col, float alpha)
        {
            int minX = Mathf.Max(0, Mathf.FloorToInt(cx - radius - 1f));
            int maxX = Mathf.Min(TexWidth - 1, Mathf.CeilToInt(cx + radius + 1f));
            int minY = Mathf.Max(0, Mathf.FloorToInt(cy - radius - 1f));
            int maxY = Mathf.Min(TexHeight - 1, Mathf.CeilToInt(cy + radius + 1f));
            for (int y = minY; y <= maxY; y++)
            {
                for (int x = minX; x <= maxX; x++)
                {
                    float d = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));
                    if (d <= radius + 0.8f)
                    {
                        BlendPixel(x, y, col, Mathf.Clamp01(radius + 0.8f - d) * alpha);
                    }
                }
            }
        }

        private void DrawRing(float cx, float cy, float radius, float thickness, Color col, float alpha)
        {
            float outer = radius + thickness * 0.5f;
            int minX = Mathf.Max(0, Mathf.FloorToInt(cx - outer - 1f));
            int maxX = Mathf.Min(TexWidth - 1, Mathf.CeilToInt(cx + outer + 1f));
            int minY = Mathf.Max(0, Mathf.FloorToInt(cy - outer - 1f));
            int maxY = Mathf.Min(TexHeight - 1, Mathf.CeilToInt(cy + outer + 1f));
            for (int y = minY; y <= maxY; y++)
            {
                for (int x = minX; x <= maxX; x++)
                {
                    float d = Mathf.Abs(Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)) - radius);
                    if (d <= thickness * 0.5f + 0.8f)
                    {
                        BlendPixel(x, y, col, Mathf.Clamp01(thickness * 0.5f + 0.8f - d) * alpha);
                    }
                }
            }
        }

        private void BlendPixel(int x, int y, Color src, float alpha)
        {
            if (x < 0 || x >= TexWidth || y < 0 || y >= TexHeight || alpha <= 0.001f) return;
            int idx = y * TexWidth + x;
            Color32 dst = _pixels[idx];
            float inv = 1f - alpha;
            byte r = (byte)Mathf.RoundToInt(Mathf.Clamp01(dst.r / 255f * inv + src.r * alpha) * 255f);
            byte g = (byte)Mathf.RoundToInt(Mathf.Clamp01(dst.g / 255f * inv + src.g * alpha) * 255f);
            byte b = (byte)Mathf.RoundToInt(Mathf.Clamp01(dst.b / 255f * inv + src.b * alpha) * 255f);
            _pixels[idx] = new Color32(r, g, b, 255);
        }
    }
}
