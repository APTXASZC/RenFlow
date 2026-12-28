using System;

namespace Nindoryu.Core.Common
{
    /// <summary>
    /// 实体类别枚举，用于强类型 EntityId 与 ID 计数器分桶。
    /// </summary>
    public enum EntityKind
    {
        None = 0,
        World = 1,
        Country = 2,
        Region = 3,
        Village = 4,
        Clan = 5,
        Character = 6,
        SkillInstance = 7,
        Mission = 8,
        Battle = 9,
        HistoryEvent = 10,
        WorldEvent = 11,
        War = 12,
        Organization = 13
    }

    /// <summary>
    /// EntityKind 与规范字符串前缀之间的映射辅助类。
    /// </summary>
    public static class EntityKindExtensions
    {
        public static string ToPrefix(this EntityKind kind)
        {
            switch (kind)
            {
                case EntityKind.World: return "WLD";
                case EntityKind.Country: return "CTY";
                case EntityKind.Region: return "REG";
                case EntityKind.Village: return "VLG";
                case EntityKind.Clan: return "CLN";
                case EntityKind.Character: return "CHR";
                case EntityKind.SkillInstance: return "SKI";
                case EntityKind.Mission: return "MSN";
                case EntityKind.Battle: return "BTL";
                case EntityKind.HistoryEvent: return "HST";
                case EntityKind.WorldEvent: return "WEV";
                case EntityKind.War: return "WAR";
                case EntityKind.Organization: return "ORG";
                default: return "NON";
            }
        }

        public static bool TryParsePrefix(string prefix, out EntityKind kind)
        {
            switch (prefix)
            {
                case "WLD": kind = EntityKind.World; return true;
                case "CTY": kind = EntityKind.Country; return true;
                case "REG": kind = EntityKind.Region; return true;
                case "VLG": kind = EntityKind.Village; return true;
                case "CLN": kind = EntityKind.Clan; return true;
                case "CHR": kind = EntityKind.Character; return true;
                case "SKI": kind = EntityKind.SkillInstance; return true;
                case "MSN": kind = EntityKind.Mission; return true;
                case "BTL": kind = EntityKind.Battle; return true;
                case "HST": kind = EntityKind.HistoryEvent; return true;
                case "WEV": kind = EntityKind.WorldEvent; return true;
                case "WAR": kind = EntityKind.War; return true;
                case "ORG": kind = EntityKind.Organization; return true;
                case "NON": kind = EntityKind.None; return true;
                default:
                    kind = EntityKind.None;
                    return false;
            }
        }
    }
}
