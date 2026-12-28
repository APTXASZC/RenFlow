using System;
using System.Collections.Generic;
using Nindoryu.Core.Common;
using Nindoryu.Core.EventBus;
using Nindoryu.Domain.Battle;
using Nindoryu.Domain.Configs;
using Nindoryu.Domain.Missions;
using Nindoryu.Domain.Player;
using Nindoryu.Domain.World;

namespace Nindoryu.Application.Commands
{
    /// <summary>
    /// 派遣小队执行任务命令（支持个人单人接取或族长委派本族小队）。
    /// </summary>
    public sealed class DispatchMissionCommand : IGameCommand
    {
        public EntityId MissionId { get; }
        public IReadOnlyList<EntityId> SquadCharacterIds { get; }
        public MissionResolutionMode ResolutionMode { get; }
        public EntityId AuthorizingClanId { get; }

        public EntityId TargetEntityId => AuthorizingClanId.IsValid
            ? AuthorizingClanId
            : (SquadCharacterIds != null && SquadCharacterIds.Count > 0 ? SquadCharacterIds[0] : EntityId.None);

        public PermissionScope RequiredScope => AuthorizingClanId.IsValid
            ? PermissionScope.ClanManagement
            : PermissionScope.PersonalControl;

        public DispatchMissionCommand(
            EntityId missionId,
            IReadOnlyList<EntityId> squadCharacterIds,
            MissionResolutionMode resolutionMode = MissionResolutionMode.AutoResolve,
            EntityId authorizingClanId = default)
        {
            MissionId = missionId;
            SquadCharacterIds = squadCharacterIds ?? new EntityId[0];
            ResolutionMode = resolutionMode;
            AuthorizingClanId = authorizingClanId;
        }
    }

    public sealed class DispatchMissionHandler : ICommandHandler<DispatchMissionCommand>
    {
        private readonly Func<MissionCatalog> _missionsProvider;
        private readonly Func<GlobalBalanceConfig> _balanceProvider;

        public DispatchMissionHandler(Func<MissionCatalog> missionsProvider, Func<GlobalBalanceConfig> balanceProvider)
        {
            _missionsProvider = missionsProvider ?? throw new ArgumentNullException(nameof(missionsProvider));
            _balanceProvider = balanceProvider ?? throw new ArgumentNullException(nameof(balanceProvider));
        }

        public CommandResult Handle(WorldState world, DispatchMissionCommand command)
        {
            if (!command.AuthorizingClanId.IsValid)
            {
                if (command.SquadCharacterIds.Count != 1 ||
                    command.SquadCharacterIds[0] != world.PlayerProfile.ControlledCharacterId)
                {
                    return CommandResult.Fail("PERSONAL_SOLO_ONLY", "Personal dispatch can only assign the controlled character.");
                }
            }

            if (!MissionSystem.AssignSquad(
                world,
                command.MissionId,
                command.SquadCharacterIds,
                command.AuthorizingClanId,
                command.ResolutionMode,
                _missionsProvider(),
                _balanceProvider(),
                out string error))
            {
                return CommandResult.Fail("MISSION_DISPATCH_REJECTED", error);
            }

            return CommandResult.Ok("Mission squad dispatched.");
        }
    }

    /// <summary>
    /// 结算玩家手动指挥完成的任务战棋战斗命令（与自动推演共用 MissionSystem.SettleMissionBattleOutcome）。
    /// </summary>
    public sealed class SettleManualMissionBattleCommand : IGameCommand
    {
        public EntityId MissionId { get; }
        public BattleEngine CompletedBattle { get; }
        public EntityId AuthorizingClanId { get; }

        public EntityId TargetEntityId => AuthorizingClanId.IsValid ? AuthorizingClanId : EntityId.None;
        public PermissionScope RequiredScope => AuthorizingClanId.IsValid ? PermissionScope.ClanManagement : PermissionScope.None;

        public SettleManualMissionBattleCommand(
            EntityId missionId,
            BattleEngine completedBattle,
            EntityId authorizingClanId = default)
        {
            MissionId = missionId;
            CompletedBattle = completedBattle;
            AuthorizingClanId = authorizingClanId;
        }
    }

    public sealed class SettleManualMissionBattleHandler : ICommandHandler<SettleManualMissionBattleCommand>
    {
        private readonly Func<GlobalBalanceConfig> _balanceProvider;
        private readonly IEventBus _eventBus;

        public SettleManualMissionBattleHandler(Func<GlobalBalanceConfig> balanceProvider, IEventBus eventBus)
        {
            _balanceProvider = balanceProvider ?? throw new ArgumentNullException(nameof(balanceProvider));
            _eventBus = eventBus ?? throw new ArgumentNullException(nameof(eventBus));
        }

        public CommandResult Handle(WorldState world, SettleManualMissionBattleCommand command)
        {
            if (command.CompletedBattle == null)
            {
                return CommandResult.Fail("BATTLE_NULL", "CompletedBattle cannot be null.");
            }

            if (!world.Missions.TryGetValue(command.MissionId, out MissionRecord mission))
            {
                return CommandResult.Fail("MISSION_NOT_FOUND", "Mission does not exist.");
            }

            if (mission.Status != MissionStatus.PendingBattle)
            {
                return CommandResult.Fail("MISSION_NOT_PENDING_BATTLE", "Mission is not awaiting manual battle settlement.");
            }

            if (command.AuthorizingClanId.IsValid && mission.AssignedClanId != command.AuthorizingClanId)
            {
                return CommandResult.Fail("NOT_CLAN_MISSION", "Mission is not assigned to authorizing clan.");
            }

            if (command.CompletedBattle.Outcome == BattleOutcome.InProgress)
            {
                return CommandResult.Fail("BATTLE_NOT_FINISHED", "Battle must finish before settling mission.");
            }

            MissionSystem.SettleMissionBattleOutcome(world, command.MissionId, command.CompletedBattle, _balanceProvider(), _eventBus);
            return CommandResult.Ok("Manual mission battle settled.");
        }
    }
}
