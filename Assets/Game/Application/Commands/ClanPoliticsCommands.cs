using System;
using Nindoryu.Core.Common;
using Nindoryu.Core.EventBus;
using Nindoryu.Domain.Characters;
using Nindoryu.Domain.Clans;
using Nindoryu.Domain.Configs;
using Nindoryu.Domain.Player;
using Nindoryu.Domain.World;

namespace Nindoryu.Application.Commands
{
    /// <summary>
    /// 任命忍族长老命令（需具备本族管理权限）。
    /// </summary>
    public sealed class AppointClanElderCommand : IGameCommand
    {
        public EntityId ClanId { get; }
        public EntityId MemberId { get; }

        public EntityId TargetEntityId => ClanId;
        public PermissionScope RequiredScope => PermissionScope.ClanManagement;

        public AppointClanElderCommand(EntityId clanId, EntityId memberId)
        {
            ClanId = clanId;
            MemberId = memberId;
        }
    }

    public sealed class AppointClanElderHandler : ICommandHandler<AppointClanElderCommand>
    {
        private readonly Func<GlobalBalanceConfig> _balanceProvider;
        private readonly IEventBus _eventBus;

        public AppointClanElderHandler(Func<GlobalBalanceConfig> balanceProvider, IEventBus eventBus)
        {
            _balanceProvider = balanceProvider ?? throw new ArgumentNullException(nameof(balanceProvider));
            _eventBus = eventBus ?? throw new ArgumentNullException(nameof(eventBus));
        }

        public CommandResult Handle(WorldState world, AppointClanElderCommand command)
        {
            if (!ClanPoliticsSystem.AppointElder(world, command.ClanId, command.MemberId, _balanceProvider(), _eventBus, out string error))
            {
                return CommandResult.Fail("APPOINT_ELDER_REJECTED", error);
            }
            return CommandResult.Ok("Clan elder appointed.");
        }
    }

    /// <summary>
    /// 罢免忍族长老命令（需具备本族管理权限）。
    /// </summary>
    public sealed class DismissClanElderCommand : IGameCommand
    {
        public EntityId ClanId { get; }
        public EntityId MemberId { get; }

        public EntityId TargetEntityId => ClanId;
        public PermissionScope RequiredScope => PermissionScope.ClanManagement;

        public DismissClanElderCommand(EntityId clanId, EntityId memberId)
        {
            ClanId = clanId;
            MemberId = memberId;
        }
    }

    public sealed class DismissClanElderHandler : ICommandHandler<DismissClanElderCommand>
    {
        private readonly IEventBus _eventBus;

        public DismissClanElderHandler(IEventBus eventBus)
        {
            _eventBus = eventBus ?? throw new ArgumentNullException(nameof(eventBus));
        }

        public CommandResult Handle(WorldState world, DismissClanElderCommand command)
        {
            if (!ClanPoliticsSystem.DismissElder(world, command.ClanId, command.MemberId, _eventBus, out string error))
            {
                return CommandResult.Fail("DISMISS_ELDER_REJECTED", error);
            }
            return CommandResult.Ok("Clan elder dismissed.");
        }
    }

    /// <summary>
    /// 提请长老会变更忍族继承法命令（需具备本族管理权限，实际结果由长老会表决决定）。
    /// </summary>
    public sealed class ChangeSuccessionLawCommand : IGameCommand
    {
        public EntityId ClanId { get; }
        public ClanSuccessionLaw NewLaw { get; }

        public EntityId TargetEntityId => ClanId;
        public PermissionScope RequiredScope => PermissionScope.ClanManagement;

        public ChangeSuccessionLawCommand(EntityId clanId, ClanSuccessionLaw newLaw)
        {
            ClanId = clanId;
            NewLaw = newLaw;
        }
    }

    public sealed class ChangeSuccessionLawHandler : ICommandHandler<ChangeSuccessionLawCommand>
    {
        private readonly Func<GlobalBalanceConfig> _balanceProvider;
        private readonly IEventBus _eventBus;

        public ChangeSuccessionLawHandler(Func<GlobalBalanceConfig> balanceProvider, IEventBus eventBus)
        {
            _balanceProvider = balanceProvider ?? throw new ArgumentNullException(nameof(balanceProvider));
            _eventBus = eventBus ?? throw new ArgumentNullException(nameof(eventBus));
        }

        public CommandResult Handle(WorldState world, ChangeSuccessionLawCommand command)
        {
            if (!world.Clans.TryGetValue(command.ClanId, out ClanRecord clan))
            {
                return CommandResult.Fail("CLAN_NOT_FOUND", "Clan does not exist.");
            }

            EntityId proposer = world.PlayerProfile.ControlledCharacterId.IsValid
                ? world.PlayerProfile.ControlledCharacterId
                : clan.LeaderCharacterId;

            ClanCouncilVoteReport report = ClanPoliticsSystem.ConveneElderCouncil(
                world,
                command.ClanId,
                proposer,
                ClanCouncilProposalType.ChangeSuccessionLaw,
                EntityId.None,
                command.NewLaw,
                _balanceProvider(),
                _eventBus);

            return report.Passed
                ? CommandResult.Ok(report.Summary)
                : CommandResult.Fail("COUNCIL_REJECTED", report.Summary);
        }
    }

    /// <summary>
    /// 召集长老会议命令（弹劾族长动议允许本族长老凭 PersonalControl 发起；其余动议需 ClanManagement）。
    /// </summary>
    public sealed class ConveneClanCouncilCommand : IGameCommand
    {
        public EntityId ClanId { get; }
        public EntityId ProposerId { get; }
        public ClanCouncilProposalType ProposalType { get; }
        public EntityId TargetCharacterId { get; }
        public ClanSuccessionLaw ProposedLaw { get; }

        public EntityId TargetEntityId => ProposalType == ClanCouncilProposalType.CensureLeader ? ProposerId : ClanId;
        public PermissionScope RequiredScope => ProposalType == ClanCouncilProposalType.CensureLeader
            ? PermissionScope.PersonalControl
            : PermissionScope.ClanManagement;

        public ConveneClanCouncilCommand(
            EntityId clanId,
            EntityId proposerId,
            ClanCouncilProposalType proposalType,
            EntityId targetCharacterId = default,
            ClanSuccessionLaw proposedLaw = ClanSuccessionLaw.DesignatedHeir)
        {
            ClanId = clanId;
            ProposerId = proposerId;
            ProposalType = proposalType;
            TargetCharacterId = targetCharacterId;
            ProposedLaw = proposedLaw;
        }
    }

    public sealed class ConveneClanCouncilHandler : ICommandHandler<ConveneClanCouncilCommand>
    {
        private readonly Func<GlobalBalanceConfig> _balanceProvider;
        private readonly IEventBus _eventBus;

        public ConveneClanCouncilHandler(Func<GlobalBalanceConfig> balanceProvider, IEventBus eventBus)
        {
            _balanceProvider = balanceProvider ?? throw new ArgumentNullException(nameof(balanceProvider));
            _eventBus = eventBus ?? throw new ArgumentNullException(nameof(eventBus));
        }

        public CommandResult Handle(WorldState world, ConveneClanCouncilCommand command)
        {
            if (!world.Clans.TryGetValue(command.ClanId, out ClanRecord clan))
            {
                return CommandResult.Fail("CLAN_NOT_FOUND", "Clan does not exist.");
            }

            if (command.ProposalType == ClanCouncilProposalType.CensureLeader)
            {
                if (!world.Characters.TryGetValue(command.ProposerId, out CharacterRecord proposer) ||
                    !proposer.IsAlive ||
                    proposer.ClanId != clan.Id ||
                    proposer.ClanRole != ClanRole.Elder)
                {
                    return CommandResult.Fail("ONLY_ELDER_CAN_CENSURE", "Only a living clan elder can propose leader censure.");
                }
            }

            ClanCouncilVoteReport report = ClanPoliticsSystem.ConveneElderCouncil(
                world,
                command.ClanId,
                command.ProposerId,
                command.ProposalType,
                command.TargetCharacterId,
                command.ProposedLaw,
                _balanceProvider(),
                _eventBus);

            return report.Passed
                ? CommandResult.Ok(report.Summary)
                : CommandResult.Fail("COUNCIL_REJECTED", report.Summary);
        }
    }
}
