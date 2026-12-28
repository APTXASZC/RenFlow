using System;
using Nindoryu.Core.Common;
using Nindoryu.Core.EventBus;
using Nindoryu.Domain.Configs;
using Nindoryu.Domain.Player;
using Nindoryu.Domain.Villages;
using Nindoryu.Domain.World;

namespace Nindoryu.Application.Commands
{
    /// <summary>
    /// 任免忍村职能部门部长命令（需具备忍村行政或全权管理权限）。
    /// </summary>
    public sealed class AppointDepartmentHeadCommand : IGameCommand
    {
        public EntityId VillageId { get; }
        public VillageDepartmentType Department { get; }
        public EntityId HeadCharacterId { get; }

        public EntityId TargetEntityId => VillageId;
        public PermissionScope RequiredScope => PermissionScope.VillageAdministration;

        public AppointDepartmentHeadCommand(EntityId villageId, VillageDepartmentType department, EntityId headCharacterId)
        {
            VillageId = villageId;
            Department = department;
            HeadCharacterId = headCharacterId;
        }
    }

    public sealed class AppointDepartmentHeadHandler : ICommandHandler<AppointDepartmentHeadCommand>
    {
        private readonly IEventBus _eventBus;

        public AppointDepartmentHeadHandler(IEventBus eventBus)
        {
            _eventBus = eventBus ?? throw new ArgumentNullException(nameof(eventBus));
        }

        public CommandResult Handle(WorldState world, AppointDepartmentHeadCommand command)
        {
            if (!VillageEconomySystem.AppointDepartmentHead(
                world,
                command.VillageId,
                command.Department,
                command.HeadCharacterId,
                _eventBus,
                out string error))
            {
                return CommandResult.Fail("APPOINT_HEAD_REJECTED", error);
            }

            return CommandResult.Ok("Department head updated.");
        }
    }

    /// <summary>
    /// 调整忍村税率命令（需具备忍村经济或全权管理权限）。
    /// </summary>
    public sealed class SetVillageTaxRateCommand : IGameCommand
    {
        public EntityId VillageId { get; }
        public int NewTaxRatePermille { get; }

        public EntityId TargetEntityId => VillageId;
        public PermissionScope RequiredScope => PermissionScope.VillageEconomy;

        public SetVillageTaxRateCommand(EntityId villageId, int newTaxRatePermille)
        {
            VillageId = villageId;
            NewTaxRatePermille = newTaxRatePermille;
        }
    }

    public sealed class SetVillageTaxRateHandler : ICommandHandler<SetVillageTaxRateCommand>
    {
        private readonly Func<GlobalBalanceConfig> _balanceProvider;
        private readonly IEventBus _eventBus;

        public SetVillageTaxRateHandler(Func<GlobalBalanceConfig> balanceProvider, IEventBus eventBus)
        {
            _balanceProvider = balanceProvider ?? throw new ArgumentNullException(nameof(balanceProvider));
            _eventBus = eventBus ?? throw new ArgumentNullException(nameof(eventBus));
        }

        public CommandResult Handle(WorldState world, SetVillageTaxRateCommand command)
        {
            if (!VillageEconomySystem.SetVillageTaxRate(
                world,
                command.VillageId,
                command.NewTaxRatePermille,
                _balanceProvider(),
                _eventBus,
                out string error))
            {
                return CommandResult.Fail("TAX_RATE_REJECTED", error);
            }

            return CommandResult.Ok("Village tax rate updated.");
        }
    }

    /// <summary>
    /// 升级忍村职能部门设施命令（按部门归属校验经济/军事/行政权限）。
    /// </summary>
    public sealed class UpgradeVillageDepartmentCommand : IGameCommand
    {
        public EntityId VillageId { get; }
        public VillageDepartmentType Department { get; }

        public EntityId TargetEntityId => VillageId;
        public PermissionScope RequiredScope
        {
            get
            {
                switch (Department)
                {
                    case VillageDepartmentType.Economy: return PermissionScope.VillageEconomy;
                    case VillageDepartmentType.Military: return PermissionScope.VillageMilitary;
                    default: return PermissionScope.VillageAdministration;
                }
            }
        }

        public UpgradeVillageDepartmentCommand(EntityId villageId, VillageDepartmentType department)
        {
            VillageId = villageId;
            Department = department;
        }
    }

    public sealed class UpgradeVillageDepartmentHandler : ICommandHandler<UpgradeVillageDepartmentCommand>
    {
        private readonly Func<GlobalBalanceConfig> _balanceProvider;
        private readonly IEventBus _eventBus;

        public UpgradeVillageDepartmentHandler(Func<GlobalBalanceConfig> balanceProvider, IEventBus eventBus)
        {
            _balanceProvider = balanceProvider ?? throw new ArgumentNullException(nameof(balanceProvider));
            _eventBus = eventBus ?? throw new ArgumentNullException(nameof(eventBus));
        }

        public CommandResult Handle(WorldState world, UpgradeVillageDepartmentCommand command)
        {
            if (!VillageEconomySystem.UpgradeDepartment(
                world,
                command.VillageId,
                command.Department,
                _balanceProvider(),
                _eventBus,
                out string error))
            {
                return CommandResult.Fail("UPGRADE_DEPT_REJECTED", error);
            }

            return CommandResult.Ok("Village department upgraded.");
        }
    }
}
