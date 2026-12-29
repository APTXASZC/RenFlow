using System.Collections.Generic;
using Nindoryu.Core.Common;
using Nindoryu.Core.GameTime;
using Nindoryu.Domain.Characters;
using Nindoryu.Domain.Clans;
using Nindoryu.Domain.Diplomacy;
using Nindoryu.Domain.Missions;
using Nindoryu.Domain.NinjaArts;
using Nindoryu.Domain.Player;
using Nindoryu.Domain.Relationships;
using Nindoryu.Domain.Rogue;
using Nindoryu.Domain.Villages;
using Nindoryu.Domain.World;

namespace Nindoryu.Application.Queries
{
    /// <summary>
    /// 只读已习得技能条目 DTO。
    /// </summary>
    public sealed class SkillEntryDto
    {
        public string SkillId { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public SkillType SkillType { get; set; }
        public ChakraElement Element { get; set; }
        public SkillRank Rank { get; set; }
        public int Level { get; set; }
        public int Proficiency { get; set; }
        public int ChakraCost { get; set; }
        public int Cooldown { get; set; }
        public int MinRange { get; set; }
        public int MaxRange { get; set; }
        public AreaShape AreaShape { get; set; }
    }

    /// <summary>
    /// 只读修炼任务条目 DTO。
    /// </summary>
    public sealed class TrainingTaskDto
    {
        public TrainingType Type { get; set; }
        public TrainingIntensity Intensity { get; set; }
        public int RemainingDays { get; set; }
        public EntityId MentorId { get; set; }
        public string MentorName { get; set; } = string.Empty;
        public string TargetSkillId { get; set; } = string.Empty;
    }

    /// <summary>
    /// 只读人物关系条目 DTO。
    /// </summary>
    public sealed class RelationshipEntryDto
    {
        public EntityId OtherCharacterId { get; set; }
        public string OtherCharacterName { get; set; } = string.Empty;
        public RelationshipKind Kind { get; set; }
        public int Affinity { get; set; }
        public bool IsMentor { get; set; }
        public bool IsStudent { get; set; }
        public long LastInteractionDay { get; set; }
    }

    /// <summary>
    /// 只读角色传记条目 DTO。
    /// </summary>
    public sealed class BiographyEntryDto
    {
        public long OccurredDay { get; set; }
        public GameDate OccurredDate { get; set; }
        public string Category { get; set; } = string.Empty;
        public string Summary { get; set; } = string.Empty;
        public EntityId RelatedEntityId { get; set; }
    }

    /// <summary>
    /// 只读角色简要卡片 DTO（用于忍族成员列表与小队选择）。
    /// </summary>
    public sealed class CharacterBriefDto
    {
        public EntityId Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public int AgeYears { get; set; }
        public LifeStage LifeStage { get; set; }
        public NinjaRank NinjaRank { get; set; }
        public PowerRank PowerRank { get; set; }
        public double PowerScore { get; set; }
        public int Fatigue { get; set; }
        public int InjurySeverity { get; set; }
        public InjuryState InjuryLevel { get; set; }
        public bool IsAlive { get; set; }
        public bool IsOnMission { get; set; }
        public EntityId ActiveMissionId { get; set; }
        public int TrainingQueueCount { get; set; }
        public bool CanTrain { get; set; }
        public ClanRole ClanRole { get; set; }
        public ClanFactionType ClanFaction { get; set; }
        public int ClanLoyalty { get; set; }
    }

    /// <summary>
    /// 只读角色完整面板 DTO（与领域实体完全解耦）。
    /// </summary>
    public sealed class CharacterSheetDto
    {
        public EntityId Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public bool IsAlive { get; set; }
        public int AgeYears { get; set; }
        public LifeStage LifeStage { get; set; }
        public SocialIdentity SocialRole { get; set; }
        public NinjaRank NinjaRank { get; set; }

        public EntityId ClanId { get; set; }
        public string ClanName { get; set; } = string.Empty;
        public ClanRole ClanRole { get; set; }
        public ClanFactionType ClanFaction { get; set; }
        public int ClanLoyalty { get; set; }
        public EntityId VillageId { get; set; }
        public string VillageName { get; set; } = string.Empty;
        public EntityId RegionId { get; set; }
        public string RegionName { get; set; } = string.Empty;
        public EntityId OrganizationId { get; set; }
        public string OrganizationName { get; set; } = string.Empty;
        public bool IsRogue { get; set; }
        public long Bounty { get; set; }
        public string SummonContractId { get; set; } = string.Empty;
        public string SummonContractName { get; set; } = string.Empty;

        public int Body { get; set; }
        public int Agility { get; set; }
        public int Mind { get; set; }
        public int Perception { get; set; }
        public int ChakraPool { get; set; }
        public int ChakraControl { get; set; }
        public int AttributeSum { get; set; }

        public double TalentAverageScore { get; set; }
        public TalentGrade TalentGrade { get; set; }
        public ChakraElement PrimaryElement { get; set; }
        public int BodyPotential { get; set; }
        public int ChakraPotential { get; set; }
        public int NinjutsuPotential { get; set; }
        public int TaijutsuPotential { get; set; }
        public int GenjutsuPotential { get; set; }
        public int CombatPotential { get; set; }

        public string BloodlineId { get; set; } = string.Empty;
        public string BloodlineName { get; set; } = string.Empty;
        public BloodlineTier BloodlineTier { get; set; }
        public int BloodlinePurity { get; set; }
        public bool IsBloodlineAwakened { get; set; }
        public string RecessiveBloodlineId { get; set; } = string.Empty;

        public EntityId FatherId { get; set; }
        public string FatherName { get; set; } = string.Empty;
        public EntityId MotherId { get; set; }
        public string MotherName { get; set; } = string.Empty;
        public EntityId SpouseId { get; set; }
        public string SpouseName { get; set; } = string.Empty;
        public int Generation { get; set; }
        public IReadOnlyList<EntityId> ChildrenIds { get; set; } = new EntityId[0];
        public long DeathDay { get; set; } = -1;
        public string CauseOfDeath { get; set; } = string.Empty;

        public int MaxHp { get; set; }
        public int MaxChakra { get; set; }
        public int ChakraRegenPerTurn { get; set; }
        public int PhysicalAttack { get; set; }
        public int NinjutsuAttack { get; set; }
        public int PhysicalDefense { get; set; }
        public int NinjutsuDefense { get; set; }
        public double Accuracy { get; set; }
        public double Evasion { get; set; }
        public double CritChance { get; set; }
        public int ActionSpeed { get; set; }
        public int MoveRange { get; set; }

        public double PowerScore { get; set; }
        public PowerRank PowerRank { get; set; }
        public int CombatExperience { get; set; }
        public long Wealth { get; set; }
        public long TrainingProgress { get; set; }

        public int Fatigue { get; set; }
        public int InjurySeverity { get; set; }
        public InjuryState InjuryLevel { get; set; }
        public int Morale { get; set; }
        public bool CanTrain { get; set; }
        public bool IsOnMission { get; set; }
        public EntityId ActiveMissionId { get; set; }

        public IReadOnlyList<PersonalityTrait> Traits { get; set; } = new PersonalityTrait[0];
        public int Bravery { get; set; }
        public int Ambition { get; set; }
        public int Loyalty { get; set; }
        public int Sociability { get; set; }

        public IReadOnlyList<SkillEntryDto> Skills { get; set; } = new SkillEntryDto[0];
        public IReadOnlyList<TrainingTaskDto> TrainingQueue { get; set; } = new TrainingTaskDto[0];
        public IReadOnlyList<RelationshipEntryDto> Relationships { get; set; } = new RelationshipEntryDto[0];
        public IReadOnlyList<BiographyEntryDto> Biography { get; set; } = new BiographyEntryDto[0];
    }

    /// <summary>
    /// 只读忍族仪表盘 DTO。
    /// </summary>
    public sealed class ClanDashboardDto
    {
        public EntityId ClanId { get; set; }
        public string ClanName { get; set; } = string.Empty;
        public EntityId VillageId { get; set; }
        public string VillageName { get; set; } = string.Empty;
        public EntityId LeaderCharacterId { get; set; }
        public string LeaderName { get; set; } = string.Empty;
        public EntityId HeirCharacterId { get; set; }
        public string HeirName { get; set; } = string.Empty;
        public string FounderBloodlineId { get; set; } = string.Empty;
        public string FounderBloodlineName { get; set; } = string.Empty;
        public ClanSuccessionLaw SuccessionLaw { get; set; }
        public int Stability { get; set; }
        public int ElderCount { get; set; }
        public int ChallengerCount { get; set; }
        public long Wealth { get; set; }
        public int Reputation { get; set; }
        public int MemberCount { get; set; }
        public int AliveMemberCount { get; set; }
        public int IdleHealthyMemberCount { get; set; }
        public int ActiveMissionCount { get; set; }
        public int PendingBattleCount { get; set; }
        public double TotalPowerScore { get; set; }
        public IReadOnlyList<CharacterBriefDto> Members { get; set; } = new CharacterBriefDto[0];
    }

    /// <summary>
    /// 只读任务板条目 DTO。
    /// </summary>
    public sealed class MissionBoardItemDto
    {
        public EntityId MissionId { get; set; }
        public string TemplateId { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public MissionType Type { get; set; }
        public MissionRank Rank { get; set; }
        public MissionStatus Status { get; set; }
        public MissionResolutionMode ResolutionMode { get; set; }

        public EntityId IssuerVillageId { get; set; }
        public string IssuerVillageName { get; set; } = string.Empty;
        public EntityId TargetRegionId { get; set; }
        public string TargetRegionName { get; set; } = string.Empty;
        public EntityId AssignedClanId { get; set; }
        public string AssignedClanName { get; set; } = string.Empty;

        public IReadOnlyList<EntityId> AssignedCharacterIds { get; set; } = new EntityId[0];
        public IReadOnlyList<string> AssignedCharacterNames { get; set; } = new string[0];

        public int MinSquadSize { get; set; }
        public int MaxSquadSize { get; set; }
        public long PostedDay { get; set; }
        public long ExpiryDay { get; set; }
        public long StartDay { get; set; }
        public int RemainingDays { get; set; }
        public bool RequiresBattle { get; set; }
        public int EnemyCount { get; set; }
        public int EnemyBaseAttribute { get; set; }
        public long WealthReward { get; set; }
        public int ReputationReward { get; set; }
        public int CombatExpReward { get; set; }
        public int FatigueCost { get; set; }
        public string OutcomeSummary { get; set; } = string.Empty;
    }

    /// <summary>
    /// 只读事件选项 DTO。
    /// </summary>
    public sealed class EventOptionDto
    {
        public string OptionId { get; set; } = string.Empty;
        public string Label { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public long ClanWealthDelta { get; set; }
        public long VillageTreasuryDelta { get; set; }
        public int RegionSecurityDelta { get; set; }
        public int ClanReputationDelta { get; set; }
        public int CharacterMoraleDelta { get; set; }
        public bool HasFollowUp { get; set; }
        public int FollowUpDelayDays { get; set; }
    }

    /// <summary>
    /// 只读待处理世界事件 DTO。
    /// </summary>
    public sealed class PendingWorldEventDto
    {
        public EntityId EventId { get; set; }
        public string TemplateId { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public long TriggeredDay { get; set; }
        public GameDate TriggeredDate { get; set; }
        public EntityId RegionId { get; set; }
        public string RegionName { get; set; } = string.Empty;
        public EntityId VillageId { get; set; }
        public string VillageName { get; set; } = string.Empty;
        public EntityId ClanId { get; set; }
        public string ClanName { get; set; } = string.Empty;
        public EntityId CharacterId { get; set; }
        public string CharacterName { get; set; } = string.Empty;
        public IReadOnlyList<EventOptionDto> Options { get; set; } = new EventOptionDto[0];
    }

    /// <summary>
    /// 只读血统档案分布条目 DTO。
    /// </summary>
    public sealed class BloodlineCountDto
    {
        public string BloodlineId { get; set; } = string.Empty;
        public string BloodlineName { get; set; } = string.Empty;
        public BloodlineTier Tier { get; set; }
        public int TotalCount { get; set; }
        public int AwakenedCount { get; set; }
    }

    /// <summary>
    /// 只读忍族血统与世代档案 DTO。
    /// </summary>
    public sealed class ClanBloodlineArchiveDto
    {
        public EntityId ClanId { get; set; }
        public string ClanName { get; set; } = string.Empty;
        public string FounderBloodlineId { get; set; } = string.Empty;
        public string FounderBloodlineName { get; set; } = string.Empty;
        public int AliveCount { get; set; }
        public int DeceasedCount { get; set; }
        public int AwakenedCount { get; set; }
        public int MaxGeneration { get; set; }
        public IReadOnlyList<BloodlineCountDto> Distribution { get; set; } = new BloodlineCountDto[0];
    }

    /// <summary>
    /// 只读忍族派系汇总条目 DTO。
    /// </summary>
    public sealed class ClanFactionSummaryDto
    {
        public ClanFactionType Faction { get; set; }
        public string DisplayName { get; set; } = string.Empty;
        public int MemberCount { get; set; }
        public double TotalPowerScore { get; set; }
    }

    /// <summary>
    /// 只读忍族政治局势 DTO（继承法、稳定度、政变风险、在世长老与派系分布）。
    /// </summary>
    public sealed class ClanPoliticsDto
    {
        public EntityId ClanId { get; set; }
        public string ClanName { get; set; } = string.Empty;
        public ClanSuccessionLaw SuccessionLaw { get; set; }
        public string SuccessionLawName { get; set; } = string.Empty;
        public int Stability { get; set; }
        public bool IsAtCoupRisk { get; set; }
        public long LastCouncilDay { get; set; }
        public EntityId LeaderCharacterId { get; set; }
        public string LeaderName { get; set; } = string.Empty;
        public EntityId HeirCharacterId { get; set; }
        public string HeirName { get; set; } = string.Empty;
        public IReadOnlyList<CharacterBriefDto> Elders { get; set; } = new CharacterBriefDto[0];
        public IReadOnlyList<ClanFactionSummaryDto> Factions { get; set; } = new ClanFactionSummaryDto[0];
    }

    /// <summary>
    /// 只读忍村部门状态 DTO。
    /// </summary>
    public sealed class VillageDepartmentDto
    {
        public VillageDepartmentType DepartmentType { get; set; }
        public string DisplayName { get; set; } = string.Empty;
        public EntityId HeadCharacterId { get; set; }
        public string HeadName { get; set; } = string.Empty;
        public int Level { get; set; }
        public int EfficiencyPercent { get; set; }
        public long Progress { get; set; }
        public long NextUpgradeCost { get; set; }
    }

    /// <summary>
    /// 只读忍村月度财政账本 DTO。
    /// </summary>
    public sealed class VillageLedgerEntryDto
    {
        public long RecordedDay { get; set; }
        public int Year { get; set; }
        public int Month { get; set; }
        public long TaxIncome { get; set; }
        public long TradeIncome { get; set; }
        public long SalaryExpense { get; set; }
        public long DepartmentUpkeepExpense { get; set; }
        public long NetBalance { get; set; }
        public long EndingTreasury { get; set; }
        public int UnpaidSalariesCount { get; set; }
    }

    /// <summary>
    /// 只读忍村仪表盘 DTO（五部门、科研加成与近期收支账本）。
    /// </summary>
    public sealed class VillageDashboardDto
    {
        public EntityId VillageId { get; set; }
        public string VillageName { get; set; } = string.Empty;
        public EntityId RegionId { get; set; }
        public string RegionName { get; set; } = string.Empty;
        public EntityId LeaderCharacterId { get; set; }
        public string LeaderName { get; set; } = string.Empty;
        public long Treasury { get; set; }
        public int Security { get; set; }
        public int TaxRatePermille { get; set; }
        public long ResearchPoints { get; set; }
        public long IntelligencePoints { get; set; }
        public int ClanCount { get; set; }
        public int AliveResidentCount { get; set; }
        public double FacilityTrainingBonus { get; set; }
        public IReadOnlyList<VillageDepartmentDto> Departments { get; set; } = new VillageDepartmentDto[0];
        public IReadOnlyList<VillageLedgerEntryDto> RecentLedger { get; set; } = new VillageLedgerEntryDto[0];
        public VillagePopulationPoolDto PopulationPool { get; set; }
    }

    /// <summary>
    /// 只读忍村 Tier 3 预备役人口池 DTO。
    /// </summary>
    public sealed class VillagePopulationPoolDto
    {
        public int AcademyStudents { get; set; }
        public int ReserveGenin { get; set; }
        public int ReserveChunin { get; set; }
        public int ReserveJonin { get; set; }
        public int TotalReserveNinjas { get; set; }
        public int AverageReadiness { get; set; }
    }

    /// <summary>
    /// 只读世界三级 LOD 人口统计 DTO。
    /// </summary>
    public sealed class WorldLodSummaryDto
    {
        public EntityId FocusVillageId { get; set; }
        public int Tier1CharacterCount { get; set; }
        public int Tier2CharacterCount { get; set; }
        public int Tier3ReserveCount { get; set; }
        public int TotalAliveNinjaPopulation { get; set; }
        public long TotalCivilianPopulation { get; set; }
    }

    /// <summary>
    /// 只读玩家管理权限条目 DTO。
    /// </summary>
    public sealed class PermissionEntryDto
    {
        public EntityId TargetEntityId { get; set; }
        public PermissionScope Scope { get; set; }
        public bool IsDelegatedToNpc { get; set; }
        public EntityId DelegateCharacterId { get; set; }
        public string DelegateName { get; set; } = string.Empty;
    }

    /// <summary>
    /// 只读玩家多视角与托管仪表盘 DTO。
    /// </summary>
    public sealed class PlayerDashboardDto
    {
        public PlayerViewMode CurrentViewMode { get; set; }
        public EntityId ControlledCharacterId { get; set; }
        public string ControlledCharacterName { get; set; } = string.Empty;
        public EntityId SelectedEntityId { get; set; }
        public bool CanAccessPersonalView { get; set; }
        public bool CanAccessClanView { get; set; }
        public EntityId ManagedClanId { get; set; }
        public bool CanAccessVillageView { get; set; }
        public EntityId ManagedVillageId { get; set; }
        public int ActiveDelegationCount { get; set; }
        public IReadOnlyList<PermissionEntryDto> Permissions { get; set; } = new PermissionEntryDto[0];
    }

    /// <summary>
    /// 只读国家摘要 DTO。
    /// </summary>
    public sealed class CountrySummaryDto
    {
        public EntityId CountryId { get; set; }
        public string Name { get; set; } = string.Empty;
        public EntityId CapitalRegionId { get; set; }
        public string CapitalRegionName { get; set; } = string.Empty;
        public EntityId PrimaryVillageId { get; set; }
        public string PrimaryVillageName { get; set; } = string.Empty;
        public long Treasury { get; set; }
        public int Prosperity { get; set; }
        public int MilitaryPower { get; set; }
        public int RegionCount { get; set; }
        public int VillageCount { get; set; }
        public IReadOnlyList<EntityId> BorderRegionIds { get; set; } = new EntityId[0];
        public IReadOnlyList<EntityId> NeighborCountryIds { get; set; } = new EntityId[0];
    }

    /// <summary>
    /// 只读大地图区域节点 DTO。
    /// </summary>
    public sealed class RegionMapNodeDto
    {
        public EntityId RegionId { get; set; }
        public string Name { get; set; } = string.Empty;
        public int MapX { get; set; }
        public int MapY { get; set; }
        public TerrainType Terrain { get; set; }
        public ClimateType Climate { get; set; }
        public ResourceKind PrimaryResource { get; set; }
        public int ResourceRichness { get; set; }
        public int StrategicValue { get; set; }
        public int TrafficQuality { get; set; }
        public long CivilianPopulation { get; set; }
        public int Security { get; set; }
        public EntityId CountryId { get; set; }
        public string CountryName { get; set; } = string.Empty;
        public EntityId OwnerVillageId { get; set; }
        public string OwnerVillageName { get; set; } = string.Empty;
    }

    /// <summary>
    /// 只读区域交通连接边 DTO。
    /// </summary>
    public sealed class RegionLinkDto
    {
        public string PairKey { get; set; } = string.Empty;
        public EntityId RegionAId { get; set; }
        public EntityId RegionBId { get; set; }
        public int Distance { get; set; }
        public RoadTier RoadTier { get; set; }
        public bool IsSeaRoute { get; set; }
    }

    /// <summary>
    /// 只读世界大地图拓扑快照 DTO。
    /// </summary>
    public sealed class WorldMapDto
    {
        public EntityId WorldId { get; set; }
        public string WorldName { get; set; } = string.Empty;
        public bool IsConnected { get; set; }
        public IReadOnlyList<CountrySummaryDto> Countries { get; set; } = new CountrySummaryDto[0];
        public IReadOnlyList<RegionMapNodeDto> Regions { get; set; } = new RegionMapNodeDto[0];
        public IReadOnlyList<RegionLinkDto> Links { get; set; } = new RegionLinkDto[0];
    }

    /// <summary>
    /// 只读跨区域行军/旅行路线 DTO。
    /// </summary>
    public sealed class WorldRouteDto
    {
        public bool IsReachable { get; set; }
        public IReadOnlyList<EntityId> RegionPath { get; set; } = new EntityId[0];
        public int TotalTravelCost { get; set; }
        public int EstimatedTravelDays { get; set; }
        public bool CrossesNationalBorder { get; set; }
    }

    /// <summary>
    /// 只读外交关系条目 DTO。
    /// </summary>
    public sealed class DiplomaticRelationDto
    {
        public string PairKey { get; set; } = string.Empty;
        public EntityId OtherVillageId { get; set; }
        public string OtherVillageName { get; set; } = string.Empty;
        public DiplomaticStance Stance { get; set; }
        public string StanceName { get; set; } = string.Empty;
        public int RelationScore { get; set; }
        public long TruceUntilDay { get; set; } = -1;
        public long LastChangedDay { get; set; }
    }

    /// <summary>
    /// 只读战争摘要 DTO。
    /// </summary>
    public sealed class WarSummaryDto
    {
        public EntityId WarId { get; set; }
        public EntityId AttackerVillageId { get; set; }
        public string AttackerVillageName { get; set; } = string.Empty;
        public EntityId DefenderVillageId { get; set; }
        public string DefenderVillageName { get; set; } = string.Empty;
        public long StartedDay { get; set; }
        public long EndedDay { get; set; } = -1;
        public bool IsActive { get; set; }
        public int WarScore { get; set; }
        public int AttackerExhaustion { get; set; }
        public int DefenderExhaustion { get; set; }
        public int RegionsCapturedByAttacker { get; set; }
        public int RegionsCapturedByDefender { get; set; }
        public string OutcomeSummary { get; set; } = string.Empty;
    }

    /// <summary>
    /// 只读忍村外交态势 DTO。
    /// </summary>
    public sealed class VillageDiplomacyDto
    {
        public EntityId VillageId { get; set; }
        public string VillageName { get; set; } = string.Empty;
        public int MilitaryStrength { get; set; }
        public bool IsAtWar { get; set; }
        public IReadOnlyList<DiplomaticRelationDto> Relations { get; set; } = new DiplomaticRelationDto[0];
        public IReadOnlyList<WarSummaryDto> ActiveWars { get; set; } = new WarSummaryDto[0];
    }

    /// <summary>
    /// 只读叛忍/流浪组织概览 DTO。
    /// </summary>
    public sealed class RogueOrganizationDto
    {
        public EntityId OrganizationId { get; set; }
        public string Name { get; set; } = string.Empty;
        public OrganizationKind Kind { get; set; }
        public EntityId HideoutRegionId { get; set; }
        public string HideoutRegionName { get; set; } = string.Empty;
        public EntityId LeaderCharacterId { get; set; }
        public string LeaderName { get; set; } = string.Empty;
        public int MemberCount { get; set; }
        public long Treasury { get; set; }
        public int Notoriety { get; set; }
        public long FoundedDay { get; set; }
        public bool IsActive { get; set; }
    }

    /// <summary>
    /// 只读悬赏榜条目 DTO。
    /// </summary>
    public sealed class BountyBoardEntryDto
    {
        public EntityId CharacterId { get; set; }
        public string Name { get; set; } = string.Empty;
        public NinjaRank NinjaRank { get; set; }
        public double PowerScore { get; set; }
        public long Bounty { get; set; }
        public EntityId OrganizationId { get; set; }
        public string OrganizationName { get; set; } = string.Empty;
        public EntityId CurrentRegionId { get; set; }
        public string CurrentRegionName { get; set; } = string.Empty;
    }

    /// <summary>
    /// 只读通灵契约目录条目 DTO。
    /// </summary>
    public sealed class SummonEntryDto
    {
        public string SummonId { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public ChakraElement Element { get; set; }
        public SkillRank Rank { get; set; }
        public int DurationTurns { get; set; }
        public int RequiredMind { get; set; }
        public int RequiredChakraControl { get; set; }
        public long ContractFee { get; set; }
        public IReadOnlyList<string> SkillIds { get; set; } = new string[0];
    }

    /// <summary>
    /// 只读可学习技能预览 DTO。
    /// </summary>
    public sealed class LearnableSkillDto
    {
        public string SkillId { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public SkillRank Rank { get; set; }
        public SkillType SkillType { get; set; }
        public ChakraElement Element { get; set; }
        public int ChakraCost { get; set; }
        public int Cooldown { get; set; }
        public int MinRange { get; set; }
        public int MaxRange { get; set; }
        public AreaShape AreaShape { get; set; }
        public int RequiredBody { get; set; }
        public int RequiredMind { get; set; }
        public int RequiredChakraControl { get; set; }
        public string RequiredBloodlineId { get; set; } = string.Empty;
        public bool RequiresSummonContract { get; set; }
        public bool CanLearn { get; set; }
    }

    /// <summary>
    /// 只读世界历史条目 DTO。
    /// </summary>
    public sealed class HistoryEntryDto
    {
        public EntityId Id { get; set; }
        public long OccurredDay { get; set; }
        public GameDate OccurredDate { get; set; }
        public string Category { get; set; } = string.Empty;
        public string Summary { get; set; } = string.Empty;
        public EntityId PrimaryEntityId { get; set; }
        public EntityId SecondaryEntityId { get; set; }
    }
}
