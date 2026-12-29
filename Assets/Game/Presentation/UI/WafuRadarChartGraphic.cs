using UnityEngine;
using UnityEngine.UI;

namespace Nindoryu.Presentation.UI
{
    /// <summary>
    /// 纯 UGUI 矢量六维能力雷达图（MaskableGraphic，零贴图锯齿）。
    /// 支持三层暗墨参考蛛网、六向轴线、半透明填充多边形、鎏金描边与顶点圆点。
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class WafuRadarChartGraphic : MaskableGraphic
    {
        public Color WebColor = new Color(0.773f, 0.647f, 0.416f, 0.22f);
        public Color FillColor = new Color(0.773f, 0.647f, 0.416f, 0.28f);
        public Color OutlineColor = new Color(0.773f, 0.647f, 0.416f, 0.92f);
        public Color DotColor = new Color(0.898f, 0.910f, 0.929f, 1.0f);

        private readonly float[] _values = { 0.5f, 0.5f, 0.5f, 0.5f, 0.5f, 0.5f };

        public void SetValues(float v0, float v1, float v2, float v3, float v4, float v5)
        {
            _values[0] = Mathf.Clamp01(v0);
            _values[1] = Mathf.Clamp01(v1);
            _values[2] = Mathf.Clamp01(v2);
            _values[3] = Mathf.Clamp01(v3);
            _values[4] = Mathf.Clamp01(v4);
            _values[5] = Mathf.Clamp01(v5);
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect r = rectTransform.rect;
            Vector2 center = r.center;
            float radius = Mathf.Min(r.width, r.height) * 0.40f;
            if (radius < 12f) return;

            const int sides = 6;
            Vector2[] dirs = new Vector2[sides];
            for (int i = 0; i < sides; i++)
            {
                // 顶点从正上方顺时针展开
                float angle = Mathf.PI * 0.5f - (i * Mathf.PI * 2f / sides);
                dirs[i] = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            }

            // 1. 三层同心六边形参考网
            float[] rings = { 0.34f, 0.67f, 1.0f };
            for (int k = 0; k < rings.Length; k++)
            {
                float rr = radius * rings[k];
                float thick = k == rings.Length - 1 ? 1.4f : 1.0f;
                for (int i = 0; i < sides; i++)
                {
                    Vector2 a = center + dirs[i] * rr;
                    Vector2 b = center + dirs[(i + 1) % sides] * rr;
                    AddLine(vh, a, b, thick, WebColor);
                }
            }

            // 2. 六向中心轴线
            for (int i = 0; i < sides; i++)
            {
                AddLine(vh, center, center + dirs[i] * radius, 1.0f, WebColor);
            }

            // 3. 数据多边形填充
            Vector2[] pts = new Vector2[sides];
            for (int i = 0; i < sides; i++)
            {
                pts[i] = center + dirs[i] * (radius * Mathf.Max(0.08f, _values[i]));
            }

            int cIdx = vh.currentVertCount;
            vh.AddVert(center, FillColor, Vector2.zero);
            for (int i = 0; i < sides; i++)
            {
                vh.AddVert(pts[i], FillColor, Vector2.zero);
            }
            for (int i = 0; i < sides; i++)
            {
                vh.AddTriangle(cIdx, cIdx + 1 + i, cIdx + 1 + ((i + 1) % sides));
            }

            // 4. 描边与顶点高光圆点
            for (int i = 0; i < sides; i++)
            {
                AddLine(vh, pts[i], pts[(i + 1) % sides], 2.0f, OutlineColor);
            }
            for (int i = 0; i < sides; i++)
            {
                AddQuad(vh, pts[i], 3.2f, DotColor);
            }
        }

        private static void AddLine(VertexHelper vh, Vector2 a, Vector2 b, float thickness, Color color)
        {
            Vector2 dir = (b - a);
            float len = dir.magnitude;
            if (len < 0.001f) return;
            Vector2 perp = new Vector2(-dir.y, dir.x) * (thickness * 0.5f / len);

            int idx = vh.currentVertCount;
            vh.AddVert(a - perp, color, Vector2.zero);
            vh.AddVert(a + perp, color, Vector2.zero);
            vh.AddVert(b + perp, color, Vector2.zero);
            vh.AddVert(b - perp, color, Vector2.zero);
            vh.AddTriangle(idx, idx + 1, idx + 2);
            vh.AddTriangle(idx + 2, idx + 3, idx);
        }

        private static void AddQuad(VertexHelper vh, Vector2 center, float size, Color color)
        {
            float h = size * 0.5f;
            int idx = vh.currentVertCount;
            vh.AddVert(center + new Vector2(-h, -h), color, Vector2.zero);
            vh.AddVert(center + new Vector2(-h, h), color, Vector2.zero);
            vh.AddVert(center + new Vector2(h, h), color, Vector2.zero);
            vh.AddVert(center + new Vector2(h, -h), color, Vector2.zero);
            vh.AddTriangle(idx, idx + 1, idx + 2);
            vh.AddTriangle(idx + 2, idx + 3, idx);
        }
    }
}
