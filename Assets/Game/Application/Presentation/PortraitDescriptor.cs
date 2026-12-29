using System;
using Nindoryu.Application.Queries;
using Nindoryu.Core.Common;
using Nindoryu.Domain.Characters;
using Nindoryu.Domain.Clans;
using Nindoryu.Domain.NinjaArts;

namespace Nindoryu.Application.Presentation
{
    /// <summary>
    /// 与 Unity 解耦的确定性纸娃娃立绘外观描述符。
    /// 表现层可据此装配图层、颜色与特效，而不触碰领域实体。
    /// </summary>
    public sealed class PortraitAppearanceDescriptor
    {
        public EntityId CharacterId { get; set; }
        public int VisualSeed { get; set; }
        public string BodyBuildTag { get; set; } = "Prime";
        public int HairStyleIndex { get; set; }
        public string HairColorHex { get; set; } = "#2B2D42";
        public string EyeStyleTag { get; set; } = "ElementEye";
        public string OutfitTag { get; set; } = "ShinobiUniform";
        public string HeadbandTag { get; set; } = "None";
        public string AuraEffectTag { get; set; } = "None";
        public string BloodlineCrestId { get; set; } = string.Empty;
        public string SummonBadgeId { get; set; } = string.Empty;
    }

    /// <summary>
    /// 基于只读 CharacterSheetDto 生成严格确定性的纸娃娃立绘描述（禁止使用 string.GetHashCode）。
    /// </summary>
    public static class PortraitDescriptorBuilder
    {
        private static readonly string[] FlameHairPalette = { "#9B2226", "#CA6702", "#5C1A1B", "#2B2D42" };
        private static readonly string[] GaleHairPalette = { "#2D6A4F", "#40916C", "#1B4332", "#3A5A40" };
        private static readonly string[] ThunderHairPalette = { "#4A4E69", "#E9C46A", "#22223B", "#5E548E" };
        private static readonly string[] EarthHairPalette = { "#6C584C", "#7F5539", "#463F3A", "#8D6E63" };
        private static readonly string[] TideHairPalette = { "#1D3557", "#457B9D", "#264653", "#4A6FA5" };
        private static readonly string[] DefaultHairPalette = { "#2B2D42", "#4A4E69", "#6C584C", "#1F2937" };

        public static PortraitAppearanceDescriptor Build(CharacterSheetDto sheet)
        {
            if (sheet == null) throw new ArgumentNullException(nameof(sheet));

            int visualSeed = ComputeStableVisualSeed(sheet.Id, sheet.Name);
            uint uSeed = unchecked((uint)visualSeed);

            string bodyBuild = ResolveBodyBuild(sheet.LifeStage);
            string[] palette = ResolveHairPalette(sheet.PrimaryElement);
            string hairColor = palette[(int)((uSeed >> 4) % (uint)palette.Length)];
            int hairStyle = (int)(uSeed % 12u);

            string eyeStyle = ResolveEyeStyle(sheet);
            string outfit = ResolveOutfit(sheet);
            string headband = sheet.IsRogue
                ? "SlashedHeadband"
                : (!string.IsNullOrEmpty(sheet.VillageName) ? sheet.VillageName : "None");

            string aura = ResolveAura(sheet);

            return new PortraitAppearanceDescriptor
            {
                CharacterId = sheet.Id,
                VisualSeed = visualSeed,
                BodyBuildTag = bodyBuild,
                HairStyleIndex = hairStyle,
                HairColorHex = hairColor,
                EyeStyleTag = eyeStyle,
                OutfitTag = outfit,
                HeadbandTag = headband,
                AuraEffectTag = aura,
                BloodlineCrestId = sheet.IsBloodlineAwakened ? (sheet.BloodlineId ?? string.Empty) : string.Empty,
                SummonBadgeId = sheet.SummonContractId ?? string.Empty
            };
        }

        private static string ResolveBodyBuild(LifeStage stage)
        {
            switch (stage)
            {
                case LifeStage.Childhood:
                case LifeStage.Learning:
                    return "Child";
                case LifeStage.Growth:
                    return "Youth";
                case LifeStage.Prime:
                    return "Prime";
                case LifeStage.Decline:
                    return "Veteran";
                case LifeStage.Elder:
                    return "Elder";
                default:
                    return "Prime";
            }
        }

        private static string[] ResolveHairPalette(ChakraElement element)
        {
            switch (element)
            {
                case ChakraElement.Flame: return FlameHairPalette;
                case ChakraElement.Gale: return GaleHairPalette;
                case ChakraElement.Thunder: return ThunderHairPalette;
                case ChakraElement.Earth: return EarthHairPalette;
                case ChakraElement.Tide: return TideHairPalette;
                default: return DefaultHairPalette;
            }
        }

        private static string ResolveEyeStyle(CharacterSheetDto sheet)
        {
            if (sheet.IsBloodlineAwakened)
            {
                if (string.Equals(sheet.BloodlineId, "bl_void_eye", StringComparison.Ordinal)) return "StarPupil";
                if (string.Equals(sheet.BloodlineId, "bl_crimson_flame", StringComparison.Ordinal)) return "CrimsonIris";
                if (string.Equals(sheet.BloodlineId, "bl_frost_tide", StringComparison.Ordinal)) return "FrostIris";
                if (string.Equals(sheet.BloodlineId, "bl_thunder_emperor", StringComparison.Ordinal)) return "ThunderIris";
            }
            return "ElementEye";
        }

        private static string ResolveOutfit(CharacterSheetDto sheet)
        {
            if (sheet.IsRogue) return "RogueCloak";
            if (sheet.ClanRole == ClanRole.Leader) return "ClanLeaderRobes";
            if (sheet.NinjaRank >= NinjaRank.Jonin) return "JoninVest";
            if (sheet.SocialRole == SocialIdentity.Civilian) return "CivilianGarb";
            return "ShinobiUniform";
        }

        private static string ResolveAura(CharacterSheetDto sheet)
        {
            if (sheet.IsBloodlineAwakened || sheet.PowerRank >= PowerRank.S)
            {
                return sheet.PrimaryElement != ChakraElement.None
                    ? sheet.PrimaryElement + "Aura"
                    : "ChakraAura";
            }
            return "None";
        }

        private static int ComputeStableVisualSeed(EntityId id, string name)
        {
            // FNV-1a 32-bit 确定性哈希，确保跨平台与跨进程 100% 稳定
            unchecked
            {
                uint hash = 2166136261u;
                hash = (hash ^ (uint)id.Kind) * 16777619u;
                hash = (hash ^ (uint)(id.Sequence & 0xFFFFFFFFL)) * 16777619u;
                hash = (hash ^ (uint)((id.Sequence >> 32) & 0xFFFFFFFFL)) * 16777619u;

                if (!string.IsNullOrEmpty(name))
                {
                    for (int i = 0; i < name.Length; i++)
                    {
                        hash = (hash ^ name[i]) * 16777619u;
                    }
                }

                return (int)(hash & 0x7FFFFFFFu);
            }
        }
    }
}
