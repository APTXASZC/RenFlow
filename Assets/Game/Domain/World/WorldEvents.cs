using Nindoryu.Core.Common;
using Nindoryu.Core.EventBus;
using Nindoryu.Core.GameTime;
using Nindoryu.Domain.Characters;
using Nindoryu.Domain.Missions;
using Nindoryu.Domain.Player;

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
}
