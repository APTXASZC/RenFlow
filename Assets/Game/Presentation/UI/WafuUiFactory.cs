using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Nindoryu.Presentation.UI
{
    /// <summary>
    /// 纯代码东方暗黑幻想 UGUI 组件工厂。
    /// 零外部 Prefab 依赖，统一提供字体、抗锯齿圆角 9-slice 精灵、程序化单色图标库、
    /// 低边框层级卡片、带悬浮提示的属性条、下划线分段标签、搜索输入框与动效挂接。
    /// </summary>
    public sealed class WafuUiFactory : IDisposable
    {
        private readonly List<UnityEngine.Object> _ownedAssets = new List<UnityEngine.Object>();
        private bool _disposed;

        public Font MainFont { get; private set; }
        public WafuIconFactory Icons { get; private set; }
        public Sprite RoundedCardSprite { get; private set; }
        public Sprite RoundedPillSprite { get; private set; }
        public Sprite RoundedPillBorderSprite { get; private set; }
        public Sprite RoundedBorderSprite { get; private set; }
        public Sprite SolidSprite { get; private set; }
        public Sprite VerticalGradientSprite { get; private set; }
        public Sprite BottomVignetteSprite { get; private set; }
        public Sprite CircleSprite { get; private set; }

        public WafuUiFactory()
        {
            MainFont = ResolveChineseFont();
            Icons = new WafuIconFactory();
            SolidSprite = CreateSolidSprite();
            RoundedCardSprite = CreateRoundedRectSprite(64, 10f, 1.4f, false);
            RoundedPillSprite = CreateRoundedRectSprite(48, 15f, 1.2f, false);
            RoundedPillBorderSprite = CreateRoundedRectSprite(48, 15f, 1.6f, true);
            RoundedBorderSprite = CreateRoundedRectSprite(64, 10f, 1.6f, true);
            VerticalGradientSprite = CreateVerticalGradientSprite(
                4, 64,
                WafuPalette.Hex("#111B29"),
                WafuPalette.Hex("#0B1018"));
            BottomVignetteSprite = CreateVerticalGradientSprite(
                4, 64,
                new Color(0.067f, 0.106f, 0.161f, 0.0f),
                new Color(0.067f, 0.106f, 0.161f, 0.96f));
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

                    // 极其克制的顶部受光层级感
                    float shade = outlineOnly ? 1f : Mathf.Lerp(0.96f, 1.0f, (float)y / size);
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

        public static void IgnoreLayout(GameObject go)
        {
            if (go == null) return;
            LayoutElement le = go.GetComponent<LayoutElement>();
            if (le == null) le = go.AddComponent<LayoutElement>();
            le.ignoreLayout = true;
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

        public Image CreateIcon(Transform parent, Sprite sprite, Color tint, float size = 18f)
        {
            Image img = CreatePanel(parent, "Icon", tint, sprite, false, false);
            img.preserveAspect = true;
            SetLayout(img.gameObject, minW: size, prefW: size, minH: size, prefH: size);
            return img;
        }

        public RectTransform CreateContainer(Transform parent, string name)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go.GetComponent<RectTransform>();
        }

        /// <summary>
        /// 创建以明暗色阶（Tonal Elevation）为主的圆角面板卡片，默认不叠加冗余粗边框。
        /// 仅在显式传入 border 时才绘制细线描边。
        /// </summary>
        public RectTransform CreateCard(Transform parent, string name, Color? bg = null, Color? border = null, int padding = 14, float spacing = 8f, bool autoFitHeight = false)
        {
            Image outer = CreatePanel(parent, name, bg ?? WafuPalette.BgPanel, RoundedCardSprite, true, false);
            if (border.HasValue && border.Value.a > 0.01f)
            {
                Image frame = CreatePanel(outer.transform, "Border", border.Value, RoundedBorderSprite, true, false);
                StretchFill(frame.rectTransform);
                IgnoreLayout(frame.gameObject);
            }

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
            int fontSize = WafuType.Label,
            float height = WafuSpace.BtnMd,
            float prefWidth = -1f,
            Color? borderColor = null,
            bool pill = false)
        {
            Image bg = CreatePanel(parent, name, Color.white, pill ? RoundedPillSprite : RoundedCardSprite, true, true);
            Button btn = bg.gameObject.AddComponent<Button>();
            btn.targetGraphic = bg;

            Color hover = Color.Lerp(normalBg, Color.white, 0.10f);
            Color press = Color.Lerp(normalBg, Color.black, 0.18f);
            Color disabled = new Color(normalBg.r * 0.55f, normalBg.g * 0.55f, normalBg.b * 0.55f, 0.48f);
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
            StretchFill(txt.rectTransform, 10f, 1f, 10f, 1f);

            if (onClick != null)
            {
                btn.onClick.AddListener(onClick);
            }

            bg.gameObject.AddComponent<WafuInteractiveFeedback>();
            float targetW = prefWidth >= 0f ? prefWidth : -1f;
            SetLayout(bg.gameObject, minW: targetW >= 0f ? targetW : -1f, prefW: targetW, minH: height, prefH: height);
            return btn;
        }

        /// <summary>
        /// 创建克制的下划线式分段页签按钮（替代笨重方框按钮组）。
        /// </summary>
        public Button CreateSegmentedTabButton(Transform parent, string name, string label, bool active, UnityAction onClick, int fontSize = WafuType.Label, float height = 34f)
        {
            Image hit = CreatePanel(parent, name, active ? WafuPalette.WithAlpha(WafuPalette.AccentGold, 0.08f) : new Color(0f, 0f, 0f, 0f), SolidSprite, false, true);
            Button btn = hit.gameObject.AddComponent<Button>();
            btn.targetGraphic = hit;

            Text txt = CreateText(hit.transform, "Label", label, fontSize, active ? WafuPalette.AccentGold : WafuPalette.TextSecondary, active ? FontStyle.Bold : FontStyle.Normal, TextAnchor.MiddleCenter, false);
            StretchFill(txt.rectTransform, 8f, 2f, 8f, 2f);

            Image underline = CreatePanel(hit.transform, "Underline", active ? WafuPalette.AccentGold : Color.clear, SolidSprite, false, false);
            underline.rectTransform.anchorMin = new Vector2(0.08f, 0f);
            underline.rectTransform.anchorMax = new Vector2(0.92f, 0f);
            underline.rectTransform.pivot = new Vector2(0.5f, 0f);
            underline.rectTransform.sizeDelta = new Vector2(0f, 2f);
            IgnoreLayout(underline.gameObject);

            if (onClick != null)
            {
                btn.onClick.AddListener(onClick);
            }

            SetLayout(hit.gameObject, flexW: 1f, minH: height, prefH: height);
            return btn;
        }

        public RectTransform CreateBadge(Transform parent, string text, Color bg, Color fg, int fontSize = WafuType.Micro)
        {
            Image img = CreatePanel(parent, "Badge_" + text, bg, RoundedPillSprite, true, false);
            HorizontalLayoutGroup hlg = img.gameObject.AddComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(9, 9, 2, 2);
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

        public RectTransform CreateProgressBar(Transform parent, string label, float ratio, string rightText, Color fillColor, float barHeight = 7f, int fontSize = WafuType.Caption)
        {
            RectTransform row = CreateContainer(parent, "Bar_" + label);
            VerticalLayoutGroup vlg = AddVerticalLayout(row.gameObject, 3f);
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

        /// <summary>
        /// 高级属性行：统一单色图标 + 标签 + 精致进度条 + 数值突出 + 成长 +N 徽章 + 悬浮详细解释。
        /// </summary>
        public RectTransform CreateStatRow(
            Transform parent,
            Sprite icon,
            string label,
            string valueText,
            float ratio,
            Color barColor,
            string tooltipTitle = null,
            string tooltipBody = null,
            int delta = 0)
        {
            Image rowBg = CreatePanel(parent, "Stat_" + label, WafuPalette.WithAlpha(WafuPalette.BgPanel, 0.55f), RoundedCardSprite, true, !string.IsNullOrEmpty(tooltipBody));
            SetLayout(rowBg.gameObject, minH: 34f, prefH: 34f);

            HorizontalLayoutGroup hlg = AddHorizontalLayout(rowBg.gameObject, 8f, new RectOffset(10, 10, 4, 4), TextAnchor.MiddleLeft, false, false);
            hlg.childForceExpandWidth = false;

            if (icon != null)
            {
                CreateIcon(rowBg.transform, icon, barColor, 16f);
            }

            Text lbl = CreateText(rowBg.transform, "Label", label, WafuType.Caption, WafuPalette.TextSecondary, FontStyle.Normal, TextAnchor.MiddleLeft, false);
            SetLayout(lbl.gameObject, minW: 78f, prefW: 86f);

            Image track = CreatePanel(rowBg.transform, "Track", WafuPalette.BgInset, RoundedPillSprite, true, false);
            SetLayout(track.gameObject, flexW: 1f, minH: 6f, prefH: 6f);
            float clamped = Mathf.Clamp01(ratio);
            Image fill = CreatePanel(track.transform, "Fill", barColor, RoundedPillSprite, true, false);
            RectTransform frt = fill.rectTransform;
            frt.anchorMin = Vector2.zero;
            frt.anchorMax = new Vector2(Mathf.Max(clamped, 0.001f), 1f);
            frt.offsetMin = Vector2.zero;
            frt.offsetMax = Vector2.zero;
            fill.enabled = clamped > 0.001f;

            if (delta > 0)
            {
                CreateBadge(rowBg.transform, "+" + delta, WafuPalette.GoodJadeDim, WafuPalette.GoodJade, 10);
            }

            Text val = CreateText(rowBg.transform, "Val", valueText, WafuType.Label, WafuPalette.TextPrimary, FontStyle.Bold, TextAnchor.MiddleRight, false);
            SetLayout(val.gameObject, minW: 54f, prefW: 58f);

            if (!string.IsNullOrEmpty(tooltipBody))
            {
                WafuTooltipTrigger tt = rowBg.gameObject.AddComponent<WafuTooltipTrigger>();
                tt.Title = tooltipTitle ?? label;
                tt.Body = tooltipBody;
            }

            return rowBg.rectTransform;
        }

        public InputField CreateSearchInput(Transform parent, string placeholder, string initialValue, UnityAction<string> onChanged, float height = 30f)
        {
            Image bg = CreatePanel(parent, "SearchInput", WafuPalette.BgInset, RoundedCardSprite, true, true);
            Image border = CreatePanel(bg.transform, "Border", WafuPalette.BorderSubtle, RoundedBorderSprite, true, false);
            StretchFill(border.rectTransform);
            IgnoreLayout(border.gameObject);

            InputField input = bg.gameObject.AddComponent<InputField>();
            input.targetGraphic = bg;
            input.lineType = InputField.LineType.SingleLine;

            Text textComp = CreateText(bg.transform, "Text", initialValue ?? string.Empty, WafuType.Caption, WafuPalette.TextPrimary, FontStyle.Normal, TextAnchor.MiddleLeft, false);
            StretchFill(textComp.rectTransform, 10f, 2f, 10f, 2f);

            Text phComp = CreateText(bg.transform, "Placeholder", placeholder, WafuType.Caption, WafuPalette.TextMuted, FontStyle.Normal, TextAnchor.MiddleLeft, false);
            StretchFill(phComp.rectTransform, 10f, 2f, 10f, 2f);

            input.textComponent = textComp;
            input.placeholder = phComp;
            input.text = initialValue ?? string.Empty;
            if (onChanged != null)
            {
                input.onValueChanged.AddListener(onChanged);
            }

            SetLayout(bg.gameObject, flexW: 1f, minH: height, prefH: height);
            return input;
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

            Image bar = CreatePanel(row, "Bar", accent ?? WafuPalette.AccentGold, RoundedPillSprite, true, false);
            SetLayout(bar.gameObject, minW: 3f, prefW: 3f, minH: 15f, prefH: 15f);

            Text t = CreateText(row, "Title", title, WafuType.Body, WafuPalette.TextPrimary, FontStyle.Bold, TextAnchor.MiddleLeft, false);
            SetLayout(t.gameObject, flexW: 1f);

            if (!string.IsNullOrEmpty(subtitle))
            {
                CreateText(row, "Sub", subtitle, WafuType.Caption, WafuPalette.TextMuted, FontStyle.Normal, TextAnchor.MiddleRight, false);
            }
        }

        public void CreateKpiTile(Transform parent, string label, string value, Color accent)
        {
            RectTransform card = CreateCard(parent, "Kpi_" + label, WafuPalette.BgPanel, null, padding: 12, spacing: 4f, autoFitHeight: false);
            SetLayout(card.gameObject, flexW: 1f, minH: 74f, prefH: 74f);

            Image topAccent = CreatePanel(card, "Accent", WafuPalette.WithAlpha(accent, 0.85f), RoundedPillSprite, true, false);
            SetLayout(topAccent.gameObject, minH: 2f, prefH: 2f);
            CreateText(card, "Label", label, WafuType.Caption, WafuPalette.TextMuted, FontStyle.Normal, TextAnchor.MiddleLeft, false);
            CreateText(card, "Val", value, WafuType.H2, WafuPalette.TextPrimary, FontStyle.Bold, TextAnchor.MiddleLeft, false);
        }

        public ScrollRect CreateScrollView(Transform parent, string name, float spacing = 10f, int padding = 2)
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
            if (Icons != null)
            {
                Icons.Dispose();
                Icons = null;
            }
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
