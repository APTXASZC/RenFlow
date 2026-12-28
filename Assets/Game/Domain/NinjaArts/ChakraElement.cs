using System;
using Nindoryu.Core.Common;
using Nindoryu.Domain.Battle;
using Nindoryu.Domain.Configs;
using Nindoryu.Domain.World;

namespace Nindoryu.Domain.NinjaArts
{
    /// <summary>
    /// 《忍道流》原创五种基础查克拉属性：炎 → 岚 → 霆 → 岩 → 潮 → 炎。
    /// </summary>
    public enum ChakraElement
    {
        None = 0,
        Flame = 1,
        Gale = 2,
        Thunder = 3,
        Earth = 4,
        Tide = 5
    }

    /// <summary>
    /// 五属性相克与战场地形/状态联动规则。
    /// </summary>
    public static class ElementRules
    {
        public static string ToDisplayName(this ChakraElement element)
        {
            switch (element)
            {
                case ChakraElement.Flame: return "炎";
                case ChakraElement.Gale: return "岚";
                case ChakraElement.Thunder: return "霆";
                case ChakraElement.Earth: return "岩";
                case ChakraElement.Tide: return "潮";
                default: return "无";
            }
        }

        /// <summary>
        /// 判定攻击属性相对防守主属性的克制关系（循环：炎克岚、岚克霆、霆克岩、岩克潮、潮克炎）。
        /// </summary>
        public static ElementAffinityMatch EvaluateMatch(ChakraElement attackElement, ChakraElement defenseElement)
        {
            if (attackElement == ChakraElement.None || defenseElement == ChakraElement.None || attackElement == defenseElement)
            {
                return ElementAffinityMatch.Neutral;
            }

            if (Counters(attackElement, defenseElement))
            {
                return ElementAffinityMatch.Advantage;
            }

            if (Counters(defenseElement, attackElement))
            {
                return ElementAffinityMatch.Disadvantage;
            }

            return ElementAffinityMatch.Neutral;
        }

        private static bool Counters(ChakraElement attacker, ChakraElement defender)
        {
            switch (attacker)
            {
                case ChakraElement.Flame: return defender == ChakraElement.Gale;
                case ChakraElement.Gale: return defender == ChakraElement.Thunder;
                case ChakraElement.Thunder: return defender == ChakraElement.Earth;
                case ChakraElement.Earth: return defender == ChakraElement.Tide;
                case ChakraElement.Tide: return defender == ChakraElement.Flame;
                default: return false;
            }
        }

        /// <summary>
        /// 计算元素与战场地形、潮湿/灼烧状态的协同增伤倍率（系数读取 GlobalBalanceConfig）。
        /// </summary>
        public static double GetTerrainSynergyMultiplier(
            ChakraElement attackElement,
            TerrainType targetTerrain,
            bool targetIsWet,
            bool tileOrTargetIsBurning,
            GlobalBalanceConfig balance)
        {
            if (balance == null) throw new ArgumentNullException(nameof(balance));

            switch (attackElement)
            {
                case ChakraElement.Tide:
                    if (IsWaterTerrain(targetTerrain))
                    {
                        return balance.ElementTerrainSynergyBonus;
                    }
                    break;
                case ChakraElement.Thunder:
                    if (targetIsWet || IsWaterTerrain(targetTerrain))
                    {
                        return balance.ElementTerrainSynergyBonus;
                    }
                    break;
                case ChakraElement.Gale:
                    if (tileOrTargetIsBurning)
                    {
                        return balance.ElementTerrainSynergyBonus;
                    }
                    break;
                case ChakraElement.Earth:
                    if (targetTerrain == TerrainType.Mountain)
                    {
                        return balance.ElementTerrainSynergyBonus;
                    }
                    break;
                case ChakraElement.Flame:
                    if (targetTerrain == TerrainType.Forest || targetTerrain == TerrainType.Desert)
                    {
                        return balance.ElementTerrainSynergyBonus;
                    }
                    break;
            }

            return 1.0;
        }

        public static bool IsWaterTerrain(TerrainType terrain)
        {
            return terrain == TerrainType.River ||
                   terrain == TerrainType.Lake ||
                   terrain == TerrainType.Coast ||
                   terrain == TerrainType.Swamp;
        }
    }

    /// <summary>
    /// 角色五属性查克拉亲和度（0..100）与主属性记录。
    /// </summary>
    public sealed class ChakraAffinities
    {
        public ChakraElement PrimaryElement { get; set; } = ChakraElement.None;
        public int Flame { get; set; }
        public int Gale { get; set; }
        public int Thunder { get; set; }
        public int Earth { get; set; }
        public int Tide { get; set; }

        public ChakraAffinities() { }

        public ChakraAffinities(ChakraElement primaryElement, int flame, int gale, int thunder, int earth, int tide)
        {
            PrimaryElement = primaryElement;
            Flame = ClampAffinity(flame);
            Gale = ClampAffinity(gale);
            Thunder = ClampAffinity(thunder);
            Earth = ClampAffinity(earth);
            Tide = ClampAffinity(tide);
        }

        public int GetAffinity(ChakraElement element)
        {
            switch (element)
            {
                case ChakraElement.Flame: return Flame;
                case ChakraElement.Gale: return Gale;
                case ChakraElement.Thunder: return Thunder;
                case ChakraElement.Earth: return Earth;
                case ChakraElement.Tide: return Tide;
                default: return 0;
            }
        }

        public void SetAffinity(ChakraElement element, int value)
        {
            int clamped = ClampAffinity(value);
            switch (element)
            {
                case ChakraElement.Flame: Flame = clamped; break;
                case ChakraElement.Gale: Gale = clamped; break;
                case ChakraElement.Thunder: Thunder = clamped; break;
                case ChakraElement.Earth: Earth = clamped; break;
                case ChakraElement.Tide: Tide = clamped; break;
            }
        }

        public void WriteToHash(DeterministicHasher hasher)
        {
            hasher.Write((int)PrimaryElement);
            hasher.Write(Flame);
            hasher.Write(Gale);
            hasher.Write(Thunder);
            hasher.Write(Earth);
            hasher.Write(Tide);
        }

        private static int ClampAffinity(int value)
        {
            if (value < 0) return 0;
            if (value > 100) return 100;
            return value;
        }
    }
}
