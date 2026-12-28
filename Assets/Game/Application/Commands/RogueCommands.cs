using System;
using Nindoryu.Core.Common;
using Nindoryu.Core.EventBus;
using Nindoryu.Domain.Characters;
using Nindoryu.Domain.Configs;
using Nindoryu.Domain.Player;
using Nindoryu.Domain.Rogue;
using Nindoryu.Domain.World;

namespace Nindoryu.Application.Commands
{
    public sealed class DefectCharacterCommand : IGameCommand
    {
        public string CommandName => "DefectCharacter";
        public PermissionScope RequiredScope => PermissionScope.PersonalControl;
        public EntityId TargetEntityId { get; }
        public EntityId CharacterId { get; }
        public EntityId TargetOrganizationId { get; }

        public DefectCharacterCommand(EntityId characterId, EntityId targetOrganizationId = default)
        {
            CharacterId = characterId;
            TargetEntityId = characterId;
            TargetOrganizationId = targetOrganizationId;
        }
    }

    public sealed class HuntRogueBountyCommand : IGameCommand
    {
        public string CommandName => "HuntRogueBounty";
        public PermissionScope RequiredScope { get; }
        public EntityId TargetEntityId { get; }
        public EntityId HunterId { get; }
        public EntityId TargetRogueId { get; }
        public EntityId AuthTargetClanId { get; }

        public HuntRogueBountyCommand(EntityId hunterId, EntityId targetRogueId, EntityId authTargetClanId = default)
        {
            HunterId = hunterId;
            TargetRogueId = targetRogueId;
            AuthTargetClanId = authTargetClanId;
            if (authTargetClanId.IsValid)
            {
                RequiredScope = PermissionScope.ClanManagement;
                TargetEntityId = authTargetClanId;
            }
            else
            {
                RequiredScope = PermissionScope.PersonalControl;
                TargetEntityId = hunterId;
            }
        }
    }

    public sealed class ExploreSecretRealmCommand : IGameCommand
    {
        public string CommandName => "ExploreSecretRealm";
        public PermissionScope RequiredScope { get; }
        public EntityId TargetEntityId { get; }
        public EntityId ExplorerId { get; }
        public EntityId RegionId { get; }
        public EntityId AuthTargetClanId { get; }

        public ExploreSecretRealmCommand(EntityId explorerId, EntityId regionId, EntityId authTargetClanId = default)
        {
            ExplorerId = explorerId;
            RegionId = regionId;
            AuthTargetClanId = authTargetClanId;
            if (authTargetClanId.IsValid)
            {
                RequiredScope = PermissionScope.ClanManagement;
                TargetEntityId = authTargetClanId;
            }
            else
            {
                RequiredScope = PermissionScope.PersonalControl;
                TargetEntityId = explorerId;
            }
        }
    }

    public sealed class DefectCharacterHandler : ICommandHandler<DefectCharacterCommand>
    {
        private readonly Func<GlobalBalanceConfig> _balanceProvider;
        private readonly IEventBus _eventBus;

        public DefectCharacterHandler(Func<GlobalBalanceConfig> balanceProvider, IEventBus eventBus)
        {
            _balanceProvider = balanceProvider ?? throw new ArgumentNullException(nameof(balanceProvider));
            _eventBus = eventBus;
        }

        public CommandResult Handle(WorldState world, DefectCharacterCommand command)
        {
            if (!RogueAndRealmSystem.DefectCharacter(
                    world, command.CharacterId, command.TargetOrganizationId, _balanceProvider(), _eventBus, out string error))
            {
                return CommandResult.Fail("DEFECTION_FAILED", error);
            }

            return CommandResult.Ok("Defected to rogue organization.");
        }
    }

    public sealed class HuntRogueBountyHandler : ICommandHandler<HuntRogueBountyCommand>
    {
        private readonly Func<GlobalBalanceConfig> _balanceProvider;
        private readonly IEventBus _eventBus;

        public HuntRogueBountyHandler(Func<GlobalBalanceConfig> balanceProvider, IEventBus eventBus)
        {
            _balanceProvider = balanceProvider ?? throw new ArgumentNullException(nameof(balanceProvider));
            _eventBus = eventBus;
        }

        public CommandResult Handle(WorldState world, HuntRogueBountyCommand command)
        {
            if (command.AuthTargetClanId.IsValid)
            {
                if (!world.Characters.TryGetValue(command.HunterId, out CharacterRecord hunter) ||
                    hunter.ClanId != command.AuthTargetClanId)
                {
                    return CommandResult.Fail("HUNTER_CLAN_MISMATCH", "Hunter does not belong to authorized clan.");
                }
            }

            if (!RogueAndRealmSystem.ExecuteBountyHunt(
                    world, command.HunterId, command.TargetRogueId, _balanceProvider(), _eventBus, out BountyHuntResult result, out string error))
            {
                return CommandResult.Fail("BOUNTY_HUNT_FAILED", error);
            }

            return CommandResult.Ok(result.Summary);
        }
    }

    public sealed class ExploreSecretRealmHandler : ICommandHandler<ExploreSecretRealmCommand>
    {
        private readonly Func<GlobalBalanceConfig> _balanceProvider;
        private readonly IEventBus _eventBus;

        public ExploreSecretRealmHandler(Func<GlobalBalanceConfig> balanceProvider, IEventBus eventBus)
        {
            _balanceProvider = balanceProvider ?? throw new ArgumentNullException(nameof(balanceProvider));
            _eventBus = eventBus;
        }

        public CommandResult Handle(WorldState world, ExploreSecretRealmCommand command)
        {
            if (command.AuthTargetClanId.IsValid)
            {
                if (!world.Characters.TryGetValue(command.ExplorerId, out CharacterRecord explorer) ||
                    explorer.ClanId != command.AuthTargetClanId)
                {
                    return CommandResult.Fail("EXPLORER_CLAN_MISMATCH", "Explorer does not belong to authorized clan.");
                }
            }

            if (!RogueAndRealmSystem.ExploreSecretRealm(
                    world, command.ExplorerId, command.RegionId, _balanceProvider(), _eventBus, out SecretRealmOutcome outcome, out string error))
            {
                return CommandResult.Fail("SECRET_REALM_FAILED", error);
            }

            return CommandResult.Ok(outcome.Summary);
        }
    }
}
