using System;
using System.Collections.Generic;
using System.IO;
using Nindoryu.Application.Presentation;
using Nindoryu.Presentation.Portraits;
using UnityEngine;

namespace Nindoryu.Presentation.UI
{
    /// <summary>
    /// 商业美术资产运行时加载器：零 Inspector 拖曳配置，直接从 Assets/Game/Content/Art 读取高清立绘与背景 PNG。
    /// 若某个资产文件缺失，自动优雅回退至程序化渲染器，确保永远不会白图或报错。
    /// </summary>
    public sealed class WafuArtLoader : IDisposable
    {
        private readonly string _artRoot;
        private readonly Dictionary<string, Texture2D> _textures = new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);
        private readonly List<UnityEngine.Object> _owned = new List<UnityEngine.Object>();
        private bool _disposed;

        public Texture2D MainBackgroundTexture { get; private set; }
        public Texture2D WorldMapParchmentTexture { get; private set; }
        public Sprite WashiGrainSprite { get; private set; }
        public Sprite CornerOrnamentSprite { get; private set; }

        private static readonly string[] PortraitFallbackPool =
        {
            "portrait_flame_noble",
            "portrait_thunder_prodigy",
            "portrait_tide_mystic",
            "portrait_gale_shadow",
            "portrait_earth_elder"
        };

        public WafuArtLoader()
        {
            _artRoot = ResolveArtRoot();
            MainBackgroundTexture = LoadTextureStem("Backgrounds/bg_main_sanctuary", true);
            WorldMapParchmentTexture = LoadTextureStem("Backgrounds/bg_world_map_parchment", true);

            // 预加载 6 张精品半身立绘（自动兼容 .jpg 与 .png）
            LoadTextureStem("Portraits/portrait_flame_noble", false);
            LoadTextureStem("Portraits/portrait_thunder_prodigy", false);
            LoadTextureStem("Portraits/portrait_tide_mystic", false);
            LoadTextureStem("Portraits/portrait_gale_shadow", false);
            LoadTextureStem("Portraits/portrait_earth_elder", false);
            LoadTextureStem("Portraits/portrait_rogue_phantom", false);

            WashiGrainSprite = CreateWashiGrainSprite(128);
            CornerOrnamentSprite = CreateCornerOrnamentSprite(36);
        }

        private static string ResolveArtRoot()
        {
            string dev = Path.Combine(UnityEngine.Application.dataPath, "Game", "Content", "Art");
            if (Directory.Exists(dev)) return dev;
            return Path.Combine(UnityEngine.Application.streamingAssetsPath, "Art");
        }

        private Texture2D LoadTextureStem(string relativeStem, bool readable)
        {
            if (_textures.TryGetValue(relativeStem, out Texture2D cached)) return cached;
            string[] exts = { ".jpg", ".png", ".jpeg" };
            for (int i = 0; i < exts.Length; i++)
            {
                Texture2D loaded = LoadTextureRelative(relativeStem + exts[i], readable);
                if (loaded != null)
                {
                    _textures[relativeStem] = loaded;
                    return loaded;
                }
            }
            return null;
        }

        private Texture2D LoadTextureRelative(string relativePath, bool readable)
        {
            if (_textures.TryGetValue(relativePath, out Texture2D cached)) return cached;
            if (string.IsNullOrEmpty(_artRoot)) return null;

            string fullPath = Path.Combine(_artRoot, relativePath.Replace('/', Path.DirectorySeparatorChar));
            if (!File.Exists(fullPath)) return null;

            try
            {
                byte[] bytes = File.ReadAllBytes(fullPath);
                Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, true);
                tex.hideFlags = HideFlags.HideAndDontSave;
                tex.filterMode = FilterMode.Bilinear;
                tex.wrapMode = TextureWrapMode.Clamp;

                if (ImageConversion.LoadImage(tex, bytes, !readable))
                {
                    _textures[relativePath] = tex;
                    _owned.Add(tex);
                    return tex;
                }

                UnityEngine.Object.Destroy(tex);
            }
            catch
            {
                // 静默回退至程序化渲染器
            }
            return null;
        }

        /// <summary>
        /// 按确定性外观描述符挑选最契合的高精度 2D 立绘，缺失时自动回退至程序化渲染。
        /// </summary>
        public Texture2D ResolvePortrait(PortraitAppearanceDescriptor desc, ProceduralPortraitRenderer fallback)
        {
            if (desc != null)
            {
                string key = SelectPortraitKey(desc);
                if (_textures.TryGetValue("Portraits/" + key, out Texture2D found) && found != null)
                {
                    return found;
                }
                // 如果对应属性立绘尚未生成，优先回退到任意已加载的高清精品立绘，确保绝不显示低质几何小人
                for (int i = 0; i < PortraitFallbackPool.Length; i++)
                {
                    if (_textures.TryGetValue("Portraits/" + PortraitFallbackPool[i], out Texture2D any) && any != null)
                    {
                        return any;
                    }
                }
            }

            if (fallback != null && desc != null)
            {
                return fallback.RenderPortrait(desc);
            }
            return fallback != null ? fallback.Texture : null;
        }

        private static string SelectPortraitKey(PortraitAppearanceDescriptor desc)
        {
            if (string.Equals(desc.HeadbandTag, "SlashedHeadband", StringComparison.Ordinal) ||
                string.Equals(desc.OutfitTag, "RogueCloak", StringComparison.Ordinal))
            {
                return "portrait_rogue_phantom";
            }

            if (string.Equals(desc.BodyBuildTag, "Elder", StringComparison.Ordinal) ||
                string.Equals(desc.BodyBuildTag, "Veteran", StringComparison.Ordinal))
            {
                return "portrait_earth_elder";
            }

            if (string.Equals(desc.EyeStyleTag, "CrimsonIris", StringComparison.Ordinal) ||
                (desc.AuraEffectTag != null && desc.AuraEffectTag.Contains("Flame")))
            {
                return "portrait_flame_noble";
            }
            if (string.Equals(desc.EyeStyleTag, "StarPupil", StringComparison.Ordinal) ||
                string.Equals(desc.EyeStyleTag, "ThunderIris", StringComparison.Ordinal) ||
                (desc.AuraEffectTag != null && desc.AuraEffectTag.Contains("Thunder")))
            {
                return "portrait_thunder_prodigy";
            }
            if (string.Equals(desc.EyeStyleTag, "FrostIris", StringComparison.Ordinal) ||
                (desc.AuraEffectTag != null && desc.AuraEffectTag.Contains("Tide")))
            {
                return "portrait_tide_mystic";
            }
            if (desc.AuraEffectTag != null && desc.AuraEffectTag.Contains("Gale"))
            {
                return "portrait_gale_shadow";
            }
            if (desc.AuraEffectTag != null && desc.AuraEffectTag.Contains("Earth"))
            {
                return "portrait_earth_elder";
            }

            int idx = Mathf.Abs(desc.VisualSeed) % PortraitFallbackPool.Length;
            return PortraitFallbackPool[idx];
        }

        private Sprite CreateWashiGrainSprite(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.hideFlags = HideFlags.HideAndDontSave;
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Repeat;

            Color32[] px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    int h = ((x * 374761393) + (y * 668265263)) ^ 0x5BF03635;
                    h = (h ^ (h >> 13)) * 1274126177;
                    float n = ((h & 255) / 255f);
                    float fiber = Mathf.Sin((x * 0.25f) + (y * 0.04f)) * 0.5f + 0.5f;
                    byte a = (byte)Mathf.RoundToInt((n * 0.65f + fiber * 0.35f) * 18f);
                    px[y * size + x] = new Color32(215, 200, 175, a);
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);

            Sprite sp = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            sp.hideFlags = HideFlags.HideAndDontSave;
            _owned.Add(tex);
            _owned.Add(sp);
            return sp;
        }

        private Sprite CreateCornerOrnamentSprite(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.hideFlags = HideFlags.HideAndDontSave;
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;

            Color32[] px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    // 左上角 L 型鎏金回纹角饰（其他角用旋转复用）
                    bool outerH = (y >= size - 3) && (x < size - 4);
                    bool outerV = (x <= 2) && (y > 4);
                    bool innerH = (y == size - 7) && (x >= 6 && x < size - 12);
                    bool innerV = (x == 6) && (y <= size - 7 && y > 12);
                    bool cornerDot = (x >= 5 && x <= 7 && y >= size - 8 && y <= size - 6);
                    bool hit = outerH || outerV || innerH || innerV || cornerDot;
                    px[y * size + x] = hit ? new Color32(255, 255, 255, 220) : new Color32(0, 0, 0, 0);
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);

            Sprite sp = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            sp.hideFlags = HideFlags.HideAndDontSave;
            _owned.Add(tex);
            _owned.Add(sp);
            return sp;
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            for (int i = 0; i < _owned.Count; i++)
            {
                if (_owned[i] != null) UnityEngine.Object.Destroy(_owned[i]);
            }
            _owned.Clear();
            _textures.Clear();
        }
    }
}
