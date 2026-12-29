using System.Collections.Generic;
using UnityEngine;

namespace Nindoryu.Presentation.Greybox
{
    /// <summary>
    /// 零美术依赖 IMGUI 灰盒主题与 2D 绘制原语缓存（自动清理纹理，兼容团结引擎 2022.3 LTS / Unity 6）。
    /// </summary>
    public sealed class GreyboxGuiStyles
    {
        public readonly Color BgPanel = new Color(0.11f, 0.12f, 0.15f, 0.96f);
        public readonly Color BgCard = new Color(0.16f, 0.18f, 0.22f, 0.98f);
        public readonly Color BgInset = new Color(0.09f, 0.10f, 0.13f, 1.0f);
        public readonly Color Accent = new Color(0.24f, 0.51f, 0.96f, 1.0f);
        public readonly Color AccentWarm = new Color(0.95f, 0.62f, 0.18f, 1.0f);
        public readonly Color Good = new Color(0.22f, 0.78f, 0.45f, 1.0f);
        public readonly Color Bad = new Color(0.90f, 0.29f, 0.29f, 1.0f);
        public readonly Color TextMain = new Color(0.94f, 0.95f, 0.97f, 1.0f);
        public readonly Color TextMuted = new Color(0.68f, 0.72f, 0.79f, 1.0f);
        public readonly Color Border = new Color(0.27f, 0.30f, 0.37f, 1.0f);

        public readonly Color[] CountryColors =
        {
            new Color(0.31f, 0.62f, 0.98f, 1.0f),
            new Color(0.24f, 0.77f, 0.55f, 1.0f),
            new Color(0.95f, 0.66f, 0.22f, 1.0f),
            new Color(0.73f, 0.45f, 0.96f, 1.0f),
            new Color(0.93f, 0.38f, 0.42f, 1.0f)
        };

        public GUIStyle PanelStyle { get; private set; }
        public GUIStyle CardStyle { get; private set; }
        public GUIStyle HeaderStyle { get; private set; }
        public GUIStyle SubHeaderStyle { get; private set; }
        public GUIStyle LabelStyle { get; private set; }
        public GUIStyle MutedStyle { get; private set; }
        public GUIStyle ButtonStyle { get; private set; }
        public GUIStyle ActiveButtonStyle { get; private set; }
        public GUIStyle SmallButtonStyle { get; private set; }

        private readonly List<Texture2D> _textures = new List<Texture2D>();
        private Texture2D _whiteTex;
        private bool _initialized;

        public void EnsureInitialized()
        {
            if (_initialized) return;
            _initialized = true;

            _whiteTex = MakeTex(Color.white);
            Texture2D panelTex = MakeTex(BgPanel);
            Texture2D cardTex = MakeTex(BgCard);
            Texture2D btnTex = MakeTex(new Color(0.21f, 0.24f, 0.30f, 1.0f));
            Texture2D btnHoverTex = MakeTex(new Color(0.27f, 0.31f, 0.39f, 1.0f));
            Texture2D activeTex = MakeTex(Accent);

            PanelStyle = new GUIStyle(GUI.skin.box)
            {
                normal = { background = panelTex, textColor = TextMain },
                padding = new RectOffset(10, 10, 10, 10),
                border = new RectOffset(1, 1, 1, 1)
            };

            CardStyle = new GUIStyle(GUI.skin.box)
            {
                normal = { background = cardTex, textColor = TextMain },
                padding = new RectOffset(8, 8, 8, 8),
                margin = new RectOffset(0, 0, 2, 4)
            };

            HeaderStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 15,
                fontStyle = FontStyle.Bold,
                normal = { textColor = TextMain }
            };

            SubHeaderStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 13,
                fontStyle = FontStyle.Bold,
                normal = { textColor = TextMain }
            };

            LabelStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                wordWrap = true,
                normal = { textColor = TextMain }
            };

            MutedStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 11,
                wordWrap = true,
                normal = { textColor = TextMuted }
            };

            ButtonStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = 12,
                padding = new RectOffset(8, 8, 4, 4),
                normal = { background = btnTex, textColor = TextMain },
                hover = { background = btnHoverTex, textColor = TextMain },
                active = { background = activeTex, textColor = Color.white }
            };

            ActiveButtonStyle = new GUIStyle(ButtonStyle)
            {
                fontStyle = FontStyle.Bold,
                normal = { background = activeTex, textColor = Color.white },
                hover = { background = activeTex, textColor = Color.white }
            };

            SmallButtonStyle = new GUIStyle(ButtonStyle)
            {
                fontSize = 11,
                padding = new RectOffset(6, 6, 3, 3)
            };
        }

        public void DrawSolidRect(Rect rect, Color color)
        {
            if (_whiteTex == null) return;
            Color prev = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, _whiteTex);
            GUI.color = prev;
        }

        public void DrawOutlineRect(Rect rect, Color color, float thickness)
        {
            DrawSolidRect(new Rect(rect.x, rect.y, rect.width, thickness), color);
            DrawSolidRect(new Rect(rect.x, rect.yMax - thickness, rect.width, thickness), color);
            DrawSolidRect(new Rect(rect.x, rect.y, thickness, rect.height), color);
            DrawSolidRect(new Rect(rect.xMax - thickness, rect.y, thickness, rect.height), color);
        }

        public void DrawLine(Vector2 a, Vector2 b, Color color, float width)
        {
            if (_whiteTex == null) return;
            Vector2 delta = b - a;
            float len = delta.magnitude;
            if (len < 0.5f) return;

            Matrix4x4 prevMatrix = GUI.matrix;
            Color prevColor = GUI.color;
            float angle = Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg;

            GUI.color = color;
            GUIUtility.RotateAroundPivot(angle, a);
            GUI.DrawTexture(new Rect(a.x, a.y - (width * 0.5f), len, width), _whiteTex);
            GUI.matrix = prevMatrix;
            GUI.color = prevColor;
        }

        public void DrawBar(Rect rect, float ratio, Color fillColor)
        {
            DrawSolidRect(rect, BgInset);
            float clamped = Mathf.Clamp01(ratio);
            if (clamped > 0f)
            {
                DrawSolidRect(new Rect(rect.x, rect.y, rect.width * clamped, rect.height), fillColor);
            }
        }

        public void Dispose()
        {
            for (int i = 0; i < _textures.Count; i++)
            {
                if (_textures[i] != null)
                {
                    Object.Destroy(_textures[i]);
                }
            }
            _textures.Clear();
            _whiteTex = null;
            _initialized = false;
        }

        private Texture2D MakeTex(Color col)
        {
            Texture2D tex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            tex.SetPixel(0, 0, col);
            tex.Apply();
            tex.hideFlags = HideFlags.HideAndDontSave;
            _textures.Add(tex);
            return tex;
        }
    }
}
