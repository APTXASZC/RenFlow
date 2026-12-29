using System;
using Nindoryu.Domain.Characters;
using Nindoryu.Domain.Clans;
using Nindoryu.Domain.Missions;
using Nindoryu.Domain.NinjaArts;
using Nindoryu.Domain.World;

namespace Nindoryu.Presentation.UI
{
    /// <summary>
    /// 表现层统一中文化词典：彻底消除界面上裸露的英文枚举名（如 Thunder / Jonin / Prime / Origin）。
    /// </summary>
    public static class WafuDisplayLocalization
    {
        public static string Element(ChakraElement elem)
        {
            switch (elem)
            {
                case ChakraElement.Flame: return "炎遁";
                case ChakraElement.Gale: return "岚遁";
                case ChakraElement.Thunder: return "霆遁";
                case ChakraElement.Earth: return "岩遁";
                case ChakraElement.Tide: return "潮遁";
                default: return "无属性";
            }
        }

        public static string NinjaRank(NinjaRank rank)
        {
            switch (rank)
            {
                case Domain.Characters.NinjaRank.Academy: return "忍校生";
                case Domain.Characters.NinjaRank.Genin: return "下忍";
                case Domain.Characters.NinjaRank.Chunin: return "中忍";
                case Domain.Characters.NinjaRank.SpecialJonin: return "特别上忍";
                case Domain.Characters.NinjaRank.Jonin: return "上忍";
                case Domain.Characters.NinjaRank.Kage: return "影";
                default: return "平民";
            }
        }

        public static string LifeStage(LifeStage stage)
        {
            switch (stage)
            {
                case Domain.Characters.LifeStage.Childhood: return "幼年";
                case Domain.Characters.LifeStage.Learning: return "修习";
                case Domain.Characters.LifeStage.Growth: return "成长";
                case Domain.Characters.LifeStage.Prime: return "鼎盛";
                case Domain.Characters.LifeStage.Decline: return "衰年";
                case Domain.Characters.LifeStage.Elder: return "晚年";
                default: return "未知";
            }
        }

        public static string ClanRole(ClanRole role)
        {
            switch (role)
            {
                case Domain.Clans.ClanRole.Leader: return "族长";
                case Domain.Clans.ClanRole.Heir: return "继承人";
                case Domain.Clans.ClanRole.Elder: return "长老";
                case Domain.Clans.ClanRole.Member: return "族人";
                default: return "外客";
            }
        }

        public static string MissionStatus(MissionStatus status)
        {
            switch (status)
            {
                case Domain.Missions.MissionStatus.Available: return "待接取";
                case Domain.Missions.MissionStatus.InProgress: return "执行中";
                case Domain.Missions.MissionStatus.PendingBattle: return "待开战";
                case Domain.Missions.MissionStatus.Completed: return "已完成";
                case Domain.Missions.MissionStatus.Failed: return "已失败";
                case Domain.Missions.MissionStatus.Expired: return "已过期";
                default: return "未知";
            }
        }

        public static string TrainingType(TrainingType type)
        {
            switch (type)
            {
                case Domain.Characters.TrainingType.Rest: return "静养调息";
                case Domain.Characters.TrainingType.BodyConditioning: return "体魄锤炼";
                case Domain.Characters.TrainingType.AgilityDrill: return "身法疾行";
                case Domain.Characters.TrainingType.MentalFocus: return "精神凝聚";
                case Domain.Characters.TrainingType.SensoryTraining: return "感知修炼";
                case Domain.Characters.TrainingType.ChakraRefining: return "查克拉提炼";
                case Domain.Characters.TrainingType.ChakraControlPractice: return "控制力精修";
                case Domain.Characters.TrainingType.SkillProficiency: return "忍术熟练";
                case Domain.Characters.TrainingType.CombatSparring: return "实战切磋";
                default: return "修炼";
            }
        }

        public static string TrainingIntensity(TrainingIntensity intensity)
        {
            switch (intensity)
            {
                case Domain.Characters.TrainingIntensity.Light: return "轻松";
                case Domain.Characters.TrainingIntensity.Intense: return "苦修";
                default: return "常规";
            }
        }

        public static string PersonalityTrait(PersonalityTrait trait)
        {
            switch (trait)
            {
                case Domain.Characters.PersonalityTrait.Brave: return "果敢";
                case Domain.Characters.PersonalityTrait.Cautious: return "谨慎";
                case Domain.Characters.PersonalityTrait.Ambitious: return "野心";
                case Domain.Characters.PersonalityTrait.Loyal: return "忠诚";
                case Domain.Characters.PersonalityTrait.Selfish: return "利己";
                case Domain.Characters.PersonalityTrait.Competitive: return "好胜";
                case Domain.Characters.PersonalityTrait.Gentle: return "温厚";
                case Domain.Characters.PersonalityTrait.Vengeful: return "记仇";
                default: return "中性";
            }
        }

        public static string BloodlineTier(BloodlineTier tier)
        {
            switch (tier)
            {
                case Domain.Characters.BloodlineTier.Legacy: return "传说血继";
                case Domain.Characters.BloodlineTier.Special: return "稀有血继";
                case Domain.Characters.BloodlineTier.Superior: return "名门血统";
                default: return "寻常血脉";
            }
        }

        public static string Terrain(TerrainType terrain)
        {
            switch (terrain)
            {
                case TerrainType.Plain: return "平原";
                case TerrainType.Forest: return "密林";
                case TerrainType.Mountain: return "山岳";
                case TerrainType.River: return "河川";
                case TerrainType.Lake: return "湖泊";
                case TerrainType.Coast: return "海岸";
                case TerrainType.Town: return "村镇";
                case TerrainType.Desert: return "荒漠";
                case TerrainType.Swamp: return "沼泽";
                case TerrainType.Snowfield: return "雪原";
                default: return "地域";
            }
        }

        public static string BioCategory(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return "记事";
            if (string.Equals(raw, "Origin", StringComparison.OrdinalIgnoreCase)) return "出身";
            if (string.Equals(raw, "Training", StringComparison.OrdinalIgnoreCase)) return "修炼";
            if (string.Equals(raw, "Skill", StringComparison.OrdinalIgnoreCase)) return "悟道";
            if (string.Equals(raw, "Mission", StringComparison.OrdinalIgnoreCase)) return "委托";
            if (string.Equals(raw, "Battle", StringComparison.OrdinalIgnoreCase)) return "战绩";
            if (string.Equals(raw, "Politics", StringComparison.OrdinalIgnoreCase)) return "族政";
            if (string.Equals(raw, "Succession", StringComparison.OrdinalIgnoreCase)) return "传代";
            if (string.Equals(raw, "Diplomacy", StringComparison.OrdinalIgnoreCase)) return "外交";
            if (string.Equals(raw, "War", StringComparison.OrdinalIgnoreCase)) return "战事";
            if (string.Equals(raw, "Rogue", StringComparison.OrdinalIgnoreCase)) return "叛忍";
            if (string.Equals(raw, "Bounty", StringComparison.OrdinalIgnoreCase)) return "悬赏";
            if (string.Equals(raw, "Realm", StringComparison.OrdinalIgnoreCase)) return "秘境";
            if (string.Equals(raw, "Lineage", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(raw, "Birth", StringComparison.OrdinalIgnoreCase)) return "传承";
            if (string.Equals(raw, "Death", StringComparison.OrdinalIgnoreCase)) return "殒落";
            if (string.Equals(raw, "World", StringComparison.OrdinalIgnoreCase)) return "忍界";
            if (string.Equals(raw, "Awaken", StringComparison.OrdinalIgnoreCase)) return "觉醒";
            if (string.Equals(raw, "Summon", StringComparison.OrdinalIgnoreCase)) return "通灵";
            return raw;
        }
    }
}
