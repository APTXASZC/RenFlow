using System;
using Nindoryu.Application.Presentation;
using UnityEngine;

namespace Nindoryu.Presentation.Portraits
{
    /// <summary>
    /// 东方暗黑幻想风格程序化半身立绘渲染器（384×512 高精度 3:4 Texture2D）。
    /// 严格消费只读 PortraitAppearanceDescriptor，实时合成水墨元素雾气、家纹环阵、
    /// 分层光影服饰、多段头发、觉醒血继瞳纹、金属护额与底部无缝暗墨渐隐。
    /// 复用单张纹理缓冲，避免频繁刷新造成显存泄漏。
    /// </summary>
    public sealed class ProceduralPortraitRenderer : IDisposable
    {
        public const int Width = 384;
        public const int Height = 512;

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

            Color hairColor = ParseHex(desc.HairColorHex, new Color(0.16f, 0.19f, 0.27f));
            bool isElder = string.Equals(desc.BodyBuildTag, "Elder", StringComparison.Ordinal);
            bool isChild = string.Equals(desc.BodyBuildTag, "Child", StringComparison.Ordinal);
            if (isElder)
            {
                hairColor = Color.Lerp(hairColor, new Color(0.84f, 0.86f, 0.90f), 0.56f);
            }

            Color auraColor = ResolveAuraColor(desc.AuraEffectTag);
            bool hasAura = !string.Equals(desc.AuraEffectTag, "None", StringComparison.Ordinal) && !string.IsNullOrEmpty(desc.AuraEffectTag);
            Color outfitMain = ResolveOutfitColor(desc.OutfitTag);
            Color outfitTrim = ResolveOutfitTrim(desc.OutfitTag, auraColor);
            Color eyeColor = ResolveEyeColor(desc.EyeStyleTag, auraColor);
            Color gold = new Color(0.773f, 0.647f, 0.416f);

            float cx = Width * 0.5f;
            float s = Width / 256f; // 1.5x 缩放基准
            float headCy = (isChild ? 202f : 212f) * s;
            float headRx = (isChild ? 44f : 42f) * s;
            float headRy = (isChild ? 48f : 52f) * s;
            float shoulderTopY = (isChild ? 142f : 148f) * s;
            float shoulderHalfW = (isChild ? 84f : 104f) * s;

            // 1. 东方水墨雾气背景 + 克制家纹环阵
            Color bgTop = new Color(0.055f, 0.086f, 0.133f, 1f);
            Color bgMid = new Color(0.043f, 0.063f, 0.098f, 1f);
            Color bgBot = new Color(0.067f, 0.106f, 0.161f, 1f);
            int seedMod = Mathf.Abs(desc.VisualSeed) % 19;

            for (int y = 0; y < Height; y++)
            {
                float vt = (float)y / (Height - 1);
                Color baseCol = vt > 0.35f ? Color.Lerp(bgMid, bgTop, (vt - 0.35f) / 0.65f) : Color.Lerp(bgBot, bgMid, vt / 0.35f);
                for (int x = 0; x < Width; x++)
                {
                    float dx = x - cx;
                    float dy = y - 208f * s;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    Color c = baseCol;

                    // 克制水墨光晕（不过度发光）
                    float mist = Mathf.Exp(-(dist * dist) / (hasAura ? 26000f : 34000f));
                    Color mistCol = hasAura ? auraColor : gold;
                    c = Color.Lerp(c, mistCol, mist * (hasAura ? 0.24f : 0.09f));

                    // 斜向水墨笔触氛围
                    float inkWave = Mathf.Sin((x * 0.032f) + (y * 0.018f) + seedMod) * 0.5f + 0.5f;
                    float inkMask = Mathf.Clamp01(1f - dist / (190f * s));
                    c = Color.Lerp(c, hasAura ? Color.Lerp(bgMid, auraColor, 0.45f) : new Color(0.11f, 0.16f, 0.24f), inkWave * inkMask * 0.18f);

                    // 传统双环家纹线条
                    float r1 = Mathf.Abs(dist - 94f * s);
                    if (r1 < 1.8f)
                    {
                        float a = Mathf.Clamp01(1f - r1 / 1.8f) * 0.28f;
                        c = Color.Lerp(c, hasAura ? Color.Lerp(gold, auraColor, 0.45f) : gold, a);
                    }
                    float r2 = Mathf.Abs(dist - 106f * s);
                    if (r2 < 1.1f)
                    {
                        float a = Mathf.Clamp01(1f - r2 / 1.1f) * 0.16f;
                        c = Color.Lerp(c, gold, a);
                    }

                    // 细微漂浮灵尘
                    if (hasAura && (((x * 13 + y * 31 + seedMod) & 1023) == 0))
                    {
                        c = Color.Lerp(c, auraColor, 0.45f);
                    }

                    _buffer[y * Width + x] = c;
                }
            }

            // 2. 背景细斜光影（克制东方屏风分割感）
            DrawLine(28f, Height - 32f, 118f, Height - 122f, gold, 1.4f, 0.12f);
            DrawLine(Width - 28f, 165f, Width - 120f, 255f, gold, 1.2f, 0.10f);

            // 3. 后发剪影（分层体积感）
            int hairVariant = Mathf.Abs(desc.HairStyleIndex) % 6;
            Color hairDark = Color.Lerp(hairColor, Color.black, 0.40f);
            Color hairMid = hairColor;
            Color hairLight = Color.Lerp(hairColor, new Color(0.95f, 0.92f, 0.88f), 0.28f);

            if (hairVariant == 1 || hairVariant == 3 || hairVariant == 4)
            {
                DrawEllipse(cx, 194f * s, 58f * s, 82f * s, hairDark, 1f);
                DrawEllipse(cx - 44f * s, 146f * s, 21f * s, 62f * s, hairDark, 1f);
                DrawEllipse(cx + 44f * s, 146f * s, 21f * s, 62f * s, hairDark, 1f);
            }
            if (hairVariant == 2)
            {
                DrawEllipse(cx + 40f * s, 268f * s, 30f * s, 16f * s, hairDark, 1f);
                DrawEllipse(cx + 62f * s, 240f * s, 16f * s, 44f * s, hairDark, 1f);
            }

            // 4. 半身躯干与分层服饰（肩甲/羽织/高领/披风）
            bool isRogue = string.Equals(desc.OutfitTag, "RogueCloak", StringComparison.Ordinal);
            bool isLeader = string.Equals(desc.OutfitTag, "ClanLeaderRobes", StringComparison.Ordinal);
            bool isJonin = string.Equals(desc.OutfitTag, "JoninVest", StringComparison.Ordinal);

            for (int y = 0; y <= (int)(shoulderTopY + 14f * s); y++)
            {
                float ny = Mathf.Clamp01(y / shoulderTopY);
                float halfW = Mathf.Lerp(shoulderHalfW + 22f * s, shoulderHalfW * 0.40f, Mathf.Pow(ny, 2.2f));
                for (int x = 0; x < Width; x++)
                {
                    float dx = x - cx;
                    float adx = Mathf.Abs(dx);
                    if (adx > halfW) continue;

                    float edge = Mathf.Clamp01((halfW - adx) * 0.55f);
                    // 左侧主光、右侧微冷阴影营造立体半身感
                    float dirLight = Mathf.Clamp01(0.55f - dx / (halfW * 2.1f));
                    float fold = Mathf.Sin(dx * 0.09f) * 0.06f;
                    Color c = Color.Lerp(outfitMain * 0.62f, outfitMain * 1.18f, Mathf.Clamp01(dirLight + fold));

                    // 肩部边缘高光
                    if (ny > 0.78f && adx > halfW * 0.45f)
                    {
                        c = Color.Lerp(c, hasAura ? Color.Lerp(outfitTrim, auraColor, 0.3f) : new Color(0.75f, 0.78f, 0.86f), 0.16f);
                    }

                    // 领口 V 型交襟
                    if (adx < 30f * s && y > 38f * s && y < 142f * s)
                    {
                        float vLine = Mathf.Abs(adx - (y - 60f * s) * 0.36f);
                        if (vLine < 3.6f * s)
                        {
                            c = Color.Lerp(c, outfitTrim, 0.90f);
                        }
                    }

                    // 叛忍立领红衬与暗纹
                    if (isRogue && y > 106f * s && adx < 48f * s && adx > 20f * s)
                    {
                        c = Color.Lerp(c, new Color(0.776f, 0.365f, 0.333f), 0.78f);
                    }
                    // 族长金边礼装肩纹
                    if (isLeader && Mathf.Abs(adx - halfW * 0.64f) < 4.5f * s)
                    {
                        c = Color.Lerp(c, gold, 0.82f);
                    }
                    // 上忍马甲分缝与口袋线条
                    if (isJonin && y > 40f * s && y < 108f * s && Mathf.Abs(adx - 32f * s) < 2.2f)
                    {
                        c = Color.Lerp(c, new Color(0.10f, 0.14f, 0.12f), 0.65f);
                    }

                    BlendPixel(x, y, c, edge);
                }
            }

            // 5. 颈部与脸部轮廓（细腻瓷白/微暖肤色与下颌立体阴影）
            Color skin = isElder ? new Color(0.88f, 0.80f, 0.74f) : new Color(0.95f, 0.86f, 0.79f);
            Color skinShadow = new Color(0.74f, 0.60f, 0.54f);
            Color skinRim = new Color(0.99f, 0.94f, 0.90f);

            DrawRectRounded(cx - 17f * s, 130f * s, 34f * s, 50f * s, 8f * s, skinShadow);
            DrawEllipse(cx, headCy, headRx, headRy, skin, 1f);
            // 脸侧轻柔受光
            DrawEllipse(cx - 12f * s, headCy + 8f * s, headRx * 0.55f, headRy * 0.55f, skinRim, 0.16f);
            // 右侧与下颌阴影
            DrawEllipse(cx + 18f * s, headCy - 18f * s, 26f * s, 28f * s, skinShadow, 0.14f);
            DrawEllipse(cx, headCy - 38f * s, 26f * s, 15f * s, skinShadow, 0.24f);

            // 耳部
            DrawEllipse(cx - headRx + 1f * s, headCy - 4f * s, 7f * s, 13f * s, skinShadow, 0.90f);
            DrawEllipse(cx + headRx - 1f * s, headCy - 4f * s, 7f * s, 13f * s, skinShadow, 0.90f);

            // 6. 眉眼鼻口（精致二次元和风五官）
            float eyeY = headCy - 2f * s;
            DrawEye(cx - 17f * s, eyeY, eyeColor, desc.EyeStyleTag, s);
            DrawEye(cx + 17f * s, eyeY, eyeColor, desc.EyeStyleTag, s);

            DrawLine(cx - 28f * s, eyeY + 13f * s, cx - 7f * s, eyeY + 10.5f * s, hairDark, 2.8f, 0.94f);
            DrawLine(cx + 7f * s, eyeY + 10.5f * s, cx + 28f * s, eyeY + 13f * s, hairDark, 2.8f, 0.94f);

            // 鼻影与薄唇
            DrawLine(cx, eyeY - 7f * s, cx - 2.2f * s, eyeY - 17f * s, skinShadow, 1.8f, 0.85f);
            DrawLine(cx - 9f * s, eyeY - 27f * s, cx + 9f * s, eyeY - 27f * s, new Color(0.55f, 0.34f, 0.32f), 2.1f, 0.9f);

            // 7. 护额（拉丝金属铭牌 + 铆钉 + 叛忍划痕）
            bool showHeadband = !string.Equals(desc.HeadbandTag, "None", StringComparison.Ordinal);
            bool isSlashed = string.Equals(desc.HeadbandTag, "SlashedHeadband", StringComparison.Ordinal);
            if (showHeadband)
            {
                Color cloth = isRogue ? new Color(0.14f, 0.11f, 0.14f) : new Color(0.12f, 0.18f, 0.27f);
                DrawRectRounded(cx - 46f * s, headCy + 19f * s, 92f * s, 18f * s, 4f * s, cloth);
                DrawRectRounded(cx - 25f * s, headCy + 20f * s, 50f * s, 16f * s, 3f * s, new Color(0.68f, 0.72f, 0.78f));
                DrawRectRounded(cx - 23f * s, headCy + 22f * s, 46f * s, 12f * s, 2f * s, new Color(0.46f, 0.51f, 0.59f));
                DrawLine(cx - 22f * s, headCy + 32f * s, cx + 22f * s, headCy + 32f * s, new Color(0.88f, 0.91f, 0.96f), 1.5f, 0.8f);
                // 两侧小铆钉
                DrawEllipse(cx - 20f * s, headCy + 28f * s, 1.5f * s, 1.5f * s, new Color(0.84f, 0.87f, 0.92f), 0.9f);
                DrawEllipse(cx + 20f * s, headCy + 28f * s, 1.5f * s, 1.5f * s, new Color(0.84f, 0.87f, 0.92f), 0.9f);
                // 中心徽记
                DrawEllipse(cx, headCy + 28f * s, 4.8f * s, 3.3f * s, isRogue ? new Color(0.776f, 0.365f, 0.333f) : (hasAura ? auraColor : gold), 0.8f);
                if (isSlashed)
                {
                    DrawLine(cx - 19f * s, headCy + 22f * s, cx + 19f * s, headCy + 34f * s, new Color(0.08f, 0.05f, 0.06f), 3.6f, 0.96f);
                    DrawLine(cx - 19f * s, headCy + 21f * s, cx + 19f * s, headCy + 33f * s, new Color(0.78f, 0.32f, 0.29f), 1.4f, 0.85f);
                }
            }

            // 8. 多段前发与顶发高光
            DrawHairCrownAndBangs(cx, headCy, hairMid, hairLight, hairDark, hairVariant, desc.VisualSeed, s);

            // 9. 底部无缝暗墨渐隐（让名称、身份与状态自然漂浮在立绘下半部，消除生硬矩形切割）
            Color vigTarget = new Color(0.067f, 0.106f, 0.161f, 1f);
            int vigHeight = Mathf.RoundToInt(Height * 0.26f);
            for (int y = 0; y < vigHeight; y++)
            {
                float t = 1f - ((float)y / vigHeight);
                float alpha = t * t * 0.96f;
                for (int x = 0; x < Width; x++)
                {
                    BlendPixel(x, y, vigTarget, alpha);
                }
            }

            _texture.SetPixels32(_buffer);
            _texture.Apply(false, false);
            return _texture;
        }

        private void DrawHairCrownAndBangs(float cx, float headCy, Color hair, Color highlight, Color dark, int variant, int seed, float s)
        {
            DrawEllipse(cx, headCy + 42f * s, 50f * s, 29f * s, hair, 1f);
            DrawEllipse(cx - 38f * s, headCy + 16f * s, 16f * s, 36f * s, hair, 1f);
            DrawEllipse(cx + 38f * s, headCy + 16f * s, 16f * s, 36f * s, hair, 1f);

            int spikes = variant == 0 || variant == 5 ? 7 : 5;
            for (int i = 0; i < spikes; i++)
            {
                float t = spikes > 1 ? (float)i / (spikes - 1) : 0.5f;
                float bx = cx + Mathf.Lerp(-44f, 44f, t) * s;
                float jitter = (((seed >> (i % 8)) & 3) - 1.5f) * 4f * s;
                float tipY = headCy + (76f + (1f - Mathf.Abs(t - 0.5f) * 1.4f) * 18f) * s + jitter;
                DrawTriangle(bx - 16f * s, headCy + 40f * s, bx + 16f * s, headCy + 40f * s, bx + (t - 0.5f) * 24f * s, tipY, i % 2 == 0 ? hair : dark);
            }

            int bangs = variant == 4 ? 4 : 5;
            for (int i = 0; i < bangs; i++)
            {
                float t = bangs > 1 ? (float)i / (bangs - 1) : 0.5f;
                float bx = cx + Mathf.Lerp(-32f, 32f, t) * s;
                float tipY = headCy + (i == 2 ? 12f : 16f) * s + ((variant == 4 && i == 2) ? 10f * s : 0f);
                DrawTriangle(bx - 11f * s, headCy + 46f * s, bx + 11f * s, headCy + 46f * s, bx + (t - 0.5f) * 8f * s, tipY, i % 2 == 0 ? hair : dark);
            }

            // 克制发顶天使环高光
            DrawLine(cx - 25f * s, headCy + 54f * s, cx - 6f * s, headCy + 59f * s, highlight, 2.8f, 0.78f);
            DrawLine(cx + 8f * s, headCy + 59f * s, cx + 26f * s, headCy + 53f * s, highlight, 2.5f, 0.65f);
        }

        private void DrawEye(float ex, float ey, Color iris, string styleTag, float s)
        {
            DrawEllipse(ex, ey, 11.5f * s, 6.8f * s, new Color(0.95f, 0.96f, 0.98f), 1f);
            DrawEllipse(ex, ey, 6.4f * s, 6.1f * s, iris, 1f);
            DrawEllipse(ex, ey - 2.0f * s, 4.4f * s, 2.8f * s, Color.Lerp(iris, Color.white, 0.35f), 0.45f);

            if (string.Equals(styleTag, "StarPupil", StringComparison.Ordinal))
            {
                DrawLine(ex - 4.8f * s, ey, ex + 4.8f * s, ey, Color.white, 1.5f, 0.95f);
                DrawLine(ex, ey - 4.8f * s, ex, ey + 4.8f * s, Color.white, 1.5f, 0.95f);
            }
            else if (string.Equals(styleTag, "CrimsonIris", StringComparison.Ordinal))
            {
                DrawEllipse(ex, ey, 3.2f * s, 3.2f * s, new Color(0.14f, 0.03f, 0.03f), 1f);
                DrawEllipse(ex - 3.6f * s, ey + 2.2f * s, 1.4f * s, 1.4f * s, new Color(0.12f, 0.02f, 0.02f), 1f);
            }
            else
            {
                DrawEllipse(ex, ey, 2.9f * s, 3.1f * s, new Color(0.05f, 0.07f, 0.11f), 1f);
            }

            DrawEllipse(ex - 2.4f * s, ey + 2.5f * s, 2.0f * s, 2.0f * s, Color.white, 0.95f);
            DrawLine(ex - 12.5f * s, ey + 4.3f * s, ex + 12.5f * s, ey + 4.3f * s, new Color(0.08f, 0.07f, 0.10f), 3.1f, 0.98f);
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

        private void DrawLine(float x0, float y0, float x1, float y1, Color col, float thickness, float alpha = 1f)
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
                        BlendPixel(x, y, col, Mathf.Clamp01(halfT + 0.8f - d) * alpha);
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
            if (string.IsNullOrEmpty(auraTag)) return new Color(0.31f, 0.53f, 0.78f);
            if (auraTag.Contains("Flame")) return new Color(0.776f, 0.365f, 0.333f);
            if (auraTag.Contains("Gale")) return new Color(0.286f, 0.651f, 0.541f);
            if (auraTag.Contains("Thunder")) return new Color(0.573f, 0.467f, 0.784f);
            if (auraTag.Contains("Earth")) return new Color(0.773f, 0.647f, 0.416f);
            if (auraTag.Contains("Tide")) return new Color(0.310f, 0.525f, 0.776f);
            return new Color(0.773f, 0.647f, 0.416f);
        }

        private static Color ResolveOutfitColor(string outfitTag)
        {
            switch (outfitTag)
            {
                case "RogueCloak": return new Color(0.11f, 0.10f, 0.13f);
                case "ClanLeaderRobes": return new Color(0.20f, 0.15f, 0.17f);
                case "JoninVest": return new Color(0.16f, 0.23f, 0.21f);
                case "CivilianGarb": return new Color(0.24f, 0.24f, 0.26f);
                default: return new Color(0.13f, 0.18f, 0.26f);
            }
        }

        private static Color ResolveOutfitTrim(string outfitTag, Color aura)
        {
            if (string.Equals(outfitTag, "RogueCloak", StringComparison.Ordinal)) return new Color(0.776f, 0.365f, 0.333f);
            if (string.Equals(outfitTag, "ClanLeaderRobes", StringComparison.Ordinal)) return new Color(0.773f, 0.647f, 0.416f);
            return Color.Lerp(aura, new Color(0.773f, 0.647f, 0.416f), 0.55f);
        }

        private static Color ResolveEyeColor(string eyeTag, Color aura)
        {
            switch (eyeTag)
            {
                case "StarPupil": return new Color(0.573f, 0.467f, 0.784f);
                case "CrimsonIris": return new Color(0.78f, 0.28f, 0.26f);
                case "FrostIris": return new Color(0.38f, 0.72f, 0.88f);
                case "ThunderIris": return new Color(0.84f, 0.70f, 0.36f);
                default: return Color.Lerp(aura, new Color(0.45f, 0.60f, 0.80f), 0.4f);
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
