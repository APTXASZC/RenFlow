using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Nindoryu.Presentation.UI
{
    /// <summary>
    /// 克制的按钮/卡片悬停与按下微缩放反馈（不抖动布局，使用 unscaledDeltaTime 兼容暂停状态）。
    /// </summary>
    public sealed class WafuInteractiveFeedback : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
    {
        public float HoverScale = 1.018f;
        public float PressScale = 0.982f;
        public float Speed = 18f;

        private bool _hovered;
        private bool _pressed;

        private void OnDisable()
        {
            _hovered = false;
            _pressed = false;
            transform.localScale = Vector3.one;
        }

        private void Update()
        {
            float target = _pressed ? PressScale : (_hovered ? HoverScale : 1f);
            float cur = transform.localScale.x;
            if (Mathf.Abs(cur - target) > 0.0008f)
            {
                float next = Mathf.Lerp(cur, target, 1f - Mathf.Exp(-Speed * Time.unscaledDeltaTime));
                transform.localScale = new Vector3(next, next, 1f);
            }
            else if (cur != target)
            {
                transform.localScale = new Vector3(target, target, 1f);
            }
        }

        public void OnPointerEnter(PointerEventData eventData) => _hovered = true;
        public void OnPointerExit(PointerEventData eventData) { _hovered = false; _pressed = false; }
        public void OnPointerDown(PointerEventData eventData) => _pressed = true;
        public void OnPointerUp(PointerEventData eventData) => _pressed = false;
    }

    /// <summary>
    /// 页面/子标签切换淡入动效（0.14s 平滑过渡，克制流畅）。
    /// </summary>
    [RequireComponent(typeof(CanvasGroup))]
    public sealed class WafuCanvasFade : MonoBehaviour
    {
        public float Duration = 0.14f;

        private CanvasGroup _group;
        private float _elapsed;
        private bool _playing;

        private void Awake()
        {
            _group = GetComponent<CanvasGroup>();
        }

        public void PlayFadeIn()
        {
            if (_group == null) _group = GetComponent<CanvasGroup>();
            if (_group == null) return;
            _group.alpha = 0f;
            _elapsed = 0f;
            _playing = true;
        }

        private void Update()
        {
            if (!_playing || _group == null) return;
            _elapsed += Time.unscaledDeltaTime;
            float t = Duration > 0.001f ? Mathf.Clamp01(_elapsed / Duration) : 1f;
            // EaseOutQuad
            _group.alpha = 1f - (1f - t) * (1f - t);
            if (t >= 1f)
            {
                _group.alpha = 1f;
                _playing = false;
            }
        }
    }

    /// <summary>
    /// 克制的提醒呼吸微光（用于待处理事件徽章与新成长高亮）。
    /// </summary>
    [RequireComponent(typeof(CanvasGroup))]
    public sealed class WafuPulseGlow : MonoBehaviour
    {
        public bool PulseEnabled = true;
        public float MinAlpha = 0.70f;
        public float MaxAlpha = 1.0f;
        public float Frequency = 2.6f;

        private CanvasGroup _group;

        private void Awake()
        {
            _group = GetComponent<CanvasGroup>();
        }

        private void Update()
        {
            if (_group == null) return;
            if (!PulseEnabled)
            {
                _group.alpha = 1f;
                return;
            }
            float s = Mathf.Sin(Time.unscaledTime * Frequency) * 0.5f + 0.5f;
            _group.alpha = Mathf.Lerp(MinAlpha, MaxAlpha, s);
        }
    }

    /// <summary>
    /// 全局悬浮提示系统：挂在 Canvas 最顶层，自动贴边防溢出，兼容 1425×942 / 1920×1080 / 2560×1440。
    /// </summary>
    public sealed class WafuTooltipSystem : MonoBehaviour
    {
        public static WafuTooltipSystem Instance { get; private set; }

        private RectTransform _rootRt;
        private RectTransform _canvasRt;
        private CanvasGroup _group;
        private Text _titleText;
        private Text _bodyText;
        private bool _visible;

        public void Initialize(WafuUiFactory ui, RectTransform canvasRoot)
        {
            Instance = this;
            _canvasRt = canvasRoot;
            _rootRt = GetComponent<RectTransform>();
            _rootRt.anchorMin = new Vector2(0.5f, 0.5f);
            _rootRt.anchorMax = new Vector2(0.5f, 0.5f);
            _rootRt.pivot = new Vector2(0f, 1f);
            _rootRt.sizeDelta = new Vector2(290f, 0f);

            _group = gameObject.AddComponent<CanvasGroup>();
            _group.blocksRaycasts = false;
            _group.interactable = false;
            _group.alpha = 0f;

            Image bg = ui.CreatePanel(transform, "Bg", WafuPalette.BgElevated, ui.RoundedCardSprite, true, false);
            WafuUiFactory.StretchFill(bg.rectTransform);
            WafuUiFactory.IgnoreLayout(bg.gameObject);

            Image border = ui.CreatePanel(transform, "Border", WafuPalette.BorderGold, ui.RoundedBorderSprite, true, false);
            WafuUiFactory.StretchFill(border.rectTransform);
            WafuUiFactory.IgnoreLayout(border.gameObject);

            VerticalLayoutGroup vlg = ui.AddVerticalLayout(gameObject, 5f, new RectOffset(14, 14, 11, 11), TextAnchor.UpperLeft, true, false);
            vlg.childForceExpandHeight = false;

            ContentSizeFitter csf = gameObject.AddComponent<ContentSizeFitter>();
            csf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            Image accent = ui.CreatePanel(transform, "TopAccent", WafuPalette.AccentGold, ui.SolidSprite, false, false);
            WafuUiFactory.SetLayout(accent.gameObject, minH: 2f, prefH: 2f);

            _titleText = ui.CreateText(transform, "Title", string.Empty, WafuType.Label, WafuPalette.AccentGold, FontStyle.Bold, TextAnchor.MiddleLeft, true);
            _bodyText = ui.CreateText(transform, "Body", string.Empty, WafuType.Caption, WafuPalette.TextPrimary, FontStyle.Normal, TextAnchor.UpperLeft, true);
            gameObject.SetActive(false);
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void Show(string title, string body, Vector2 screenPosition)
        {
            if (string.IsNullOrEmpty(title) && string.IsNullOrEmpty(body)) return;
            _titleText.text = title ?? string.Empty;
            _titleText.gameObject.SetActive(!string.IsNullOrEmpty(title));
            _bodyText.text = body ?? string.Empty;
            _visible = true;
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            UpdatePosition(screenPosition);
        }

        public void Hide()
        {
            _visible = false;
            if (_group != null) _group.alpha = 0f;
            gameObject.SetActive(false);
        }

        private void Update()
        {
            if (!_visible) return;
            if (_group != null && _group.alpha < 1f)
            {
                _group.alpha = Mathf.MoveTowards(_group.alpha, 1f, Time.unscaledDeltaTime * 10f);
            }
            UpdatePosition(Input.mousePosition);
        }

        private void UpdatePosition(Vector2 screenPos)
        {
            if (_canvasRt == null || _rootRt == null) return;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_canvasRt, screenPos, null, out Vector2 local))
            {
                return;
            }

            Vector2 offset = new Vector2(18f, -18f);
            float w = _rootRt.rect.width > 1f ? _rootRt.rect.width : 290f;
            float h = _rootRt.rect.height > 1f ? _rootRt.rect.height : 96f;
            Rect cr = _canvasRt.rect;

            float x = local.x + offset.x;
            float y = local.y + offset.y;
            if (x + w > cr.xMax - 12f) x = local.x - w - 14f;
            if (y - h < cr.yMin + 12f) y = local.y + h + 14f;

            x = Mathf.Clamp(x, cr.xMin + 12f, cr.xMax - w - 12f);
            y = Mathf.Clamp(y, cr.yMin + h + 12f, cr.yMax - 12f);

            _rootRt.anchoredPosition = new Vector2(x, y);
        }
    }

    /// <summary>
    /// 挂载到任意 UI 元素上即可启用悬浮说明提示。
    /// </summary>
    public sealed class WafuTooltipTrigger : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public string Title = string.Empty;
        public string Body = string.Empty;

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (WafuTooltipSystem.Instance != null)
            {
                WafuTooltipSystem.Instance.Show(Title, Body, eventData.position);
            }
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (WafuTooltipSystem.Instance != null)
            {
                WafuTooltipSystem.Instance.Hide();
            }
        }

        private void OnDisable()
        {
            if (WafuTooltipSystem.Instance != null)
            {
                WafuTooltipSystem.Instance.Hide();
            }
        }
    }
}
