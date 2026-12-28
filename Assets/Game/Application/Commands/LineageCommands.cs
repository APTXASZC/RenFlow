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
    /// 缔结联姻命令（支持个人自控或族长管理本族成员权限）。
    /// </summary>
    public sealed class ArrangeMarriageCommand : IGameCommand
    {
        public EntityId SpouseAId { get; }
        public EntityId SpouseBId { get; }
        public EntityId TargetClanId { get; }
        public EntityId AuthorizingClanId { get; }

        public EntityId TargetEntityId => AuthorizingClanId.IsValid ? AuthorizingClanId : SpouseAId;
        public PermissionScope RequiredScope => AuthorizingClanId.IsValid
            ? PermissionScope.ClanManagement
            : PermissionScope.PersonalControl;

        public ArrangeMarriageCommand(
            EntityId spouseAId,
            EntityId spouseBId,
            EntityId targetClanId = default,
            EntityId authorizingClanId = default)
        {
            SpouseAId = spouseAId;
            SpouseBId = spouseBId;
            TargetClanId = targetClanId;
            AuthorizingClanId = authorizingClanId;
        }
    }

    public sealed class ArrangeMarriageHandler : ICommandHandler<ArrangeMarriageCommand>
    {
        private readonly Func<GlobalBalanceConfig> _balanceProvider;
        private readonly IEventBus _eventBus;

        public ArrangeMarriageHandler(Func<GlobalBalanceConfig> balanceProvider, IEventBus eventBus)
        {
            _balanceProvider = balanceProvider ?? throw new ArgumentNullException(nameof(balanceProvider));
            _eventBus = eventBus ?? throw new ArgumentNullException(nameof(eventBus));
        }

        public CommandResult Handle(WorldState world, ArrangeMarriageCommand command)
        {
            if (command.AuthorizingClanId.IsValid)
            {
                bool aInClan = world.Characters.TryGetValue(command.SpouseAId, out CharacterRecord chA) &&
                               chA.ClanId == command.AuthorizingClanId;
                bool bInClan = world.Characters.TryGetValue(command.SpouseBId, out CharacterRecord chB) &&
                               chB.ClanId == command.AuthorizingClanId;
                if (!aInClan && !bInClan)
                {
                    return CommandResult.Fail("NOT_CLAN_MEMBER", "At least one spouse must belong to authorizing clan.");
                }
            }

            if (!LineageSystem.ArrangeMarriage(
                world,
                command.SpouseAId,
                command.SpouseBId,
                command.TargetClanId,
                _balanceProvider(),
                _eventBus,
                out string error))
            {
                return CommandResult.Fail("MARRIAGE_REJECTED", error);
            }

            return CommandResult.Ok("Marriage arranged.");
        }
    }

    /// <summary>
    /// 指定忍族继承人命令（需具备本族管理权限）。
    /// </summary>
    public sealed class DesignateClanHeirCommand : IGameCommand
    {
        public EntityId ClanId { get; }
        public EntityId HeirCharacterId { get; }

        public EntityId TargetEntityId => ClanId;
        public PermissionScope RequiredScope => PermissionScope.ClanManagement;

        public DesignateClanHeirCommand(EntityId clanId, EntityId heirCharacterId)
        {
            ClanId = clanId;
            HeirCharacterId = heirCharacterId;
        }
    }

    public sealed class DesignateClanHeirHandler : ICommandHandler<DesignateClanHeirCommand>
    {
        public CommandResult Handle(WorldState world, DesignateClanHeirCommand command)
        {
            if (!world.Clans.TryGetValue(command.ClanId, out ClanRecord clan))
            {
                return CommandResult.Fail("CLAN_NOT_FOUND", "Clan does not exist.");
            }

            if (!world.Characters.TryGetValue(command.HeirCharacterId, out CharacterRecord heir) || !heir.IsAlive)
            {
                return CommandResult.Fail("HEIR_INVALID", "Heir character does not exist or is deceased.");
            }

            if (heir.ClanId != clan.Id)
            {
                return CommandResult.Fail("NOT_CLAN_MEMBER", "Designated heir must belong to the clan.");
            }

            if (heir.Id == clan.LeaderCharacterId)
            {
                return CommandResult.Fail("HEIR_IS_LEADER", "Current clan leader cannot be designated as heir.");
            }

            clan.HeirCharacterId = heir.Id;
            ClanPoliticsSystem.SynchronizeClanRoles(world, clan);
            heir.AddBiography(world.CurrentDay, "Succession", "被立为 " + clan.Name + " 继承人。", clan.Id);
            world.AddHistory("HeirDesignated", heir.Name + " 被立为 " + clan.Name + " 继承人。", clan.Id, heir.Id);
            return CommandResult.Ok("Clan heir designated.");
        }
    }
}
