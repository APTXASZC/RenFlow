using Nindoryu.Core.Common;
using Nindoryu.Core.EventBus;
using Nindoryu.Core.GameTime;
using Nindoryu.Domain.Characters;
using Nindoryu.Domain.Missions;
using Nindoryu.Domain.Player;
using Nindoryu.Domain.Relationships;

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
}
