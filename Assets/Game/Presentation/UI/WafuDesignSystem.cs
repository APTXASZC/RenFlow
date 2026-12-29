using System;
using System.Collections.Generic;
using Nindoryu.Domain.Characters;
using Nindoryu.Domain.NinjaArts;
using UnityEngine;

namespace Nindoryu.Presentation.UI
{
    /// <summary>
    /// 《忍道流 / 忍界模拟器》东方暗黑幻想统一色板规范。
    /// 遵循低饱和层次与克制鎏金/朱砂强调，杜绝廉价高饱和发光与网页后台观感。
    /// </summary>
    public static class WafuPalette
    {
        // 核心层级色阶（Tonal Elevation）
        public static readonly Color BgCanvas = Hex("#0B1018");      // 主背景
        public static readonly Color BgSecondary = Hex("#111B29");   // 次级背景（顶栏/侧栏/立绘底座）
        public static readonly Color BgPanel = Hex("#172334");       // 面板背景
        public static readonly Color BgElevated = Hex("#202E40");    // 浮层背景（悬浮行/输入框/提示）
        public static readonly Color BgInset = Hex("#0E1622");       // 深凹槽（进度条底轨/棋盘底色）
        public static readonly Color BgHover = Hex("#26364B");

        // 语义强调色
        public static readonly Color AccentGold = Hex("#C5A56A");
        public static readonly Color AccentGoldDim = new Color(0.773f, 0.647f, 0.416f, 0.16f);
        public static readonly Color AccentVermilion = Hex("#C65D55");
        public static readonly Color AccentVermilionDim = new Color(0.776f, 0.365f, 0.333f, 0.18f);
        public static readonly Color GoodJade = Hex("#49A68A");
        public static readonly Color GoodJadeDim = new Color(0.286f, 0.651f, 0.541f, 0.16f);
        public static readonly Color MysticViolet = Hex("#9277C8");
        public static readonly Color MysticVioletDim = new Color(0.573f, 0.467f, 0.784f, 0.18f);
        public static readonly Color ChakraBlue = Hex("#4F86C6");
        public static readonly Color ChakraBlueDim = new Color(0.310f, 0.525f, 0.776f, 0.18f);
        public static readonly Color WarnAmber = Hex("#D69E4E");
        public static readonly Color BadCrimson = Hex("#C65D55");

        // 文字色阶
        public static readonly Color TextPrimary = Hex("#E5E8ED");
        public static readonly Color TextSecondary = Hex("#9AA8BA");
        public static readonly Color TextMuted = Hex("#68778C");

        // 克制细线（避免重边框堆积）
        public static readonly Color Hairline = new Color(0.773f, 0.647f, 0.416f, 0.16f);
        public static readonly Color BorderSubtle = new Color(0.604f, 0.659f, 0.729f, 0.15f);
        public static readonly Color BorderGold = new Color(0.773f, 0.647f, 0.416f, 0.50f);
        public static readonly Color BorderVermilion = new Color(0.776f, 0.365f, 0.333f, 0.56f);

        // 兼容别名（使大地图与战棋视图自动继承统一视觉体系）
        public static readonly Color BgTopBar = BgSecondary;
        public static readonly Color BgRail = BgSecondary;
        public static readonly Color BgCard = BgPanel;
        public static readonly Color BgCardElevated = BgElevated;
        public static readonly Color AccentVermilionDark = Hex("#7A3530");
        public static readonly Color BadCrimsonDim = AccentVermilionDim;
        public static readonly Color VioletMystic = MysticViolet;

        public static readonly Color[] CountryColors =
        {
            Hex("#C65D55"), // 火/炎（朱砂）
            Hex("#49A68A"), // 风/岚（翡翠）
            Hex("#9277C8"), // 雷/霆（灵紫）
            Hex("#C5A56A"), // 土/岩（鎏金土）
            Hex("#4F86C6")  // 水/潮（海青）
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

        public static Color GetElementColor(ChakraElement element)
        {
            switch (element)
            {
                case ChakraElement.Flame: return AccentVermilion;
                case ChakraElement.Gale: return GoodJade;
                case ChakraElement.Thunder: return MysticViolet;
                case ChakraElement.Earth: return AccentGold;
                case ChakraElement.Tide: return ChakraBlue;
                default: return TextSecondary;
            }
        }

        public static Color GetRankColor(SkillRank rank)
        {
            switch (rank)
            {
                case SkillRank.S: return AccentVermilion;
                case SkillRank.A: return AccentGold;
                case SkillRank.B: return MysticViolet;
                case SkillRank.C: return ChakraBlue;
                case SkillRank.D: return GoodJade;
                default: return TextSecondary;
            }
        }

        public static Color GetPowerRankColor(PowerRank rank)
        {
            if (rank >= PowerRank.S) return AccentGold;
            if (rank >= PowerRank.A) return AccentVermilion;
            if (rank >= PowerRank.B) return MysticViolet;
            if (rank >= PowerRank.C) return ChakraBlue;
            return TextSecondary;
        }
    }

    /// <summary>
    /// 统一字号与排版规范。
    /// </summary>
    public static class WafuType
    {
        public const int H1 = 26;
        public const int H2 = 20;
        public const int H3 = 16;
        public const int Body = 14;
        public const int Label = 13;
        public const int Caption = 12;
        public const int Micro = 11;
    }

    /// <summary>
    /// 统一间距与控件尺寸规范。
    /// </summary>
    public static class WafuSpace
    {
        public const int PadLg = 16;
        public const int PadMd = 12;
        public const int PadSm = 8;
        public const float GapLg = 14f;
        public const float GapMd = 10f;
        public const float GapSm = 6f;
        public const float BtnLg = 36f;
        public const float BtnMd = 32f;
        public const float BtnSm = 28f;
    }

    /// <summary>
    /// 统一几何语义图标枚举。
    /// </summary>
    public enum WafuIconId
    {
        Hero = 0,
        Missions = 1,
        Clan = 2,
        Village = 3,
        Map = 4,
        Battle = 5,
        History = 6,
        Body = 7,
        Agility = 8,
        Mind = 9,
        Perception = 10,
        Chakra = 11,
        Control = 12,
        Attack = 13,
        Defense = 14,
        Flame = 15,
        Gale = 16,
        Thunder = 17,
        Earth = 18,
        Tide = 19,
        Scroll = 20,
        Fist = 21,
        Illusion = 22,
        Special = 23
    }

    /// <summary>
    /// 程序化抗锯齿单色矢量风格图标库（32×32 白色遮罩 Sprite，通过 Image.color 染色，统一托管销毁）。
    /// </summary>
    public sealed class WafuIconFactory : IDisposable
    {
        private const int Size = 32;
        private readonly Dictionary<WafuIconId, Sprite> _cache = new Dictionary<WafuIconId, Sprite>();
        private readonly List<UnityEngine.Object> _owned = new List<UnityEngine.Object>();
        private bool _disposed;

        public Sprite Get(WafuIconId id)
        {
            if (_cache.TryGetValue(id, out Sprite existing))
            {
                return existing;
            }
            Sprite sp = Generate(id);
            _cache[id] = sp;
            return sp;
        }

        public Sprite GetForElement(ChakraElement element)
        {
            switch (element)
            {
                case ChakraElement.Flame: return Get(WafuIconId.Flame);
                case ChakraElement.Gale: return Get(WafuIconId.Gale);
                case ChakraElement.Thunder: return Get(WafuIconId.Thunder);
                case ChakraElement.Earth: return Get(WafuIconId.Earth);
                case ChakraElement.Tide: return Get(WafuIconId.Tide);
                default: return Get(WafuIconId.Chakra);
            }
        }

        public Sprite GetForSkillType(SkillType type)
        {
            switch (type)
            {
                case SkillType.Taijutsu:
                case SkillType.BasicAttack:
                    return Get(WafuIconId.Fist);
                case SkillType.Genjutsu:
                    return Get(WafuIconId.Illusion);
                case SkillType.Medical:
                case SkillType.Tactical:
                    return Get(WafuIconId.Special);
                default:
                    return Get(WafuIconId.Scroll);
            }
        }

        private Sprite Generate(WafuIconId id)
        {
            Texture2D tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
            tex.hideFlags = HideFlags.HideAndDontSave;
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;

            Color32[] px = new Color32[Size * Size];
            float c = Size * 0.5f;

            for (int y = 0; y < Size; y++)
            {
                for (int x = 0; x < Size; x++)
                {
                    float nx = (x + 0.5f - c) / (Size * 0.5f); // -1..1
                    float ny = (y + 0.5f - c) / (Size * 0.5f); // -1..1
                    float a = SampleGlyphAlpha(id, nx, ny);
                    byte ab = (byte)Mathf.RoundToInt(Mathf.Clamp01(a) * 255f);
                    px[y * Size + x] = new Color32(255, 255, 255, ab);
                }
            }

            tex.SetPixels32(px);
            tex.Apply(false, true);
            Sprite sp = Sprite.Create(tex, new Rect(0, 0, Size, Size), new Vector2(0.5f, 0.5f), 100f);
            sp.hideFlags = HideFlags.HideAndDontSave;
            _owned.Add(tex);
            _owned.Add(sp);
            return sp;
        }

        private static float SampleGlyphAlpha(WafuIconId id, float x, float y)
        {
            switch (id)
            {
                case WafuIconId.Hero:
                {
                    float head = SdfCircle(x, y - 0.30f, 0.28f);
                    float shoulders = Mathf.Max(SdfCircle(x, y + 0.52f, 0.62f), -y - 0.68f);
                    return AA(Mathf.Min(head, shoulders));
                }
                case WafuIconId.Missions:
                case WafuIconId.Scroll:
                {
                    float body = SdfBox(x, y, 0.44f, 0.52f);
                    float topBar = SdfBox(x, y - 0.56f, 0.58f, 0.11f);
                    float botBar = SdfBox(x, y + 0.56f, 0.58f, 0.11f);
                    float cut1 = SdfBox(x, y - 0.16f, 0.26f, 0.06f);
                    float cut2 = SdfBox(x, y + 0.12f, 0.26f, 0.06f);
                    float d = Mathf.Min(Mathf.Min(body, topBar), botBar);
                    return Mathf.Clamp01(AA(d) - Mathf.Max(AA(cut1), AA(cut2)));
                }
                case WafuIconId.Clan:
                {
                    float outer = Mathf.Abs(x) + Mathf.Abs(y) - 0.72f;
                    float inner = Mathf.Abs(x) + Mathf.Abs(y) - 0.38f;
                    float core = SdfCircle(x, y, 0.16f);
                    return AA(Mathf.Min(Mathf.Max(outer, -inner), core));
                }
                case WafuIconId.Village:
                {
                    // 鸟居剪影
                    float beam1 = SdfBox(x, y - 0.48f, 0.74f, 0.10f);
                    float beam2 = SdfBox(x, y - 0.16f, 0.58f, 0.08f);
                    float pillarL = SdfBox(x + 0.36f, y + 0.12f, 0.09f, 0.54f);
                    float pillarR = SdfBox(x - 0.36f, y + 0.12f, 0.09f, 0.54f);
                    float plaque = SdfBox(x, y - 0.32f, 0.09f, 0.14f);
                    return AA(Mathf.Min(Mathf.Min(beam1, beam2), Mathf.Min(Mathf.Min(pillarL, pillarR), plaque)));
                }
                case WafuIconId.Map:
                case WafuIconId.Perception:
                {
                    // 罗盘/星芒
                    float ring = Mathf.Abs(SdfCircle(x, y, 0.68f)) - 0.06f;
                    float star = Mathf.Min(SdfDiamond(x, y, 0.14f, 0.58f), SdfDiamond(x, y, 0.58f, 0.14f));
                    return AA(Mathf.Min(ring, star));
                }
                case WafuIconId.Battle:
                case WafuIconId.Attack:
                {
                    float d1 = SdfSegment(x, y, -0.58f, -0.58f, 0.58f, 0.58f, 0.09f);
                    float d2 = SdfSegment(x, y, 0.58f, -0.58f, -0.58f, 0.58f, 0.09f);
                    return AA(Mathf.Min(d1, d2));
                }
                case WafuIconId.History:
                {
                    float cover = SdfBox(x, y, 0.50f, 0.62f);
                    float inner = SdfBox(x - 0.04f, y, 0.36f, 0.48f);
                    float spine = SdfBox(x + 0.38f, y, 0.08f, 0.62f);
                    float lines = Mathf.Min(SdfBox(x - 0.04f, y - 0.18f, 0.22f, 0.05f), SdfBox(x - 0.04f, y + 0.08f, 0.22f, 0.05f));
                    return AA(Mathf.Min(Mathf.Min(Mathf.Max(cover, -inner), spine), lines));
                }
                case WafuIconId.Body:
                case WafuIconId.Defense:
                {
                    float top = SdfBox(x, y - 0.20f, 0.54f, 0.34f);
                    float tip = Mathf.Abs(x) * 1.15f - (y + 0.68f);
                    float shield = Mathf.Min(top, Mathf.Max(tip, y - 0.10f));
                    return AA(shield);
                }
                case WafuIconId.Agility:
                case WafuIconId.Thunder:
                {
                    float seg1 = SdfSegment(x, y, 0.14f, 0.68f, -0.34f, 0.02f, 0.11f);
                    float seg2 = SdfSegment(x, y, -0.34f, 0.02f, 0.20f, 0.02f, 0.10f);
                    float seg3 = SdfSegment(x, y, 0.20f, 0.02f, -0.18f, -0.68f, 0.11f);
                    return AA(Mathf.Min(seg1, Mathf.Min(seg2, seg3)));
                }
                case WafuIconId.Mind:
                case WafuIconId.Illusion:
                {
                    float eyeTop = SdfCircle(x, y + 0.45f, 0.84f);
                    float eyeBot = SdfCircle(x, y - 0.45f, 0.84f);
                    float almond = Mathf.Max(eyeTop, eyeBot);
                    float iris = Mathf.Abs(SdfCircle(x, y, 0.24f)) - 0.06f;
                    float pupil = SdfCircle(x, y, 0.10f);
                    float outline = Mathf.Abs(almond) - 0.07f;
                    return AA(Mathf.Min(outline, Mathf.Min(iris, pupil)));
                }
                case WafuIconId.Chakra:
                case WafuIconId.Tide:
                {
                    float outer = SdfCircle(x, y + 0.12f, 0.48f);
                    float tip = SdfSegment(x, y, 0f, 0.68f, -0.32f, 0.06f, 0.12f);
                    float tip2 = SdfSegment(x, y, 0f, 0.68f, 0.32f, 0.06f, 0.12f);
                    float fill = Mathf.Min(outer, Mathf.Min(tip, tip2));
                    float inner = SdfCircle(x + 0.10f, y + 0.08f, 0.12f);
                    return Mathf.Clamp01(AA(fill) - AA(inner) * 0.6f);
                }
                case WafuIconId.Control:
                {
                    float r1 = Mathf.Abs(SdfCircle(x, y, 0.62f)) - 0.07f;
                    float r2 = Mathf.Abs(SdfCircle(x, y, 0.34f)) - 0.07f;
                    float dot = SdfCircle(x, y, 0.12f);
                    return AA(Mathf.Min(r1, Mathf.Min(r2, dot)));
                }
                case WafuIconId.Flame:
                {
                    float baseBall = SdfCircle(x, y + 0.20f, 0.44f);
                    float topL = SdfSegment(x, y, -0.10f, 0.64f, -0.34f, 0.0f, 0.14f);
                    float topR = SdfSegment(x, y, -0.02f, 0.64f, 0.32f, -0.04f, 0.15f);
                    float flame = Mathf.Min(baseBall, Mathf.Min(topL, topR));
                    float core = SdfCircle(x, y + 0.24f, 0.18f);
                    return Mathf.Clamp01(AA(flame) - AA(core) * 0.72f);
                }
                case WafuIconId.Gale:
                {
                    float w1 = SdfSegment(x, y, -0.60f, 0.28f, 0.48f, 0.28f, 0.08f);
                    float w2 = SdfSegment(x, y, -0.44f, 0.0f, 0.62f, 0.0f, 0.08f);
                    float w3 = SdfSegment(x, y, -0.60f, -0.28f, 0.32f, -0.28f, 0.08f);
                    return AA(Mathf.Min(w1, Mathf.Min(w2, w3)));
                }
                case WafuIconId.Earth:
                {
                    float m1 = SdfDiamond(x + 0.16f, y + 0.16f, 0.50f, 0.60f);
                    float m2 = SdfDiamond(x - 0.28f, y + 0.28f, 0.36f, 0.44f);
                    float d = Mathf.Max(Mathf.Min(m1, m2), -y - 0.58f);
                    return AA(d);
                }
                case WafuIconId.Fist:
                {
                    float body = SdfBox(x, y + 0.10f, 0.46f, 0.38f);
                    float thumb = SdfBox(x - 0.30f, y - 0.22f, 0.16f, 0.16f);
                    return AA(Mathf.Min(body, thumb));
                }
                case WafuIconId.Special:
                default:
                {
                    // 六角印记
                    float r = Mathf.Max(Mathf.Abs(x) * 0.866f + Mathf.Abs(y) * 0.5f, Mathf.Abs(y)) - 0.64f;
                    float cut = SdfCircle(x, y, 0.22f);
                    return AA(Mathf.Max(r, -cut));
                }
            }
        }

        private static float AA(float sdf)
        {
            return Mathf.Clamp01(0.5f - sdf * 8f);
        }

        private static float SdfCircle(float x, float y, float r)
        {
            return Mathf.Sqrt(x * x + y * y) - r;
        }

        private static float SdfBox(float x, float y, float hx, float hy)
        {
            float dx = Mathf.Abs(x) - hx;
            float dy = Mathf.Abs(y) - hy;
            return Mathf.Sqrt(Mathf.Max(dx, 0f) * Mathf.Max(dx, 0f) + Mathf.Max(dy, 0f) * Mathf.Max(dy, 0f)) + Mathf.Min(Mathf.Max(dx, dy), 0f);
        }

        private static float SdfDiamond(float x, float y, float rx, float ry)
        {
            return (Mathf.Abs(x) / rx + Mathf.Abs(y) / ry - 1f) * Mathf.Min(rx, ry);
        }

        private static float SdfSegment(float px, float py, float ax, float ay, float bx, float by, float r)
        {
            float pax = px - ax;
            float pay = py - ay;
            float bax = bx - ax;
            float bay = by - ay;
            float h = Mathf.Clamp01((pax * bax + pay * bay) / Mathf.Max(0.0001f, bax * bax + bay * bay));
            float dx = pax - bax * h;
            float dy = pay - bay * h;
            return Mathf.Sqrt(dx * dx + dy * dy) - r;
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            for (int i = 0; i < _owned.Count; i++)
            {
                if (_owned[i] != null)
                {
                    UnityEngine.Object.Destroy(_owned[i]);
                }
            }
            _owned.Clear();
            _cache.Clear();
        }
    }
}
