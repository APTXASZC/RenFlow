using System;
using Nindoryu.Core.Common;
using Nindoryu.Core.EventBus;
using Nindoryu.Domain.Player;
using Nindoryu.Domain.World;

namespace Nindoryu.Application.Commands
{
    /// <summary>
    /// 将玩家持有的组织管理权限委任给 NPC 代理执行命令。
    /// </summary>
    public sealed class DelegatePermissionCommand : IGameCommand
    {
        public EntityId TargetEntityId { get; }
        public PermissionScope Scope { get; }
        public EntityId DelegateCharacterId { get; }

        public PermissionScope RequiredScope => Scope;

        public DelegatePermissionCommand(EntityId targetEntityId, PermissionScope scope, EntityId delegateCharacterId)
        {
            TargetEntityId = targetEntityId;
            Scope = scope;
            DelegateCharacterId = delegateCharacterId;
        }
    }

    public sealed class DelegatePermissionHandler : ICommandHandler<DelegatePermissionCommand>
    {
        private readonly IEventBus _eventBus;

        public DelegatePermissionHandler(IEventBus eventBus)
        {
            _eventBus = eventBus ?? throw new ArgumentNullException(nameof(eventBus));
        }

        public CommandResult Handle(WorldState world, DelegatePermissionCommand command)
        {
            if (!DelegationSystem.DelegatePermission(
                world,
                command.TargetEntityId,
                command.Scope,
                command.DelegateCharacterId,
                _eventBus,
                out string error))
            {
                return CommandResult.Fail("DELEGATE_REJECTED", error);
            }

            return CommandResult.Ok("Permission delegated to NPC.");
        }
    }

    /// <summary>
    /// 收回已委任给 NPC 代理的组织管理权限命令。
    /// </summary>
    public sealed class ReclaimDelegatedPermissionCommand : IGameCommand
    {
        public EntityId TargetEntityId { get; }
        public PermissionScope Scope { get; }
        public string Reason { get; }

        public PermissionScope RequiredScope => Scope;

        public ReclaimDelegatedPermissionCommand(EntityId targetEntityId, PermissionScope scope, string reason = "")
        {
            TargetEntityId = targetEntityId;
            Scope = scope;
            Reason = reason ?? string.Empty;
        }
    }

    public sealed class ReclaimDelegatedPermissionHandler : ICommandHandler<ReclaimDelegatedPermissionCommand>
    {
        private readonly IEventBus _eventBus;

        public ReclaimDelegatedPermissionHandler(IEventBus eventBus)
        {
            _eventBus = eventBus ?? throw new ArgumentNullException(nameof(eventBus));
        }

        public CommandResult Handle(WorldState world, ReclaimDelegatedPermissionCommand command)
        {
            if (!DelegationSystem.ReclaimDelegatedPermission(
                world,
                command.TargetEntityId,
                command.Scope,
                command.Reason,
                _eventBus,
                out string error))
            {
                return CommandResult.Fail("RECLAIM_REJECTED", error);
            }

            return CommandResult.Ok("Delegated permission reclaimed.");
        }
    }

    /// <summary>
    /// 主动切换玩家当前主控角色命令（限受控忍族成员、在世子女或家族继承人）。
    /// </summary>
    public sealed class SwitchControlledCharacterCommand : IGameCommand
    {
        public EntityId CurrentHeroId { get; }
        public EntityId NewCharacterId { get; }

        public EntityId TargetEntityId => CurrentHeroId;
        public PermissionScope RequiredScope => PermissionScope.PersonalControl;

        public SwitchControlledCharacterCommand(EntityId currentHeroId, EntityId newCharacterId)
        {
            CurrentHeroId = currentHeroId;
            NewCharacterId = newCharacterId;
        }
    }

    public sealed class SwitchControlledCharacterHandler : ICommandHandler<SwitchControlledCharacterCommand>
    {
        private readonly IEventBus _eventBus;

        public SwitchControlledCharacterHandler(IEventBus eventBus)
        {
            _eventBus = eventBus ?? throw new ArgumentNullException(nameof(eventBus));
        }

        public CommandResult Handle(WorldState world, SwitchControlledCharacterCommand command)
        {
            if (!DelegationSystem.SwitchControlledCharacter(world, command.NewCharacterId, _eventBus, out string error))
            {
                return CommandResult.Fail("SWITCH_HERO_REJECTED", error);
            }

            return CommandResult.Ok("Controlled character switched.");
        }
    }
}
