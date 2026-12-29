using System;
using Nindoryu.Application.Presentation;
using UnityEngine;

namespace Nindoryu.Presentation.Portraits
{
    /// <summary>
    /// 程序化和风纸娃娃立绘渲染器（256×320 Texture2D）。
    /// 严格消费只读 PortraitAppearanceDescriptor，实时合成背景光环、发色发型、觉醒瞳色、服饰护额与叛忍划痕。
    /// 复用单张纹理缓冲，避免频繁刷新造成显存泄漏。
    /// </summary>
    public sealed class ProceduralPortraitRenderer : IDisposable
    {
        public const int Width = 256;
        public const int Height = 320;

        private readonly Texture2D _texture;
        private readonly Color32[] _buffer;
        private bool _disposed;

        public Texture2D Texture => _texture;

        public ProceduralPortraitRenderer()
        {
            _texture = new Texture2D(Width, Height, TextureFormat.RGBA32, false);
            _texture.hideFlags = HideFlags.HideAndDontSave;
            _texture.filterMode = FilterMode.Bilinear;
            _texture.wrapMode = TextureWrapMode.Clamp;
            _buffer = new Color32[Width * Height];
        }

        public Texture2D RenderPortrait(PortraitAppearanceDescriptor desc)
        {
            if (_disposed) throw new ObjectDisposedException(nameof(ProceduralPortraitRenderer));
            if (desc == null) return _texture;

            Color hairColor = ParseHex(desc.HairColorHex, new Color(0.18f, 0.20f, 0.28f));
            bool isElder = string.Equals(desc.BodyBuildTag, "Elder", StringComparison.Ordinal);
            bool isChild = string.Equals(desc.BodyBuildTag, "Child", StringComparison.Ordinal);
            if (isElder)
            {
                hairColor = Color.Lerp(hairColor, new Color(0.84f, 0.86f, 0.90f), 0.52f);
            }

            Color auraColor = ResolveAuraColor(desc.AuraEffectTag);
            bool hasAura = !string.Equals(desc.AuraEffectTag, "None", StringComparison.Ordinal) && !string.IsNullOrEmpty(desc.AuraEffectTag);
            Color outfitMain = ResolveOutfitColor(desc.OutfitTag);
            Color outfitTrim = ResolveOutfitTrim(desc.OutfitTag, auraColor);
            Color eyeColor = ResolveEyeColor(desc.EyeStyleTag, auraColor);

            float cx = Width * 0.5f;
            float headCy = isChild ? 186f : 196f;
            float headRx = isChild ? 44f : 42f;
            float headRy = isChild ? 48f : 52f;
            float shoulderTopY = isChild ? 128f : 134f;
            float shoulderHalfW = isChild ? 78f : 96f;

            // 1. 背景渐变与和风圆形纹章 + 查克拉光环
            Color bgTop = new Color(0.08f, 0.10f, 0.16f, 1f);
            Color bgBot = new Color(0.04f, 0.05f, 0.08f, 1f);
            for (int y = 0; y < Height; y++)
            {
                float vt = (float)y / (Height - 1);
                Color baseCol = Color.Lerp(bgBot, bgTop, vt);
                for (int x = 0; x < Width; x++)
                {
                    float dx = x - cx;
                    float dy = y - 190f;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);

                    Color c = baseCol;
                    // 柔光环
                    float halo = Mathf.Exp(-(dist * dist) / (hasAura ? 9200f : 14000f));
                    c = Color.Lerp(c, hasAura ? auraColor : new Color(0.55f, 0.45f, 0.28f), halo * (hasAura ? 0.42f : 0.16f));

                    // 和风圆环纹章
                    float ringDist = Mathf.Abs(dist - 88f);
                    if (ringDist < 2.4f)
                    {
                        float ra = Mathf.Clamp01(1f - ringDist / 2.4f);
                        c = Color.Lerp(c, hasAura ? auraColor : new Color(0.78f, 0.61f, 0.33f), ra * 0.36f);
                    }
                    float outerRing = Mathf.Abs(dist - 96f);
                    if (outerRing < 1.2f)
                    {
                        float ra = Mathf.Clamp01(1f - outerRing / 1.2f);
                        c = Color.Lerp(c, new Color(0.78f, 0.61f, 0.33f), ra * 0.22f);
                    }

                    // 淡淡斜线光斑（水墨氛围）
                    if (hasAura)
                    {
                        float wave = Mathf.Sin((x * 0.09f) + (y * 0.05f) + (desc.VisualSeed % 17)) * 0.5f + 0.5f;
                        float edgeFade = Mathf.Clamp01(1f - dist / 145f);
                        c = Color.Lerp(c, auraColor, wave * edgeFade * 0.12f);
                    }

                    _buffer[y * Width + x] = c;
                }
            }

            // 2. 后发剪影（依据发型索引）
            int hairVariant = Mathf.Abs(desc.HairStyleIndex) % 6;
            Color hairDark = Color.Lerp(hairColor, Color.black, 0.35f);
            Color hairLight = Color.Lerp(hairColor, Color.white, 0.26f);

            if (hairVariant == 1 || hairVariant == 3 || hairVariant == 4)
            {
                // 长发/披肩侧发
                DrawEllipse(cx, 178f, 56f, 78f, hairDark, 1f);
                DrawEllipse(cx - 42f, 138f, 20f, 54f, hairDark, 1f);
                DrawEllipse(cx + 42f, 138f, 20f, 54f, hairDark, 1f);
            }
            if (hairVariant == 2)
            {
                // 高马尾
                DrawEllipse(cx + 38f, 256f, 28f, 16f, hairDark, 1f);
                DrawEllipse(cx + 58f, 232f, 14f, 40f, hairDark, 1f);
            }

            // 3. 躯干与服饰（高领/斗篷/上忍马甲）
            bool isRogue = string.Equals(desc.OutfitTag, "RogueCloak", StringComparison.Ordinal);
            bool isLeader = string.Equals(desc.OutfitTag, "ClanLeaderRobes", StringComparison.Ordinal);
            for (int y = 0; y <= (int)shoulderTopY + 12; y++)
            {
                float ny = Mathf.Clamp01(y / shoulderTopY);
                float halfW = Mathf.Lerp(shoulderHalfW + 18f, shoulderHalfW * 0.42f, Mathf.Pow(ny, 2.3f));
                for (int x = 0; x < Width; x++)
                {
                    float dx = Mathf.Abs(x - cx);
                    if (dx > halfW) continue;

                    float edge = Mathf.Clamp01((halfW - dx) * 0.7f);
                    float light = Mathf.Clamp01(1f - dx / (halfW + 12f) * 0.45f);
                    Color c = Color.Lerp(outfitMain * 0.72f, outfitMain * 1.12f, light);

                    // 领口 V 线 / 金边 / 叛忍红云纹饰
                    if (dx < 26f && y > 40f && y < 126f)
                    {
                        float vLine = Mathf.Abs(dx - (y - 54f) * 0.36f);
                        if (vLine < 3.2f)
                        {
                            c = Color.Lerp(c, outfitTrim, 0.92f);
                        }
                    }

                    // 叛忍高立领红衬
                    if (isRogue && y > 96f && dx < 44f && dx > 20f)
                    {
                        c = Color.Lerp(c, new Color(0.84f, 0.24f, 0.20f), 0.75f);
                    }
                    // 族长金边披肩
                    if (isLeader && Mathf.Abs(dx - halfW * 0.65f) < 4.5f)
                    {
                        c = Color.Lerp(c, new Color(0.88f, 0.70f, 0.38f), 0.85f);
                    }

                    BlendPixel(x, y, c, edge);
                }
            }

            // 4. 颈部与脸部轮廓
            Color skin = isElder ? new Color(0.89f, 0.81f, 0.75f) : new Color(0.95f, 0.85f, 0.78f);
            Color skinShadow = new Color(0.76f, 0.62f, 0.56f);
            DrawRectRounded(cx - 17f, 118f, 34f, 44f, 8f, skinShadow);
            DrawEllipse(cx, headCy, headRx, headRy, skin, 1f);
            // 下巴阴影弧
            DrawEllipse(cx, headCy - 38f, 26f, 16f, skinShadow, 0.28f);

            // 腮侧淡墨阴影与耳部
            DrawEllipse(cx - headRx + 1f, headCy - 4f, 7f, 13f, skinShadow, 0.9f);
            DrawEllipse(cx + headRx - 1f, headCy - 4f, 7f, 13f, skinShadow, 0.9f);

            // 5. 眉毛、眼睛（含血继觉醒特殊瞳纹）与鼻口
            float eyeY = headCy - 2f;
            DrawEye(cx - 17f, eyeY, eyeColor, desc.EyeStyleTag);
            DrawEye(cx + 17f, eyeY, eyeColor, desc.EyeStyleTag);

            // 眉毛
            DrawLine(cx - 28f, eyeY + 12f, cx - 7f, eyeY + 10f, hairDark, 2.5f);
            DrawLine(cx + 7f, eyeY + 10f, cx + 28f, eyeY + 12f, hairDark, 2.5f);

            // 鼻影与神态微弧嘴
            DrawLine(cx, eyeY - 7f, cx - 2f, eyeY - 16f, skinShadow, 1.4f);
            DrawLine(cx - 9f, eyeY - 26f, cx + 9f, eyeY - 26f, new Color(0.55f, 0.34f, 0.32f), 1.6f);

            // 6. 护额与叛忍划痕
            bool showHeadband = !string.Equals(desc.HeadbandTag, "None", StringComparison.Ordinal);
            bool isSlashed = string.Equals(desc.HeadbandTag, "SlashedHeadband", StringComparison.Ordinal);
            if (showHeadband)
            {
                Color cloth = isRogue ? new Color(0.16f, 0.13f, 0.16f) : new Color(0.14f, 0.20f, 0.30f);
                DrawRectRounded(cx - 46f, headCy + 19f, 92f, 18f, 4f, cloth);
                // 金属铭牌
                DrawRectRounded(cx - 25f, headCy + 20f, 50f, 16f, 3f, new Color(0.68f, 0.72f, 0.78f));
                DrawRectRounded(cx - 23f, headCy + 22f, 46f, 12f, 2f, new Color(0.52f, 0.56f, 0.64f));
                DrawLine(cx - 22f, headCy + 32f, cx + 22f, headCy + 32f, new Color(0.88f, 0.91f, 0.96f), 1.2f);
                // 铭牌中心微纹
                DrawEllipse(cx, headCy + 28f, 5f, 3.5f, isRogue ? new Color(0.84f, 0.24f, 0.20f) : auraColor, 0.7f);
                if (isSlashed)
                {
                    DrawLine(cx - 18f, headCy + 22f, cx + 18f, headCy + 34f, new Color(0.12f, 0.08f, 0.08f), 2.8f);
                    DrawLine(cx - 18f, headCy + 21f, cx + 18f, headCy + 33f, new Color(0.88f, 0.22f, 0.20f), 1.1f);
                }
            }

            // 7. 前额碎发与发顶轮廓
            DrawHairCrownAndBangs(cx, headCy, hairColor, hairLight, hairDark, hairVariant, desc.VisualSeed);

            // 8. 觉醒血继纹章 / 通灵角标发光点
            if (!string.IsNullOrEmpty(desc.BloodlineCrestId))
            {
                DrawEllipse(Width - 26f, Height - 26f, 10f, 10f, auraColor, 0.9f);
                DrawEllipse(Width - 26f, Height - 26f, 5f, 5f, Color.white, 0.9f);
            }
            if (!string.IsNullOrEmpty(desc.SummonBadgeId))
            {
                DrawEllipse(26f, Height - 26f, 9f, 9f, new Color(0.88f, 0.70f, 0.40f), 0.9f);
                DrawEllipse(26f, Height - 26f, 4.5f, 4.5f, new Color(0.15f, 0.12f, 0.08f), 0.9f);
            }

            // 9. 细腻内框与底部金线
            Color frameGold = new Color(0.78f, 0.61f, 0.33f);
            for (int x = 0; x < Width; x++)
            {
                BlendPixel(x, 0, frameGold, 0.75f);
                BlendPixel(x, 1, frameGold, 0.45f);
                BlendPixel(x, 2, hasAura ? auraColor : frameGold, 0.35f);
                BlendPixel(x, Height - 1, frameGold, 0.45f);
            }
            for (int y = 0; y < Height; y++)
            {
                BlendPixel(0, y, frameGold, 0.35f);
                BlendPixel(Width - 1, y, frameGold, 0.35f);
            }

            _texture.SetPixels32(_buffer);
            _texture.Apply(false, false);
            return _texture;
        }

        private void DrawHairCrownAndBangs(float cx, float headCy, Color hair, Color highlight, Color dark, int variant, int seed)
        {
            // 发顶基础冠部
            DrawEllipse(cx, headCy + 42f, 49f, 28f, hair, 1f);
            DrawEllipse(cx - 38f, headCy + 16f, 16f, 34f, hair, 1f);
            DrawEllipse(cx + 38f, headCy + 16f, 16f, 34f, hair, 1f);

            // 顶部尖刺发簇
            int spikes = variant == 0 || variant == 5 ? 7 : 5;
            for (int i = 0; i < spikes; i++)
            {
                float t = spikes > 1 ? (float)i / (spikes - 1) : 0.5f;
                float bx = cx + Mathf.Lerp(-44f, 44f, t);
                float jitter = (((seed >> (i % 8)) & 3) - 1.5f) * 4f;
                float tipY = headCy + 76f + (1f - Mathf.Abs(t - 0.5f) * 1.4f) * 18f + jitter;
                DrawTriangle(bx - 15f, headCy + 40f, bx + 15f, headCy + 40f, bx + (t - 0.5f) * 24f, tipY, i % 2 == 0 ? hair : dark);
            }

            // 前额刘海
            int bangs = variant == 4 ? 4 : 5;
            for (int i = 0; i < bangs; i++)
            {
                float t = bangs > 1 ? (float)i / (bangs - 1) : 0.5f;
                float bx = cx + Mathf.Lerp(-32f, 32f, t);
                float tipY = headCy + (i == 2 ? 12f : 16f) + ((variant == 4 && i == 2) ? 10f : 0f);
                DrawTriangle(bx - 11f, headCy + 46f, bx + 11f, headCy + 46f, bx + (t - 0.5f) * 8f, tipY, i % 2 == 0 ? hair : dark);
            }

            // 高光发丝
            DrawLine(cx - 24f, headCy + 54f, cx - 6f, headCy + 58f, highlight, 2.2f);
            DrawLine(cx + 8f, headCy + 58f, cx + 26f, headCy + 53f, highlight, 2.2f);
        }

        private void DrawEye(float ex, float ey, Color iris, string styleTag)
        {
            // 眼白
            DrawEllipse(ex, ey, 11.5f, 6.8f, new Color(0.96f, 0.96f, 0.98f), 1f);
            // 虹膜
            DrawEllipse(ex, ey, 6.2f, 6.0f, iris, 1f);
            // 特殊血继瞳纹
            if (string.Equals(styleTag, "StarPupil", StringComparison.Ordinal))
            {
                DrawLine(ex - 4.5f, ey, ex + 4.5f, ey, Color.white, 1.3f);
                DrawLine(ex, ey - 4.5f, ex, ey + 4.5f, Color.white, 1.3f);
            }
            else if (string.Equals(styleTag, "CrimsonIris", StringComparison.Ordinal))
            {
                DrawEllipse(ex, ey, 3.2f, 3.2f, new Color(0.14f, 0.03f, 0.03f), 1f);
                DrawEllipse(ex - 3.6f, ey + 2.2f, 1.3f, 1.3f, new Color(0.12f, 0.02f, 0.02f), 1f);
            }
            else
            {
                DrawEllipse(ex, ey, 2.8f, 3.0f, new Color(0.06f, 0.07f, 0.11f), 1f);
            }

            // 眼神高光
            DrawEllipse(ex - 2.3f, ey + 2.4f, 1.9f, 1.9f, Color.white, 0.95f);
            // 上眼睑墨线
            DrawLine(ex - 12f, ey + 4.2f, ex + 12f, ey + 4.2f, new Color(0.08f, 0.07f, 0.10f), 2.4f);
        }

        private void DrawEllipse(float cx, float cy, float rx, float ry, Color col, float alpha)
        {
            int minX = Mathf.Max(0, Mathf.FloorToInt(cx - rx - 1f));
            int maxX = Mathf.Min(Width - 1, Mathf.CeilToInt(cx + rx + 1f));
            int minY = Mathf.Max(0, Mathf.FloorToInt(cy - ry - 1f));
            int maxY = Mathf.Min(Height - 1, Mathf.CeilToInt(cy + ry + 1f));

            for (int y = minY; y <= maxY; y++)
            {
                float dy = (y - cy) / ry;
                for (int x = minX; x <= maxX; x++)
                {
                    float dx = (x - cx) / rx;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    if (d <= 1.05f)
                    {
                        float aa = Mathf.Clamp01((1.05f - d) * 10f) * alpha;
                        BlendPixel(x, y, col, aa);
                    }
                }
            }
        }

        private void DrawRectRounded(float x0, float y0, float w, float h, float r, Color col)
        {
            int minX = Mathf.Max(0, Mathf.FloorToInt(x0 - 1f));
            int maxX = Mathf.Min(Width - 1, Mathf.CeilToInt(x0 + w + 1f));
            int minY = Mathf.Max(0, Mathf.FloorToInt(y0 - 1f));
            int maxY = Mathf.Min(Height - 1, Mathf.CeilToInt(y0 + h + 1f));
            float cx = x0 + w * 0.5f;
            float cy = y0 + h * 0.5f;
            float ihw = Mathf.Max(0f, w * 0.5f - r);
            float ihh = Mathf.Max(0f, h * 0.5f - r);

            for (int y = minY; y <= maxY; y++)
            {
                for (int x = minX; x <= maxX; x++)
                {
                    float dx = Mathf.Max(0f, Mathf.Abs(x - cx) - ihw);
                    float dy = Mathf.Max(0f, Mathf.Abs(y - cy) - ihh);
                    float d = Mathf.Sqrt(dx * dx + dy * dy) - r;
                    if (d < 0.7f)
                    {
                        BlendPixel(x, y, col, Mathf.Clamp01(0.7f - d));
                    }
                }
            }
        }

        private void DrawLine(float x0, float y0, float x1, float y1, Color col, float thickness)
        {
            int minX = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(x0, x1) - thickness - 1f));
            int maxX = Mathf.Min(Width - 1, Mathf.CeilToInt(Mathf.Max(x0, x1) + thickness + 1f));
            int minY = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(y0, y1) - thickness - 1f));
            int maxY = Mathf.Min(Height - 1, Mathf.CeilToInt(Mathf.Max(y0, y1) + thickness + 1f));

            float vx = x1 - x0;
            float vy = y1 - y0;
            float lenSq = vx * vx + vy * vy;
            if (lenSq < 0.001f) return;
            float halfT = thickness * 0.5f;

            for (int y = minY; y <= maxY; y++)
            {
                for (int x = minX; x <= maxX; x++)
                {
                    float t = Mathf.Clamp01(((x - x0) * vx + (y - y0) * vy) / lenSq);
                    float px = x0 + vx * t;
                    float py = y0 + vy * t;
                    float d = Mathf.Sqrt((x - px) * (x - px) + (y - py) * (y - py));
                    if (d < halfT + 0.8f)
                    {
                        BlendPixel(x, y, col, Mathf.Clamp01((halfT + 0.8f - d)));
                    }
                }
            }
        }

        private void DrawTriangle(float ax, float ay, float bx, float by, float cx, float cy, Color col)
        {
            int minX = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(ax, Mathf.Min(bx, cx))));
            int maxX = Mathf.Min(Width - 1, Mathf.CeilToInt(Mathf.Max(ax, Mathf.Max(bx, cx))));
            int minY = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(ay, Mathf.Min(by, cy))));
            int maxY = Mathf.Min(Height - 1, Mathf.CeilToInt(Mathf.Max(ay, Mathf.Max(by, cy))));

            for (int y = minY; y <= maxY; y++)
            {
                for (int x = minX; x <= maxX; x++)
                {
                    float s1 = (bx - ax) * (y - ay) - (by - ay) * (x - ax);
                    float s2 = (cx - bx) * (y - by) - (cy - by) * (x - bx);
                    float s3 = (ax - cx) * (y - cy) - (ay - cy) * (x - cx);
                    bool hasNeg = (s1 < 0f) || (s2 < 0f) || (s3 < 0f);
                    bool hasPos = (s1 > 0f) || (s2 > 0f) || (s3 > 0f);
                    if (!(hasNeg && hasPos))
                    {
                        BlendPixel(x, y, col, 1f);
                    }
                }
            }
        }

        private void BlendPixel(int x, int y, Color src, float alpha)
        {
            if (x < 0 || x >= Width || y < 0 || y >= Height || alpha <= 0.001f) return;
            int idx = y * Width + x;
            Color32 dst = _buffer[idx];
            float inv = 1f - alpha;
            byte r = (byte)Mathf.RoundToInt(Mathf.Clamp01(dst.r / 255f * inv + src.r * alpha) * 255f);
            byte g = (byte)Mathf.RoundToInt(Mathf.Clamp01(dst.g / 255f * inv + src.g * alpha) * 255f);
            byte b = (byte)Mathf.RoundToInt(Mathf.Clamp01(dst.b / 255f * inv + src.b * alpha) * 255f);
            _buffer[idx] = new Color32(r, g, b, 255);
        }

        private static Color ParseHex(string hex, Color fallback)
        {
            if (!string.IsNullOrEmpty(hex) && ColorUtility.TryParseHtmlString(hex, out Color c))
            {
                c.a = 1f;
                return c;
            }
            return fallback;
        }

        private static Color ResolveAuraColor(string auraTag)
        {
            if (string.IsNullOrEmpty(auraTag)) return new Color(0.24f, 0.52f, 0.96f);
            if (auraTag.Contains("Flame")) return new Color(0.88f, 0.30f, 0.22f);
            if (auraTag.Contains("Gale")) return new Color(0.20f, 0.72f, 0.50f);
            if (auraTag.Contains("Thunder")) return new Color(0.65f, 0.48f, 0.92f);
            if (auraTag.Contains("Earth")) return new Color(0.82f, 0.58f, 0.26f);
            if (auraTag.Contains("Tide")) return new Color(0.24f, 0.62f, 0.94f);
            return new Color(0.86f, 0.68f, 0.36f);
        }

        private static Color ResolveOutfitColor(string outfitTag)
        {
            switch (outfitTag)
            {
                case "RogueCloak": return new Color(0.11f, 0.09f, 0.12f);
                case "ClanLeaderRobes": return new Color(0.22f, 0.14f, 0.16f);
                case "JoninVest": return new Color(0.18f, 0.27f, 0.23f);
                case "CivilianGarb": return new Color(0.28f, 0.27f, 0.25f);
                default: return new Color(0.14f, 0.18f, 0.26f);
            }
        }

        private static Color ResolveOutfitTrim(string outfitTag, Color aura)
        {
            if (string.Equals(outfitTag, "RogueCloak", StringComparison.Ordinal)) return new Color(0.84f, 0.25f, 0.22f);
            if (string.Equals(outfitTag, "ClanLeaderRobes", StringComparison.Ordinal)) return new Color(0.88f, 0.70f, 0.38f);
            return Color.Lerp(aura, new Color(0.86f, 0.72f, 0.44f), 0.5f);
        }

        private static Color ResolveEyeColor(string eyeTag, Color aura)
        {
            switch (eyeTag)
            {
                case "StarPupil": return new Color(0.72f, 0.52f, 0.98f);
                case "CrimsonIris": return new Color(0.88f, 0.20f, 0.20f);
                case "FrostIris": return new Color(0.32f, 0.84f, 0.96f);
                case "ThunderIris": return new Color(0.95f, 0.80f, 0.26f);
                default: return Color.Lerp(aura, new Color(0.32f, 0.54f, 0.84f), 0.4f);
            }
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            if (_texture != null)
            {
                UnityEngine.Object.Destroy(_texture);
            }
        }
    }
}
