using System;
using Nindoryu.Core.Common;
using Nindoryu.Core.EventBus;
using Nindoryu.Domain.Configs;
using Nindoryu.Domain.Events;
using Nindoryu.Domain.Player;
using Nindoryu.Domain.World;

namespace Nindoryu.Application.Commands
{
    /// <summary>
    /// 处理随机世界事件选项命令（选项效果直接改变真实世界状态并可触发后续事件链）。
    /// </summary>
    public sealed class ResolveWorldEventCommand : IGameCommand
    {
        public EntityId EventId { get; }
        public string OptionId { get; }

        public EntityId TargetEntityId => EventId;
        public PermissionScope RequiredScope => PermissionScope.None;

        public ResolveWorldEventCommand(EntityId eventId, string optionId)
        {
            EventId = eventId;
            OptionId = optionId ?? string.Empty;
        }
    }

    public sealed class ResolveWorldEventHandler : ICommandHandler<ResolveWorldEventCommand>
    {
        private readonly Func<WorldEventCatalog> _catalogProvider;
        private readonly Func<GlobalBalanceConfig> _balanceProvider;
        private readonly IEventBus _eventBus;

        public ResolveWorldEventHandler(
            Func<WorldEventCatalog> catalogProvider,
            Func<GlobalBalanceConfig> balanceProvider,
            IEventBus eventBus)
        {
            _catalogProvider = catalogProvider ?? throw new ArgumentNullException(nameof(catalogProvider));
            _balanceProvider = balanceProvider ?? throw new ArgumentNullException(nameof(balanceProvider));
            _eventBus = eventBus ?? throw new ArgumentNullException(nameof(eventBus));
        }

        public CommandResult Handle(WorldState world, ResolveWorldEventCommand command)
        {
            if (!WorldEventSystem.ResolveEvent(
                world,
                command.EventId,
                command.OptionId,
                _catalogProvider(),
                _balanceProvider(),
                _eventBus,
                out string error))
            {
                return CommandResult.Fail("EVENT_RESOLVE_REJECTED", error);
            }

            return CommandResult.Ok("World event resolved.");
        }
    }
}
