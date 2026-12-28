using System;
using Nindoryu.Core.Common;
using Nindoryu.Core.EventBus;
using Nindoryu.Domain.Configs;
using Nindoryu.Domain.Diplomacy;
using Nindoryu.Domain.Player;
using Nindoryu.Domain.World;

namespace Nindoryu.Application.Commands
{
    /// <summary>
    /// 派遣外交使节改善双边关系命令（需具备忍村行政或全权权限）。
    /// </summary>
    public sealed class ImproveVillageRelationCommand : IGameCommand
    {
        public EntityId SenderVillageId { get; }
        public EntityId TargetVillageId { get; }

        public EntityId TargetEntityId => SenderVillageId;
        public PermissionScope RequiredScope => PermissionScope.VillageAdministration;

        public ImproveVillageRelationCommand(EntityId senderVillageId, EntityId targetVillageId)
        {
            SenderVillageId = senderVillageId;
            TargetVillageId = targetVillageId;
        }
    }

    public sealed class ImproveVillageRelationHandler : ICommandHandler<ImproveVillageRelationCommand>
    {
        private readonly IEventBus _eventBus;

        public ImproveVillageRelationHandler(IEventBus eventBus)
        {
            _eventBus = eventBus ?? throw new ArgumentNullException(nameof(eventBus));
        }

        public CommandResult Handle(WorldState world, ImproveVillageRelationCommand command)
        {
            if (!DiplomacySystem.SendDiplomaticEnvoy(world, command.SenderVillageId, command.TargetVillageId, _eventBus, out string error))
            {
                return CommandResult.Fail("ENVOY_REJECTED", error);
            }
            return CommandResult.Ok("Diplomatic envoy dispatched.");
        }
    }

    /// <summary>
    /// 缔结忍村同盟命令（需具备忍村行政或全权权限）。
    /// </summary>
    public sealed class FormVillageAllianceCommand : IGameCommand
    {
        public EntityId VillageId { get; }
        public EntityId PartnerVillageId { get; }

        public EntityId TargetEntityId => VillageId;
        public PermissionScope RequiredScope => PermissionScope.VillageAdministration;

        public FormVillageAllianceCommand(EntityId villageId, EntityId partnerVillageId)
        {
            VillageId = villageId;
            PartnerVillageId = partnerVillageId;
        }
    }

    public sealed class FormVillageAllianceHandler : ICommandHandler<FormVillageAllianceCommand>
    {
        private readonly Func<GlobalBalanceConfig> _balanceProvider;
        private readonly IEventBus _eventBus;

        public FormVillageAllianceHandler(Func<GlobalBalanceConfig> balanceProvider, IEventBus eventBus)
        {
            _balanceProvider = balanceProvider ?? throw new ArgumentNullException(nameof(balanceProvider));
            _eventBus = eventBus ?? throw new ArgumentNullException(nameof(eventBus));
        }

        public CommandResult Handle(WorldState world, FormVillageAllianceCommand command)
        {
            if (!DiplomacySystem.FormAlliance(world, command.VillageId, command.PartnerVillageId, _balanceProvider(), _eventBus, out string error))
            {
                return CommandResult.Fail("ALLIANCE_REJECTED", error);
            }
            return CommandResult.Ok("Alliance formed.");
        }
    }

    /// <summary>
    /// 忍村正式宣战命令（需具备忍村军事或全权权限）。
    /// </summary>
    public sealed class DeclareVillageWarCommand : IGameCommand
    {
        public EntityId AttackerVillageId { get; }
        public EntityId DefenderVillageId { get; }

        public EntityId TargetEntityId => AttackerVillageId;
        public PermissionScope RequiredScope => PermissionScope.VillageMilitary;

        public DeclareVillageWarCommand(EntityId attackerVillageId, EntityId defenderVillageId)
        {
            AttackerVillageId = attackerVillageId;
            DefenderVillageId = defenderVillageId;
        }
    }

    public sealed class DeclareVillageWarHandler : ICommandHandler<DeclareVillageWarCommand>
    {
        private readonly Func<GlobalBalanceConfig> _balanceProvider;
        private readonly IEventBus _eventBus;

        public DeclareVillageWarHandler(Func<GlobalBalanceConfig> balanceProvider, IEventBus eventBus)
        {
            _balanceProvider = balanceProvider ?? throw new ArgumentNullException(nameof(balanceProvider));
            _eventBus = eventBus ?? throw new ArgumentNullException(nameof(eventBus));
        }

        public CommandResult Handle(WorldState world, DeclareVillageWarCommand command)
        {
            if (!DiplomacySystem.DeclareWar(world, command.AttackerVillageId, command.DefenderVillageId, _balanceProvider(), _eventBus, out _, out string error))
            {
                return CommandResult.Fail("DECLARE_WAR_REJECTED", error);
            }
            return CommandResult.Ok("War declared.");
        }
    }

    /// <summary>
    /// 议和停战命令（需具备忍村行政或全权权限）。
    /// </summary>
    public sealed class MakeVillagePeaceCommand : IGameCommand
    {
        public EntityId VillageId { get; }
        public EntityId WarId { get; }

        public EntityId TargetEntityId => VillageId;
        public PermissionScope RequiredScope => PermissionScope.VillageAdministration;

        public MakeVillagePeaceCommand(EntityId villageId, EntityId warId)
        {
            VillageId = villageId;
            WarId = warId;
        }
    }

    public sealed class MakeVillagePeaceHandler : ICommandHandler<MakeVillagePeaceCommand>
    {
        private readonly Func<GlobalBalanceConfig> _balanceProvider;
        private readonly IEventBus _eventBus;

        public MakeVillagePeaceHandler(Func<GlobalBalanceConfig> balanceProvider, IEventBus eventBus)
        {
            _balanceProvider = balanceProvider ?? throw new ArgumentNullException(nameof(balanceProvider));
            _eventBus = eventBus ?? throw new ArgumentNullException(nameof(eventBus));
        }

        public CommandResult Handle(WorldState world, MakeVillagePeaceCommand command)
        {
            if (!world.Wars.TryGetValue(command.WarId, out WarRecord war) || !war.IsActive)
            {
                return CommandResult.Fail("WAR_NOT_FOUND", "Active war not found.");
            }

            if (war.AttackerVillageId != command.VillageId && war.DefenderVillageId != command.VillageId)
            {
                return CommandResult.Fail("NOT_WAR_PARTICIPANT", "Village is not a participant in this war.");
            }

            if (!DiplomacySystem.MakePeace(world, command.WarId, _balanceProvider(), _eventBus, out string error))
            {
                return CommandResult.Fail("PEACE_REJECTED", error);
            }
            return CommandResult.Ok("Peace treaty signed.");
        }
    }
}
