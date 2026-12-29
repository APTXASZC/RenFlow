using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Nindoryu.Presentation.UI
{
    /// <summary>
    /// 极克制的立绘呼吸微动（模拟活体半身立绘质感，不干扰布局与裁切）。
    /// </summary>
    public sealed class WafuPortraitBreath : MonoBehaviour
    {
        public float ScaleAmplitude = 0.008f;
        public float SwayPixels = 2.2f;
        public float Speed = 1.35f;

        private RectTransform _rt;
        private Vector2 _baseAnchoredPos;
        private bool _initialized;

        private void OnEnable()
        {
            _rt = GetComponent<RectTransform>();
            if (!_initialized && _rt != null)
            {
                _baseAnchoredPos = _rt.anchoredPosition;
                _initialized = true;
            }
        }

        private void Update()
        {
            if (_rt == null) return;
            float t = Time.unscaledTime * Speed;
            float s = 1f + Mathf.Sin(t) * ScaleAmplitude;
            _rt.localScale = new Vector3(s, s, 1f);
            _rt.anchoredPosition = _baseAnchoredPos + new Vector2(0f, Mathf.Sin(t * 0.9f) * SwayPixels);
        }
    }

    /// <summary>
    /// 屏幕背景漂浮的极克制暗金微尘/水墨余烬粒子层（零 GC 更新，低对比不抢焦点）。
    /// </summary>
    public sealed class WafuAmbientMotes : MonoBehaviour
    {
        private struct Mote
        {
            public RectTransform Rt;
            public Image Img;
            public float X;
            public float Y;
            public float SpeedY;
            public float DriftAmp;
            public float Phase;
            public float BaseAlpha;
        }

        private readonly List<Mote> _motes = new List<Mote>();
        private RectTransform _container;

        public void Initialize(WafuUiFactory ui, int count = 22)
        {
            _container = GetComponent<RectTransform>();
            _motes.Clear();

            for (int i = 0; i < count; i++)
            {
                // 确定性种子分布（无需 Random.Shared）
                uint hash = (uint)(i * 2654435761u + 17u);
                float nx = ((hash & 0xFFFFu) / 65535f);
                float ny = (((hash >> 16) & 0xFFFFu) / 65535f);
                float sz = Mathf.Lerp(3f, 7f, (i % 5) / 4f);
                bool warm = i % 3 != 0;
                Color col = warm ? WafuPalette.AccentGold : WafuPalette.AccentVermilion;
                float baseA = Mathf.Lerp(0.08f, 0.24f, (i % 4) / 3f);

                Image img = ui.CreatePanel(transform, "Mote_" + i, WafuPalette.WithAlpha(col, baseA), ui.CircleSprite, false, false);
                RectTransform rt = img.rectTransform;
                rt.anchorMin = new Vector2(0f, 0f);
                rt.anchorMax = new Vector2(0f, 0f);
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = new Vector2(sz, sz);

                _motes.Add(new Mote
                {
                    Rt = rt,
                    Img = img,
                    X = nx,
                    Y = ny,
                    SpeedY = Mathf.Lerp(0.008f, 0.022f, (i % 7) / 6f),
                    DriftAmp = Mathf.Lerp(0.004f, 0.015f, (i % 5) / 4f),
                    Phase = i * 1.13f,
                    BaseAlpha = baseA
                });
            }
        }

        private void Update()
        {
            if (_container == null || _motes.Count == 0) return;
            Rect r = _container.rect;
            if (r.width < 10f || r.height < 10f) return;

            float dt = Time.unscaledDeltaTime;
            float t = Time.unscaledTime;
            for (int i = 0; i < _motes.Count; i++)
            {
                Mote m = _motes[i];
                m.Y += m.SpeedY * dt;
                if (m.Y > 1.04f)
                {
                    m.Y = -0.04f;
                }
                float px = (m.X + Mathf.Sin(t * 0.55f + m.Phase) * m.DriftAmp) * r.width;
                float py = m.Y * r.height;
                m.Rt.anchoredPosition = new Vector2(px, py);

                float fade = Mathf.Sin(Mathf.Clamp01(m.Y) * Mathf.PI);
                Color c = m.Img.color;
                c.a = m.BaseAlpha * fade;
                m.Img.color = c;
                _motes[i] = m;
            }
        }
    }
}
