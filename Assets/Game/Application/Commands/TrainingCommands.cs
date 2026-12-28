using System;
using Nindoryu.Core.Common;
using Nindoryu.Domain.Characters;
using Nindoryu.Domain.Configs;
using Nindoryu.Domain.NinjaArts;
using Nindoryu.Domain.Player;
using Nindoryu.Domain.World;

namespace Nindoryu.Application.Commands
{
    /// <summary>
    /// 为角色排入修炼任务命令（支持个人自控权限或族长管理本族成员权限）。
    /// </summary>
    public sealed class EnqueueTrainingCommand : IGameCommand
    {
        public EntityId CharacterId { get; }
        public TrainingTask Task { get; }
        public EntityId AuthorizingClanId { get; }

        public EntityId TargetEntityId => AuthorizingClanId.IsValid ? AuthorizingClanId : CharacterId;
        public PermissionScope RequiredScope => AuthorizingClanId.IsValid ? PermissionScope.ClanManagement : PermissionScope.PersonalControl;

        public EnqueueTrainingCommand(EntityId characterId, TrainingTask task, EntityId authorizingClanId = default)
        {
            CharacterId = characterId;
            Task = task;
            AuthorizingClanId = authorizingClanId;
        }
    }

    public sealed class EnqueueTrainingHandler : ICommandHandler<EnqueueTrainingCommand>
    {
        private readonly Func<GlobalBalanceConfig> _balanceProvider;
        private readonly Func<SkillCatalog> _skillsProvider;

        public EnqueueTrainingHandler(Func<GlobalBalanceConfig> balanceProvider, Func<SkillCatalog> skillsProvider)
        {
            _balanceProvider = balanceProvider ?? throw new ArgumentNullException(nameof(balanceProvider));
            _skillsProvider = skillsProvider ?? throw new ArgumentNullException(nameof(skillsProvider));
        }

        public CommandResult Handle(WorldState world, EnqueueTrainingCommand command)
        {
            if (!world.Characters.TryGetValue(command.CharacterId, out CharacterRecord character))
            {
                return CommandResult.Fail("CHARACTER_NOT_FOUND", "Character does not exist.");
            }

            if (command.AuthorizingClanId.IsValid && character.ClanId != command.AuthorizingClanId)
            {
                return CommandResult.Fail("NOT_CLAN_MEMBER", "Character does not belong to authorizing clan.");
            }

            if (!TrainingSystem.EnqueueTask(character, command.Task, world, _balanceProvider(), _skillsProvider(), out string error))
            {
                return CommandResult.Fail("TRAINING_REJECTED", error);
            }

            return CommandResult.Ok("Training task enqueued.");
        }
    }

    /// <summary>
    /// 清空角色当前修炼队列命令（受个人自控或本族管理权限保护）。
    /// </summary>
    public sealed class ClearTrainingQueueCommand : IGameCommand
    {
        public EntityId CharacterId { get; }
        public EntityId AuthorizingClanId { get; }

        public EntityId TargetEntityId => AuthorizingClanId.IsValid ? AuthorizingClanId : CharacterId;
        public PermissionScope RequiredScope => AuthorizingClanId.IsValid ? PermissionScope.ClanManagement : PermissionScope.PersonalControl;

        public ClearTrainingQueueCommand(EntityId characterId, EntityId authorizingClanId = default)
        {
            CharacterId = characterId;
            AuthorizingClanId = authorizingClanId;
        }
    }

    public sealed class ClearTrainingQueueHandler : ICommandHandler<ClearTrainingQueueCommand>
    {
        public CommandResult Handle(WorldState world, ClearTrainingQueueCommand command)
        {
            if (!world.Characters.TryGetValue(command.CharacterId, out CharacterRecord character))
            {
                return CommandResult.Fail("CHARACTER_NOT_FOUND", "Character does not exist.");
            }

            if (command.AuthorizingClanId.IsValid && character.ClanId != command.AuthorizingClanId)
            {
                return CommandResult.Fail("NOT_CLAN_MEMBER", "Character does not belong to authorizing clan.");
            }

            character.TrainingQueue.Clear();
            return CommandResult.Ok("Training queue cleared.");
        }
    }
}
