using Nindoryu.Core.Common;
using Nindoryu.Core.EventBus;
using Nindoryu.Core.GameTime;
using Nindoryu.Domain.Characters;
using Nindoryu.Domain.Clans;
using Nindoryu.Domain.Diplomacy;
using Nindoryu.Domain.Missions;
using Nindoryu.Domain.Player;
using Nindoryu.Domain.Relationships;
using Nindoryu.Domain.Villages;

namespace Nindoryu.Domain.World
{
    public sealed class WorldGeneratedEvent : IGameEvent
    {
        public long OccurredDay { get; }
        public EntityId WorldId { get; }
        public int Seed { get; }

        public WorldGeneratedEvent(EntityId worldId, int seed, long occurredDay)
        {
            WorldId = worldId;
            Seed = seed;
            OccurredDay = occurredDay;
        }
    }

    public sealed class DayAdvancedEvent : IGameEvent
    {
        public long OccurredDay => Date.TotalDays;
        public GameDate Date { get; }

        public DayAdvancedEvent(GameDate date)
        {
            Date = date;
        }
    }

    public sealed class MonthAdvancedEvent : IGameEvent
    {
        public long OccurredDay => Date.TotalDays;
        public GameDate Date { get; }

        public MonthAdvancedEvent(GameDate date)
        {
            Date = date;
        }
    }

    public sealed class YearAdvancedEvent : IGameEvent
    {
        public long OccurredDay => Date.TotalDays;
        public GameDate Date { get; }

        public YearAdvancedEvent(GameDate date)
        {
            Date = date;
        }
    }

    public sealed class ViewModeChangedEvent : IGameEvent
    {
        public long OccurredDay { get; }
        public PlayerViewMode PreviousMode { get; }
        public PlayerViewMode CurrentMode { get; }
        public EntityId SelectedEntityId { get; }

        public ViewModeChangedEvent(long occurredDay, PlayerViewMode previousMode, PlayerViewMode currentMode, EntityId selectedEntityId)
        {
            OccurredDay = occurredDay;
            PreviousMode = previousMode;
            CurrentMode = currentMode;
            SelectedEntityId = selectedEntityId;
        }
    }

    public sealed class CharacterAttributeImprovedEvent : IGameEvent
    {
        public long OccurredDay { get; }
        public EntityId CharacterId { get; }
        public TrainingType TrainingType { get; }
        public int PointsGained { get; }

        public CharacterAttributeImprovedEvent(long occurredDay, EntityId characterId, TrainingType trainingType, int pointsGained)
        {
            OccurredDay = occurredDay;
            CharacterId = characterId;
            TrainingType = trainingType;
            PointsGained = pointsGained;
        }
    }

    public sealed class CharacterInjuredEvent : IGameEvent
    {
        public long OccurredDay { get; }
        public EntityId CharacterId { get; }
        public int InjurySeverity { get; }

        public CharacterInjuredEvent(long occurredDay, EntityId characterId, int injurySeverity)
        {
            OccurredDay = occurredDay;
            CharacterId = characterId;
            InjurySeverity = injurySeverity;
        }
    }

    public sealed class MissionBattlePendingEvent : IGameEvent
    {
        public long OccurredDay { get; }
        public EntityId MissionId { get; }

        public MissionBattlePendingEvent(long occurredDay, EntityId missionId)
        {
            OccurredDay = occurredDay;
            MissionId = missionId;
        }
    }

    public sealed class MissionSettledEvent : IGameEvent
    {
        public long OccurredDay { get; }
        public EntityId MissionId { get; }
        public MissionStatus FinalStatus { get; }
        public long WealthDistributed { get; }

        public MissionSettledEvent(long occurredDay, EntityId missionId, MissionStatus finalStatus, long wealthDistributed)
        {
            OccurredDay = occurredDay;
            MissionId = missionId;
            FinalStatus = finalStatus;
            WealthDistributed = wealthDistributed;
        }
    }

    public sealed class RelationshipChangedEvent : IGameEvent
    {
        public long OccurredDay { get; }
        public EntityId CharacterAId { get; }
        public EntityId CharacterBId { get; }
        public RelationshipKind Kind { get; }
        public int Affinity { get; }

        public RelationshipChangedEvent(long occurredDay, EntityId characterAId, EntityId characterBId, RelationshipKind kind, int affinity)
        {
            OccurredDay = occurredDay;
            CharacterAId = characterAId;
            CharacterBId = characterBId;
            Kind = kind;
            Affinity = affinity;
        }
    }

    public sealed class WorldEventTriggeredEvent : IGameEvent
    {
        public long OccurredDay { get; }
        public EntityId EventId { get; }
        public string TemplateId { get; }
        public string Title { get; }

        public WorldEventTriggeredEvent(long occurredDay, EntityId eventId, string templateId, string title)
        {
            OccurredDay = occurredDay;
            EventId = eventId;
            TemplateId = templateId;
            Title = title;
        }
    }

    public sealed class WorldEventResolvedEvent : IGameEvent
    {
        public long OccurredDay { get; }
        public EntityId EventId { get; }
        public string OptionId { get; }

        public WorldEventResolvedEvent(long occurredDay, EntityId eventId, string optionId)
        {
            OccurredDay = occurredDay;
            EventId = eventId;
            OptionId = optionId;
        }
    }

    public sealed class BloodlineAwakenedEvent : IGameEvent
    {
        public long OccurredDay { get; }
        public EntityId CharacterId { get; }
        public string BloodlineId { get; }
        public int Purity { get; }

        public BloodlineAwakenedEvent(long occurredDay, EntityId characterId, string bloodlineId, int purity)
        {
            OccurredDay = occurredDay;
            CharacterId = characterId;
            BloodlineId = bloodlineId;
            Purity = purity;
        }
    }

    public sealed class CharactersMarriedEvent : IGameEvent
    {
        public long OccurredDay { get; }
        public EntityId SpouseAId { get; }
        public EntityId SpouseBId { get; }
        public EntityId ClanId { get; }

        public CharactersMarriedEvent(long occurredDay, EntityId spouseAId, EntityId spouseBId, EntityId clanId)
        {
            OccurredDay = occurredDay;
            SpouseAId = spouseAId;
            SpouseBId = spouseBId;
            ClanId = clanId;
        }
    }

    public sealed class CharacterBornEvent : IGameEvent
    {
        public long OccurredDay { get; }
        public EntityId ChildId { get; }
        public EntityId FatherId { get; }
        public EntityId MotherId { get; }
        public EntityId ClanId { get; }
        public string BloodlineId { get; }

        public CharacterBornEvent(long occurredDay, EntityId childId, EntityId fatherId, EntityId motherId, EntityId clanId, string bloodlineId)
        {
            OccurredDay = occurredDay;
            ChildId = childId;
            FatherId = fatherId;
            MotherId = motherId;
            ClanId = clanId;
            BloodlineId = bloodlineId;
        }
    }

    public sealed class CharacterDiedEvent : IGameEvent
    {
        public long OccurredDay { get; }
        public EntityId CharacterId { get; }
        public int AgeYears { get; }
        public string CauseOfDeath { get; }

        public CharacterDiedEvent(long occurredDay, EntityId characterId, int ageYears, string causeOfDeath)
        {
            OccurredDay = occurredDay;
            CharacterId = characterId;
            AgeYears = ageYears;
            CauseOfDeath = causeOfDeath;
        }
    }

    public sealed class SuccessionOccurredEvent : IGameEvent
    {
        public long OccurredDay { get; }
        public EntityId OrganizationId { get; }
        public EntityId PreviousLeaderId { get; }
        public EntityId NewLeaderId { get; }
        public bool IsPlayerProtagonistSwitch { get; }

        public SuccessionOccurredEvent(
            long occurredDay,
            EntityId organizationId,
            EntityId previousLeaderId,
            EntityId newLeaderId,
            bool isPlayerProtagonistSwitch)
        {
            OccurredDay = occurredDay;
            OrganizationId = organizationId;
            PreviousLeaderId = previousLeaderId;
            NewLeaderId = newLeaderId;
            IsPlayerProtagonistSwitch = isPlayerProtagonistSwitch;
        }
    }

    public sealed class ClanRoleChangedEvent : IGameEvent
    {
        public long OccurredDay { get; }
        public EntityId ClanId { get; }
        public EntityId CharacterId { get; }
        public ClanRole PreviousRole { get; }
        public ClanRole NewRole { get; }

        public ClanRoleChangedEvent(
            long occurredDay,
            EntityId clanId,
            EntityId characterId,
            ClanRole previousRole,
            ClanRole newRole)
        {
            OccurredDay = occurredDay;
            ClanId = clanId;
            CharacterId = characterId;
            PreviousRole = previousRole;
            NewRole = newRole;
        }
    }

    public sealed class ClanCouncilConvenedEvent : IGameEvent
    {
        public long OccurredDay { get; }
        public EntityId ClanId { get; }
        public ClanCouncilProposalType ProposalType { get; }
        public bool Passed { get; }
        public int VotesFor { get; }
        public int VotesAgainst { get; }

        public ClanCouncilConvenedEvent(
            long occurredDay,
            EntityId clanId,
            ClanCouncilProposalType proposalType,
            bool passed,
            int votesFor,
            int votesAgainst)
        {
            OccurredDay = occurredDay;
            ClanId = clanId;
            ProposalType = proposalType;
            Passed = passed;
            VotesFor = votesFor;
            VotesAgainst = votesAgainst;
        }
    }

    public sealed class ClanCoupOccurredEvent : IGameEvent
    {
        public long OccurredDay { get; }
        public EntityId ClanId { get; }
        public EntityId ChallengerId { get; }
        public EntityId PreviousLeaderId { get; }
        public bool Succeeded { get; }

        public ClanCoupOccurredEvent(
            long occurredDay,
            EntityId clanId,
            EntityId challengerId,
            EntityId previousLeaderId,
            bool succeeded)
        {
            OccurredDay = occurredDay;
            ClanId = clanId;
            ChallengerId = challengerId;
            PreviousLeaderId = previousLeaderId;
            Succeeded = succeeded;
        }
    }

    public sealed class VillageDepartmentHeadChangedEvent : IGameEvent
    {
        public long OccurredDay { get; }
        public EntityId VillageId { get; }
        public VillageDepartmentType Department { get; }
        public EntityId PreviousHeadId { get; }
        public EntityId NewHeadId { get; }

        public VillageDepartmentHeadChangedEvent(
            long occurredDay,
            EntityId villageId,
            VillageDepartmentType department,
            EntityId previousHeadId,
            EntityId newHeadId)
        {
            OccurredDay = occurredDay;
            VillageId = villageId;
            Department = department;
            PreviousHeadId = previousHeadId;
            NewHeadId = newHeadId;
        }
    }

    public sealed class VillageDepartmentUpgradedEvent : IGameEvent
    {
        public long OccurredDay { get; }
        public EntityId VillageId { get; }
        public VillageDepartmentType Department { get; }
        public int NewLevel { get; }
        public long Cost { get; }

        public VillageDepartmentUpgradedEvent(
            long occurredDay,
            EntityId villageId,
            VillageDepartmentType department,
            int newLevel,
            long cost)
        {
            OccurredDay = occurredDay;
            VillageId = villageId;
            Department = department;
            NewLevel = newLevel;
            Cost = cost;
        }
    }

    public sealed class VillagePolicyChangedEvent : IGameEvent
    {
        public long OccurredDay { get; }
        public EntityId VillageId { get; }
        public int PreviousTaxRatePermille { get; }
        public int NewTaxRatePermille { get; }

        public VillagePolicyChangedEvent(
            long occurredDay,
            EntityId villageId,
            int previousTaxRatePermille,
            int newTaxRatePermille)
        {
            OccurredDay = occurredDay;
            VillageId = villageId;
            PreviousTaxRatePermille = previousTaxRatePermille;
            NewTaxRatePermille = newTaxRatePermille;
        }
    }

    public sealed class VillageMonthlyLedgerRecordedEvent : IGameEvent
    {
        public long OccurredDay { get; }
        public EntityId VillageId { get; }
        public long NetBalance { get; }
        public long EndingTreasury { get; }
        public int UnpaidSalariesCount { get; }

        public VillageMonthlyLedgerRecordedEvent(
            long occurredDay,
            EntityId villageId,
            long netBalance,
            long endingTreasury,
            int unpaidSalariesCount)
        {
            OccurredDay = occurredDay;
            VillageId = villageId;
            NetBalance = netBalance;
            EndingTreasury = endingTreasury;
            UnpaidSalariesCount = unpaidSalariesCount;
        }
    }

    public sealed class PermissionDelegatedEvent : IGameEvent
    {
        public long OccurredDay { get; }
        public EntityId TargetEntityId { get; }
        public PermissionScope Scope { get; }
        public EntityId DelegateCharacterId { get; }

        public PermissionDelegatedEvent(
            long occurredDay,
            EntityId targetEntityId,
            PermissionScope scope,
            EntityId delegateCharacterId)
        {
            OccurredDay = occurredDay;
            TargetEntityId = targetEntityId;
            Scope = scope;
            DelegateCharacterId = delegateCharacterId;
        }
    }

    public sealed class PermissionReclaimedEvent : IGameEvent
    {
        public long OccurredDay { get; }
        public EntityId TargetEntityId { get; }
        public PermissionScope Scope { get; }
        public EntityId PreviousDelegateId { get; }
        public string Reason { get; }

        public PermissionReclaimedEvent(
            long occurredDay,
            EntityId targetEntityId,
            PermissionScope scope,
            EntityId previousDelegateId,
            string reason)
        {
            OccurredDay = occurredDay;
            TargetEntityId = targetEntityId;
            Scope = scope;
            PreviousDelegateId = previousDelegateId;
            Reason = reason ?? string.Empty;
        }
    }

    public sealed class DelegatedActionExecutedEvent : IGameEvent
    {
        public long OccurredDay { get; }
        public EntityId DelegateCharacterId { get; }
        public EntityId TargetEntityId { get; }
        public PermissionScope Scope { get; }
        public string ActionSummary { get; }

        public DelegatedActionExecutedEvent(
            long occurredDay,
            EntityId delegateCharacterId,
            EntityId targetEntityId,
            PermissionScope scope,
            string actionSummary)
        {
            OccurredDay = occurredDay;
            DelegateCharacterId = delegateCharacterId;
            TargetEntityId = targetEntityId;
            Scope = scope;
            ActionSummary = actionSummary ?? string.Empty;
        }
    }

    public sealed class ControlledCharacterSwitchedEvent : IGameEvent
    {
        public long OccurredDay { get; }
        public EntityId PreviousCharacterId { get; }
        public EntityId NewCharacterId { get; }

        public ControlledCharacterSwitchedEvent(
            long occurredDay,
            EntityId previousCharacterId,
            EntityId newCharacterId)
        {
            OccurredDay = occurredDay;
            PreviousCharacterId = previousCharacterId;
            NewCharacterId = newCharacterId;
        }
    }

    public sealed class DiplomaticStanceChangedEvent : IGameEvent
    {
        public long OccurredDay { get; }
        public EntityId VillageAId { get; }
        public EntityId VillageBId { get; }
        public DiplomaticStance PreviousStance { get; }
        public DiplomaticStance NewStance { get; }

        public DiplomaticStanceChangedEvent(
            long occurredDay,
            EntityId villageAId,
            EntityId villageBId,
            DiplomaticStance previousStance,
            DiplomaticStance newStance)
        {
            OccurredDay = occurredDay;
            VillageAId = villageAId;
            VillageBId = villageBId;
            PreviousStance = previousStance;
            NewStance = newStance;
        }
    }

    public sealed class WarDeclaredEvent : IGameEvent
    {
        public long OccurredDay { get; }
        public EntityId WarId { get; }
        public EntityId AttackerVillageId { get; }
        public EntityId DefenderVillageId { get; }

        public WarDeclaredEvent(long occurredDay, EntityId warId, EntityId attackerVillageId, EntityId defenderVillageId)
        {
            OccurredDay = occurredDay;
            WarId = warId;
            AttackerVillageId = attackerVillageId;
            DefenderVillageId = defenderVillageId;
        }
    }

    public sealed class WarEndedEvent : IGameEvent
    {
        public long OccurredDay { get; }
        public EntityId WarId { get; }
        public EntityId WinnerVillageId { get; }
        public EntityId LoserVillageId { get; }
        public int FinalWarScore { get; }

        public WarEndedEvent(long occurredDay, EntityId warId, EntityId winnerVillageId, EntityId loserVillageId, int finalWarScore)
        {
            OccurredDay = occurredDay;
            WarId = warId;
            WinnerVillageId = winnerVillageId;
            LoserVillageId = loserVillageId;
            FinalWarScore = finalWarScore;
        }
    }

    public sealed class RegionOwnershipChangedEvent : IGameEvent
    {
        public long OccurredDay { get; }
        public EntityId RegionId { get; }
        public EntityId PreviousVillageId { get; }
        public EntityId NewVillageId { get; }

        public RegionOwnershipChangedEvent(long occurredDay, EntityId regionId, EntityId previousVillageId, EntityId newVillageId)
        {
            OccurredDay = occurredDay;
            RegionId = regionId;
            PreviousVillageId = previousVillageId;
            NewVillageId = newVillageId;
        }
    }

    public sealed class CharacterDefectedEvent : IGameEvent
    {
        public long OccurredDay { get; }
        public EntityId CharacterId { get; }
        public EntityId PreviousVillageId { get; }
        public EntityId OrganizationId { get; }
        public long Bounty { get; }

        public CharacterDefectedEvent(long occurredDay, EntityId characterId, EntityId previousVillageId, EntityId organizationId, long bounty)
        {
            OccurredDay = occurredDay;
            CharacterId = characterId;
            PreviousVillageId = previousVillageId;
            OrganizationId = organizationId;
            Bounty = bounty;
        }
    }

    public sealed class BountyClaimedEvent : IGameEvent
    {
        public long OccurredDay { get; }
        public EntityId HunterId { get; }
        public EntityId TargetRogueId { get; }
        public long BountyAmount { get; }

        public BountyClaimedEvent(long occurredDay, EntityId hunterId, EntityId targetRogueId, long bountyAmount)
        {
            OccurredDay = occurredDay;
            HunterId = hunterId;
            TargetRogueId = targetRogueId;
            BountyAmount = bountyAmount;
        }
    }

    public sealed class SecretRealmExploredEvent : IGameEvent
    {
        public long OccurredDay { get; }
        public EntityId ExplorerId { get; }
        public EntityId RegionId { get; }
        public string EncounterKind { get; }
        public long WealthGained { get; }

        public SecretRealmExploredEvent(long occurredDay, EntityId explorerId, EntityId regionId, string encounterKind, long wealthGained)
        {
            OccurredDay = occurredDay;
            ExplorerId = explorerId;
            RegionId = regionId;
            EncounterKind = encounterKind ?? string.Empty;
            WealthGained = wealthGained;
        }
    }

    public sealed class SummonContractSignedEvent : IGameEvent
    {
        public long OccurredDay { get; }
        public EntityId CharacterId { get; }
        public string SummonId { get; }
        public long FeePaid { get; }

        public SummonContractSignedEvent(long occurredDay, EntityId characterId, string summonId, long feePaid)
        {
            OccurredDay = occurredDay;
            CharacterId = characterId;
            SummonId = summonId ?? string.Empty;
            FeePaid = feePaid;
        }
    }
}
