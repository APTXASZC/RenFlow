using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Nindoryu.Presentation.UI
{
    /// <summary>
    /// 《忍道流》和风暗墨朱金（Wafu Ink & Vermilion）色板常量。
    /// </summary>
    public static class WafuPalette
    {
        public static readonly Color BgCanvas = Hex("#0B0E14");
        public static readonly Color BgTopBar = Hex("#101521");
        public static readonly Color BgRail = Hex("#0E131D");
        public static readonly Color BgCard = Hex("#161C28");
        public static readonly Color BgCardElevated = Hex("#1C2434");
        public static readonly Color BgInset = Hex("#0D121A");
        public static readonly Color BgHover = Hex("#242E42");

        public static readonly Color BorderSubtle = new Color(0.18f, 0.23f, 0.32f, 0.92f);
        public static readonly Color BorderGold = new Color(0.78f, 0.61f, 0.33f, 0.72f);
        public static readonly Color BorderVermilion = new Color(0.84f, 0.27f, 0.23f, 0.85f);

        public static readonly Color AccentVermilion = Hex("#D6453A");
        public static readonly Color AccentVermilionDark = Hex("#8C2822");
        public static readonly Color AccentGold = Hex("#E0B366");
        public static readonly Color AccentGoldDim = new Color(0.88f, 0.70f, 0.40f, 0.20f);
        public static readonly Color GoodJade = Hex("#2DB47C");
        public static readonly Color GoodJadeDim = new Color(0.18f, 0.71f, 0.49f, 0.18f);
        public static readonly Color ChakraBlue = Hex("#3B82F6");
        public static readonly Color ChakraBlueDim = new Color(0.23f, 0.51f, 0.96f, 0.20f);
        public static readonly Color WarnAmber = Hex("#E59A38");
        public static readonly Color BadCrimson = Hex("#DC4A4A");
        public static readonly Color BadCrimsonDim = new Color(0.86f, 0.29f, 0.29f, 0.20f);
        public static readonly Color VioletMystic = Hex("#9B72CF");

        public static readonly Color TextPrimary = Hex("#F2EFE9");
        public static readonly Color TextSecondary = Hex("#B8C1D1");
        public static readonly Color TextMuted = Hex("#7F8A9E");

        public static readonly Color[] CountryColors =
        {
            Hex("#D6453A"), // 火/炎
            Hex("#2FA37C"), // 风/岚
            Hex("#9B72CF"), // 雷/霆
            Hex("#C88A3B"), // 土/岩
            Hex("#3B82F6")  // 水/潮
        };

        public static Color Hex(string hex, float alpha = 1f)
        {
            if (ColorUtility.TryParseHtmlString(hex, out Color c))
            {
                c.a = alpha;
                return c;
            }
            return new Color(1f, 1f, 1f, alpha);
        }

        public static Color WithAlpha(Color color, float alpha)
        {
            color.a = alpha;
            return color;
        }
    }

    /// <summary>
    /// 纯代码和风 UGUI 工厂：零外部 Prefab 依赖，生成抗锯齿圆角 9-slice 精灵、渐变底图、中文字体与常用控件。
    /// 统一托管创建的纹理与精灵生命周期，Dispose 时安全销毁。
    /// </summary>
    public sealed class WafuUiFactory : IDisposable
    {
        private readonly List<UnityEngine.Object> _ownedAssets = new List<UnityEngine.Object>();
        private bool _disposed;

        public Font MainFont { get; private set; }
        public Sprite RoundedCardSprite { get; private set; }
        public Sprite RoundedPillSprite { get; private set; }
        public Sprite RoundedPillBorderSprite { get; private set; }
        public Sprite RoundedBorderSprite { get; private set; }
        public Sprite SolidSprite { get; private set; }
        public Sprite VerticalGradientSprite { get; private set; }
        public Sprite CircleSprite { get; private set; }

        public WafuUiFactory()
        {
            MainFont = ResolveChineseFont();
            SolidSprite = CreateSolidSprite();
            RoundedCardSprite = CreateRoundedRectSprite(64, 10f, 1.5f, false);
            RoundedPillSprite = CreateRoundedRectSprite(48, 15f, 1.2f, false);
            RoundedPillBorderSprite = CreateRoundedRectSprite(48, 15f, 1.8f, true);
            RoundedBorderSprite = CreateRoundedRectSprite(64, 10f, 2.0f, true);
            VerticalGradientSprite = CreateVerticalGradientSprite(4, 64, new Color(0.11f, 0.14f, 0.21f, 1f), new Color(0.043f, 0.055f, 0.078f, 1f));
            CircleSprite = CreateCircleSprite(64);
        }

        private Font ResolveChineseFont()
        {
            string[] preferred =
            {
                "Microsoft YaHei UI",
                "Microsoft YaHei",
                "PingFang SC",
                "SimHei",
                "Noto Sans CJK SC",
                "Arial"
            };

            Font osFont = Font.CreateDynamicFontFromOSFont(preferred, 16);
            if (osFont != null)
            {
                _ownedAssets.Add(osFont);
                return osFont;
            }

            try
            {
                Font legacy = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                if (legacy != null) return legacy;
            }
            catch
            {
                // 回退至 Arial.ttf
            }

            return Resources.GetBuiltinResource<Font>("Arial.ttf");
        }

        private Sprite CreateSolidSprite()
        {
            Texture2D tex = new Texture2D(4, 4, TextureFormat.RGBA32, false);
            tex.hideFlags = HideFlags.HideAndDontSave;
            Color32[] pixels = new Color32[16];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = new Color32(255, 255, 255, 255);
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, true);

            Sprite sp = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 100f);
            sp.hideFlags = HideFlags.HideAndDontSave;
            _ownedAssets.Add(tex);
            _ownedAssets.Add(sp);
            return sp;
        }

        private Sprite CreateRoundedRectSprite(int size, float radius, float strokeWidth, bool outlineOnly)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.hideFlags = HideFlags.HideAndDontSave;
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;

            Color32[] pixels = new Color32[size * size];
            float half = size * 0.5f;
            float boxHalf = half - 1.5f;
            float innerHalf = boxHalf - radius;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Max(0f, Mathf.Abs((x + 0.5f) - half) - innerHalf);
                    float dy = Mathf.Max(0f, Mathf.Abs((y + 0.5f) - half) - innerHalf);
                    float dist = Mathf.Sqrt(dx * dx + dy * dy) - radius;

                    float alpha = Mathf.Clamp01(0.5f - dist);
                    if (outlineOnly)
                    {
                        float innerAlpha = Mathf.Clamp01(0.5f - (dist + strokeWidth));
                        alpha = Mathf.Clamp01(alpha - innerAlpha);
                    }

                    // 细微顶部受光提升质感
                    float shade = outlineOnly ? 1f : Mathf.Lerp(0.95f, 1.0f, (float)y / size);
                    byte v = (byte)Mathf.RoundToInt(Mathf.Clamp01(shade) * 255f);
                    byte a = (byte)Mathf.RoundToInt(alpha * 255f);
                    pixels[y * size + x] = new Color32(v, v, v, a);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, true);

            float border = Mathf.Ceil(radius + 4f);
            Sprite sp = Sprite.Create(
                tex,
                new Rect(0, 0, size, size),
                new Vector2(0.5f, 0.5f),
                100f,
                0,
                SpriteMeshType.FullRect,
                new Vector4(border, border, border, border));
            sp.hideFlags = HideFlags.HideAndDontSave;
            _ownedAssets.Add(tex);
            _ownedAssets.Add(sp);
            return sp;
        }

        private Sprite CreateVerticalGradientSprite(int width, int height, Color top, Color bottom)
        {
            Texture2D tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
            tex.hideFlags = HideFlags.HideAndDontSave;
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;

            Color32[] pixels = new Color32[width * height];
            for (int y = 0; y < height; y++)
            {
                float t = height > 1 ? (float)y / (height - 1) : 1f;
                Color32 c = Color.Lerp(bottom, top, t);
                for (int x = 0; x < width; x++)
                {
                    pixels[y * width + x] = c;
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, true);

            Sprite sp = Sprite.Create(tex, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f), 100f);
            sp.hideFlags = HideFlags.HideAndDontSave;
            _ownedAssets.Add(tex);
            _ownedAssets.Add(sp);
            return sp;
        }

        private Sprite CreateCircleSprite(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.hideFlags = HideFlags.HideAndDontSave;
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;

            Color32[] pixels = new Color32[size * size];
            float half = size * 0.5f;
            float r = half - 1.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) - half;
                    float dy = (y + 0.5f) - half;
                    float d = Mathf.Sqrt(dx * dx + dy * dy) - r;
                    byte a = (byte)Mathf.RoundToInt(Mathf.Clamp01(0.5f - d) * 255f);
                    pixels[y * size + x] = new Color32(255, 255, 255, a);
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, true);

            Sprite sp = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            sp.hideFlags = HideFlags.HideAndDontSave;
            _ownedAssets.Add(tex);
            _ownedAssets.Add(sp);
            return sp;
        }

        public RectTransform CreateCanvasRoot(string name)
        {
            EnsureEventSystem();

            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            Canvas canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;

            CanvasScaler scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            return go.GetComponent<RectTransform>();
        }

        public static void EnsureEventSystem()
        {
            if (EventSystem.current != null)
            {
                return;
            }
            GameObject es = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
            es.transform.SetAsLastSibling();
        }

        public static RectTransform StretchFill(RectTransform rt, float left = 0f, float bottom = 0f, float right = 0f, float top = 0f)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
            return rt;
        }

        public Image CreatePanel(Transform parent, string name, Color color, Sprite sprite = null, bool sliced = true, bool raycast = false)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            Image img = go.GetComponent<Image>();
            img.sprite = sprite != null ? sprite : SolidSprite;
            img.color = color;
            img.type = (sliced && img.sprite != SolidSprite) ? Image.Type.Sliced : Image.Type.Simple;
            img.raycastTarget = raycast;
            return img;
        }

        public RectTransform CreateContainer(Transform parent, string name)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go.GetComponent<RectTransform>();
        }

        public static void IgnoreLayout(GameObject go)
        {
            if (go == null) return;
            LayoutElement le = go.GetComponent<LayoutElement>();
            if (le == null) le = go.AddComponent<LayoutElement>();
            le.ignoreLayout = true;
        }

        /// <summary>
        /// 创建带 1px 细腻描边与内边距的圆角卡片，返回卡片内部 VerticalLayoutGroup 内容容器。
        /// </summary>
        public RectTransform CreateCard(Transform parent, string name, Color? bg = null, Color? border = null, int padding = 16, float spacing = 8f, bool autoFitHeight = false)
        {
            Image outer = CreatePanel(parent, name, bg ?? WafuPalette.BgCard, RoundedCardSprite, true, false);
            Image frame = CreatePanel(outer.transform, "Border", border ?? WafuPalette.BorderSubtle, RoundedBorderSprite, true, false);
            StretchFill(frame.rectTransform);
            LayoutElement frameLe = frame.gameObject.AddComponent<LayoutElement>();
            frameLe.ignoreLayout = true;

            VerticalLayoutGroup vlg = outer.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(padding, padding, padding, padding);
            vlg.spacing = spacing;
            vlg.childAlignment = TextAnchor.UpperLeft;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            if (autoFitHeight)
            {
                ContentSizeFitter csf = outer.gameObject.AddComponent<ContentSizeFitter>();
                csf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
                csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            }

            return outer.rectTransform;
        }

        public HorizontalLayoutGroup AddHorizontalLayout(GameObject go, float spacing = 8f, RectOffset padding = null, TextAnchor align = TextAnchor.MiddleLeft, bool expandWidth = false, bool expandHeight = false)
        {
            HorizontalLayoutGroup hlg = go.GetComponent<HorizontalLayoutGroup>();
            if (hlg == null) hlg = go.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = spacing;
            hlg.padding = padding ?? new RectOffset(0, 0, 0, 0);
            hlg.childAlignment = align;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = expandWidth;
            hlg.childForceExpandHeight = expandHeight;
            return hlg;
        }

        public VerticalLayoutGroup AddVerticalLayout(GameObject go, float spacing = 8f, RectOffset padding = null, TextAnchor align = TextAnchor.UpperLeft, bool expandWidth = true, bool expandHeight = false)
        {
            VerticalLayoutGroup vlg = go.GetComponent<VerticalLayoutGroup>();
            if (vlg == null) vlg = go.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = spacing;
            vlg.padding = padding ?? new RectOffset(0, 0, 0, 0);
            vlg.childAlignment = align;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = expandWidth;
            vlg.childForceExpandHeight = expandHeight;
            return vlg;
        }

        public static LayoutElement SetLayout(GameObject go, float minW = -1f, float prefW = -1f, float flexW = -1f, float minH = -1f, float prefH = -1f, float flexH = -1f)
        {
            LayoutElement le = go.GetComponent<LayoutElement>();
            if (le == null) le = go.AddComponent<LayoutElement>();
            if (minW >= 0f) le.minWidth = minW;
            if (prefW >= 0f) le.preferredWidth = prefW;
            if (flexW >= 0f) le.flexibleWidth = flexW;
            if (minH >= 0f) le.minHeight = minH;
            if (prefH >= 0f) le.preferredHeight = prefH;
            if (flexH >= 0f) le.flexibleHeight = flexH;
            return le;
        }

        public Text CreateText(Transform parent, string name, string text, int fontSize, Color color, FontStyle style = FontStyle.Normal, TextAnchor align = TextAnchor.MiddleLeft, bool wrap = true)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            Text t = go.GetComponent<Text>();
            t.font = MainFont;
            t.text = text ?? string.Empty;
            t.fontSize = fontSize;
            t.color = color;
            t.fontStyle = style;
            t.alignment = align;
            t.horizontalOverflow = wrap ? HorizontalWrapMode.Wrap : HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.supportRichText = true;
            t.raycastTarget = false;
            return t;
        }

        public Button CreateButton(
            Transform parent,
            string name,
            string label,
            Color normalBg,
            Color textColor,
            UnityAction onClick,
            int fontSize = 14,
            float height = 34f,
            float prefWidth = -1f,
            Color? borderColor = null,
            bool pill = false)
        {
            Image bg = CreatePanel(parent, name, Color.white, pill ? RoundedPillSprite : RoundedCardSprite, true, true);
            Button btn = bg.gameObject.AddComponent<Button>();
            btn.targetGraphic = bg;

            Color hover = Color.Lerp(normalBg, Color.white, 0.14f);
            Color press = Color.Lerp(normalBg, Color.black, 0.22f);
            Color disabled = new Color(normalBg.r * 0.55f, normalBg.g * 0.55f, normalBg.b * 0.55f, 0.5f);
            ColorBlock cb = btn.colors;
            cb.normalColor = normalBg;
            cb.highlightedColor = hover;
            cb.pressedColor = press;
            cb.selectedColor = hover;
            cb.disabledColor = disabled;
            cb.colorMultiplier = 1f;
            cb.fadeDuration = 0.08f;
            btn.colors = cb;

            if (borderColor.HasValue)
            {
                Image border = CreatePanel(bg.transform, "Border", borderColor.Value, pill ? RoundedPillBorderSprite : RoundedBorderSprite, true, false);
                StretchFill(border.rectTransform);
                IgnoreLayout(border.gameObject);
            }

            Text txt = CreateText(bg.transform, "Label", label, fontSize, textColor, FontStyle.Bold, TextAnchor.MiddleCenter, false);
            StretchFill(txt.rectTransform, 10f, 2f, 10f, 2f);

            if (onClick != null)
            {
                btn.onClick.AddListener(onClick);
            }

            float targetW = prefWidth >= 0f ? prefWidth : -1f;
            SetLayout(bg.gameObject, minW: targetW >= 0f ? targetW : -1f, prefW: targetW, minH: height, prefH: height);
            return btn;
        }

        public RectTransform CreateBadge(Transform parent, string text, Color bg, Color fg, int fontSize = 12)
        {
            Image img = CreatePanel(parent, "Badge_" + text, bg, RoundedPillSprite, true, false);
            HorizontalLayoutGroup hlg = img.gameObject.AddComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(10, 10, 3, 3);
            hlg.childAlignment = TextAnchor.MiddleCenter;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;

            ContentSizeFitter csf = img.gameObject.AddComponent<ContentSizeFitter>();
            csf.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            CreateText(img.transform, "Txt", text, fontSize, fg, FontStyle.Bold, TextAnchor.MiddleCenter, false);
            return img.rectTransform;
        }

        public RectTransform CreateProgressBar(Transform parent, string label, float ratio, string rightText, Color fillColor, float barHeight = 8f, int fontSize = 13)
        {
            RectTransform row = CreateContainer(parent, "Bar_" + label);
            VerticalLayoutGroup vlg = AddVerticalLayout(row.gameObject, 4f);
            vlg.childForceExpandWidth = true;

            RectTransform top = CreateContainer(row, "Top");
            AddHorizontalLayout(top.gameObject, 6f, null, TextAnchor.MiddleLeft, false, false);
            Text lbl = CreateText(top, "Label", label, fontSize, WafuPalette.TextSecondary, FontStyle.Normal, TextAnchor.MiddleLeft, false);
            SetLayout(lbl.gameObject, flexW: 1f);
            Text val = CreateText(top, "Value", rightText, fontSize, WafuPalette.TextPrimary, FontStyle.Bold, TextAnchor.MiddleRight, false);
            SetLayout(val.gameObject, minW: 48f);

            Image track = CreatePanel(row, "Track", WafuPalette.BgInset, RoundedPillSprite, true, false);
            SetLayout(track.gameObject, minH: barHeight, prefH: barHeight);

            float clamped = Mathf.Clamp01(ratio);
            Image fill = CreatePanel(track.transform, "Fill", fillColor, RoundedPillSprite, true, false);
            RectTransform fillRt = fill.rectTransform;
            fillRt.anchorMin = new Vector2(0f, 0f);
            fillRt.anchorMax = new Vector2(Mathf.Max(clamped, 0.001f), 1f);
            fillRt.offsetMin = Vector2.zero;
            fillRt.offsetMax = Vector2.zero;
            fill.enabled = clamped > 0.001f;

            return row;
        }

        public void CreateDivider(Transform parent, Color? color = null, float height = 1f)
        {
            Image line = CreatePanel(parent, "Divider", color ?? WafuPalette.BorderSubtle, SolidSprite, false, false);
            SetLayout(line.gameObject, minH: height, prefH: height);
        }

        public void CreateSectionTitle(Transform parent, string title, string subtitle = null, Color? accent = null)
        {
            RectTransform row = CreateContainer(parent, "Sec_" + title);
            AddHorizontalLayout(row.gameObject, 8f, null, TextAnchor.MiddleLeft, false, false);

            Image bar = CreatePanel(row, "Bar", accent ?? WafuPalette.AccentVermilion, RoundedPillSprite, true, false);
            SetLayout(bar.gameObject, minW: 4f, prefW: 4f, minH: 18f, prefH: 18f);

            Text t = CreateText(row, "Title", title, 16, WafuPalette.TextPrimary, FontStyle.Bold, TextAnchor.MiddleLeft, false);
            SetLayout(t.gameObject, flexW: 1f);

            if (!string.IsNullOrEmpty(subtitle))
            {
                CreateText(row, "Sub", subtitle, 12, WafuPalette.TextMuted, FontStyle.Normal, TextAnchor.MiddleRight, false);
            }
        }

        public void CreateKpiTile(Transform parent, string label, string value, Color accent)
        {
            RectTransform card = CreateCard(parent, "Kpi_" + label, WafuPalette.BgCardElevated, WafuPalette.BorderSubtle, padding: 12, spacing: 4f, autoFitHeight: false);
            SetLayout(card.gameObject, flexW: 1f, minH: 72f, prefH: 72f);

            Image topAccent = CreatePanel(card, "Accent", accent, RoundedPillSprite, true, false);
            SetLayout(topAccent.gameObject, minH: 3f, prefH: 3f);
            CreateText(card, "Label", label, 12, WafuPalette.TextMuted, FontStyle.Normal, TextAnchor.MiddleLeft, false);
            CreateText(card, "Val", value, 20, WafuPalette.TextPrimary, FontStyle.Bold, TextAnchor.MiddleLeft, false);
        }

        public ScrollRect CreateScrollView(Transform parent, string name, float spacing = 12f, int padding = 4)
        {
            GameObject rootGo = new GameObject(name, typeof(RectTransform), typeof(ScrollRect), typeof(Image));
            rootGo.transform.SetParent(parent, false);
            Image bg = rootGo.GetComponent<Image>();
            bg.color = new Color(0f, 0f, 0f, 0f);
            bg.raycastTarget = true;

            ScrollRect scroll = rootGo.GetComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 36f;

            GameObject viewportGo = new GameObject("Viewport", typeof(RectTransform), typeof(RectMask2D));
            viewportGo.transform.SetParent(rootGo.transform, false);
            RectTransform viewportRt = viewportGo.GetComponent<RectTransform>();
            StretchFill(viewportRt);
            scroll.viewport = viewportRt;

            GameObject contentGo = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            contentGo.transform.SetParent(viewportGo.transform, false);
            RectTransform contentRt = contentGo.GetComponent<RectTransform>();
            contentRt.anchorMin = new Vector2(0f, 1f);
            contentRt.anchorMax = new Vector2(1f, 1f);
            contentRt.pivot = new Vector2(0.5f, 1f);
            contentRt.anchoredPosition = Vector2.zero;
            contentRt.sizeDelta = new Vector2(0f, 0f);

            VerticalLayoutGroup vlg = contentGo.GetComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(padding, padding, padding, padding);
            vlg.spacing = spacing;
            vlg.childAlignment = TextAnchor.UpperLeft;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            ContentSizeFitter csf = contentGo.GetComponent<ContentSizeFitter>();
            csf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            scroll.content = contentRt;
            return scroll;
        }

        public static void ClearChildren(Transform parent)
        {
            if (parent == null) return;
            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                Transform child = parent.GetChild(i);
                child.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(child.gameObject);
            }
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            for (int i = 0; i < _ownedAssets.Count; i++)
            {
                if (_ownedAssets[i] != null)
                {
                    UnityEngine.Object.Destroy(_ownedAssets[i]);
                }
            }
            _ownedAssets.Clear();
        }
    }
}
