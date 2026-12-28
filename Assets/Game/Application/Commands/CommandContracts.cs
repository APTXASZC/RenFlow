using System;
using System.Collections.Generic;
using Nindoryu.Core.Common;
using Nindoryu.Core.EventBus;
using Nindoryu.Domain.Characters;
using Nindoryu.Domain.Configs;
using Nindoryu.Domain.Player;
using Nindoryu.Domain.World;

namespace Nindoryu.Application.Commands
{
    public interface IGameCommand
    {
        EntityId TargetEntityId { get; }
        PermissionScope RequiredScope { get; }
    }

    public readonly struct CommandResult
    {
        public bool Success { get; }
        public string ErrorCode { get; }
        public string Message { get; }

        public CommandResult(bool success, string errorCode, string message)
        {
            Success = success;
            ErrorCode = errorCode ?? string.Empty;
            Message = message ?? string.Empty;
        }

        public static CommandResult Ok(string message = "") => new CommandResult(true, string.Empty, message);
        public static CommandResult Fail(string errorCode, string message) => new CommandResult(false, errorCode, message);
    }

    public interface ICommandHandler<in TCommand> where TCommand : IGameCommand
    {
        CommandResult Handle(WorldState world, TCommand command);
    }

    /// <summary>
    /// 多视角权限守卫：在命令执行前强制校验玩家是否对目标实体持有对应管理权限。
    /// </summary>
    public sealed class PlayerPermissionGuard
    {
        public bool CanExecute(PlayerProfile profile, IGameCommand command)
        {
            if (profile == null || command == null)
            {
                return false;
            }

            if (command.RequiredScope == PermissionScope.None)
            {
                return true;
            }

            return profile.HasPermission(command.TargetEntityId, command.RequiredScope);
        }
    }

    /// <summary>
    /// 统一命令分发入口：确保所有来自 UI 或外部的写操作都经由权限校验与受控路径进入领域层。
    /// </summary>
    public sealed class CommandDispatcher
    {
        private readonly PlayerPermissionGuard _guard;
        private readonly Dictionary<Type, Func<WorldState, IGameCommand, CommandResult>> _handlers =
            new Dictionary<Type, Func<WorldState, IGameCommand, CommandResult>>();

        public CommandDispatcher(PlayerPermissionGuard guard)
        {
            _guard = guard ?? throw new ArgumentNullException(nameof(guard));
        }

        public void RegisterHandler<TCommand>(ICommandHandler<TCommand> handler) where TCommand : IGameCommand
        {
            if (handler == null) throw new ArgumentNullException(nameof(handler));
            _handlers[typeof(TCommand)] = (world, cmd) => handler.Handle(world, (TCommand)cmd);
        }

        public CommandResult Dispatch(WorldState world, IGameCommand command)
        {
            if (world == null) return CommandResult.Fail("WORLD_NULL", "Active world is null.");
            if (command == null) return CommandResult.Fail("COMMAND_NULL", "Command is null.");

            if (!_guard.CanExecute(world.PlayerProfile, command))
            {
                return CommandResult.Fail(
                    "PERMISSION_DENIED",
                    "Player lacks permission " + command.RequiredScope + " for target " + command.TargetEntityId + ".");
            }

            if (!_handlers.TryGetValue(command.GetType(), out Func<WorldState, IGameCommand, CommandResult> invoker))
            {
                return CommandResult.Fail("HANDLER_NOT_FOUND", "No handler registered for " + command.GetType().Name + ".");
            }

            return invoker(world, command);
        }
    }

    /// <summary>
    /// 切换玩家管理视角命令（支持个人/忍族/忍村/观察者视角自由切换，不改变世界模拟时间）。
    /// </summary>
    public sealed class SwitchViewModeCommand : IGameCommand
    {
        public PlayerViewMode NewViewMode { get; }
        public EntityId TargetEntityId { get; }
        public PermissionScope RequiredScope { get; }

        public SwitchViewModeCommand(PlayerViewMode newViewMode, EntityId targetEntityId)
        {
            NewViewMode = newViewMode;
            TargetEntityId = targetEntityId;
            RequiredScope = ResolveScope(newViewMode);
        }

        private static PermissionScope ResolveScope(PlayerViewMode mode)
        {
            switch (mode)
            {
                case PlayerViewMode.Personal: return PermissionScope.PersonalControl;
                case PlayerViewMode.Clan: return PermissionScope.ClanManagement;
                case PlayerViewMode.Village: return PermissionScope.VillageAdministration;
                case PlayerViewMode.WorldObserver: return PermissionScope.None;
                default: return PermissionScope.None;
            }
        }
    }

    public sealed class SwitchViewModeHandler : ICommandHandler<SwitchViewModeCommand>
    {
        private readonly IEventBus _eventBus;

        public SwitchViewModeHandler(IEventBus eventBus)
        {
            _eventBus = eventBus ?? throw new ArgumentNullException(nameof(eventBus));
        }

        public CommandResult Handle(WorldState world, SwitchViewModeCommand command)
        {
            PlayerViewMode previous = world.PlayerProfile.CurrentViewMode;
            world.PlayerProfile.CurrentViewMode = command.NewViewMode;
            world.PlayerProfile.SelectedEntityId = command.TargetEntityId;

            _eventBus.Publish(new ViewModeChangedEvent(
                world.CurrentDay,
                previous,
                command.NewViewMode,
                command.TargetEntityId));

            return CommandResult.Ok("View mode switched to " + command.NewViewMode);
        }
    }

    /// <summary>
    /// 忍族津贴发放命令（受 ClanManagement 权限保护，演示资产隔离与强校验）。
    /// </summary>
    public sealed class GrantClanAllowanceCommand : IGameCommand
    {
        public EntityId ClanId { get; }
        public EntityId MemberCharacterId { get; }
        public long Amount { get; }

        public EntityId TargetEntityId => ClanId;
        public PermissionScope RequiredScope => PermissionScope.ClanManagement;

        public GrantClanAllowanceCommand(EntityId clanId, EntityId memberCharacterId, long amount)
        {
            ClanId = clanId;
            MemberCharacterId = memberCharacterId;
            Amount = amount;
        }
    }

    public sealed class GrantClanAllowanceHandler : ICommandHandler<GrantClanAllowanceCommand>
    {
        private readonly Func<GlobalBalanceConfig> _balanceProvider;

        public GrantClanAllowanceHandler()
        {
        }

        public GrantClanAllowanceHandler(Func<GlobalBalanceConfig> balanceProvider)
        {
            _balanceProvider = balanceProvider;
        }

        public CommandResult Handle(WorldState world, GrantClanAllowanceCommand command)
        {
            if (command.Amount <= 0)
            {
                return CommandResult.Fail("INVALID_AMOUNT", "Allowance amount must be positive.");
            }

            if (!world.Clans.TryGetValue(command.ClanId, out ClanRecord clan))
            {
                return CommandResult.Fail("CLAN_NOT_FOUND", "Clan does not exist.");
            }

            if (!world.Characters.TryGetValue(command.MemberCharacterId, out CharacterRecord member))
            {
                return CommandResult.Fail("CHARACTER_NOT_FOUND", "Character does not exist.");
            }

            if (member.ClanId != clan.Id)
            {
                return CommandResult.Fail("NOT_CLAN_MEMBER", "Character does not belong to target clan.");
            }

            if (clan.Wealth < command.Amount)
            {
                return CommandResult.Fail("INSUFFICIENT_FUNDS", "Clan treasury is insufficient.");
            }

            clan.Wealth -= command.Amount;
            member.Wealth += command.Amount;

            if (_balanceProvider != null)
            {
                GlobalBalanceConfig balance = _balanceProvider();
                int loyaltyPer100 = balance != null ? balance.AllowanceLoyaltyPer100Wealth : 4;
                int loyaltyGain = (int)((command.Amount * loyaltyPer100) / 100);
                if (loyaltyGain > 25) loyaltyGain = 25;
                if (loyaltyGain > 0)
                {
                    member.ClanLoyalty = Math.Min(100, member.ClanLoyalty + loyaltyGain);
                }
            }

            return CommandResult.Ok("Allowance granted.");
        }
    }
}
