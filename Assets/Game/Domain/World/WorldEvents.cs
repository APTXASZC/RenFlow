using Nindoryu.Core.Common;
using Nindoryu.Core.EventBus;
using Nindoryu.Core.GameTime;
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
}
