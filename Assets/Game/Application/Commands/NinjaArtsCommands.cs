using System;
using Nindoryu.Core.Common;
using Nindoryu.Core.EventBus;
using Nindoryu.Domain.Characters;
using Nindoryu.Domain.NinjaArts;
using Nindoryu.Domain.Player;
using Nindoryu.Domain.World;

namespace Nindoryu.Application.Commands
{
    public sealed class SignSummonContractCommand : IGameCommand
    {
        public string CommandName => "SignSummonContract";
        public PermissionScope RequiredScope { get; }
        public EntityId TargetEntityId { get; }
        public EntityId CharacterId { get; }
        public string SummonId { get; }
        public EntityId AuthTargetClanId { get; }

        public SignSummonContractCommand(EntityId characterId, string summonId, EntityId authTargetClanId = default)
        {
            CharacterId = characterId;
            SummonId = summonId ?? string.Empty;
            AuthTargetClanId = authTargetClanId;
            if (authTargetClanId.IsValid)
            {
                RequiredScope = PermissionScope.ClanManagement;
                TargetEntityId = authTargetClanId;
            }
            else
            {
                RequiredScope = PermissionScope.PersonalControl;
                TargetEntityId = characterId;
            }
        }
    }

    public sealed class LearnNinjaSkillCommand : IGameCommand
    {
        public string CommandName => "LearnNinjaSkill";
        public PermissionScope RequiredScope { get; }
        public EntityId TargetEntityId { get; }
        public EntityId CharacterId { get; }
        public string SkillId { get; }
        public EntityId AuthTargetClanId { get; }

        public LearnNinjaSkillCommand(EntityId characterId, string skillId, EntityId authTargetClanId = default)
        {
            CharacterId = characterId;
            SkillId = skillId ?? string.Empty;
            AuthTargetClanId = authTargetClanId;
            if (authTargetClanId.IsValid)
            {
                RequiredScope = PermissionScope.ClanManagement;
                TargetEntityId = authTargetClanId;
            }
            else
            {
                RequiredScope = PermissionScope.PersonalControl;
                TargetEntityId = characterId;
            }
        }
    }

    public sealed class SignSummonContractHandler : ICommandHandler<SignSummonContractCommand>
    {
        private readonly Func<SummonCatalog> _summonsProvider;
        private readonly Func<SkillCatalog> _skillsProvider;
        private readonly IEventBus _eventBus;

        public SignSummonContractHandler(
            Func<SummonCatalog> summonsProvider,
            Func<SkillCatalog> skillsProvider,
            IEventBus eventBus)
        {
            _summonsProvider = summonsProvider ?? throw new ArgumentNullException(nameof(summonsProvider));
            _skillsProvider = skillsProvider ?? throw new ArgumentNullException(nameof(skillsProvider));
            _eventBus = eventBus;
        }

        public CommandResult Handle(WorldState world, SignSummonContractCommand command)
        {
            if (!world.Characters.TryGetValue(command.CharacterId, out CharacterRecord ch) || !ch.IsAlive)
            {
                return CommandResult.Fail("CHARACTER_INVALID", "Character does not exist or is deceased.");
            }

            if (command.AuthTargetClanId.IsValid && ch.ClanId != command.AuthTargetClanId)
            {
                return CommandResult.Fail("CLAN_MISMATCH", "Character does not belong to authorized clan.");
            }

            SummonCatalog summons = _summonsProvider();
            if (summons == null || !summons.TryGet(command.SummonId, out SummonConfig summon))
            {
                return CommandResult.Fail("SUMMON_NOT_FOUND", "Unknown summon contract: " + command.SummonId);
            }

            if (ch.Attributes.Mind < summon.RequiredMind || ch.Attributes.ChakraControl < summon.RequiredChakraControl)
            {
                return CommandResult.Fail("PREREQUISITE_NOT_MET", "Character does not meet Mind/ChakraControl requirements for summon contract.");
            }

            long fee = Math.Max(0L, summon.ContractFee);
            if (command.AuthTargetClanId.IsValid && world.Clans.TryGetValue(command.AuthTargetClanId, out ClanRecord clan))
            {
                if (clan.Wealth < fee)
                {
                    return CommandResult.Fail("INSUFFICIENT_FUNDS", "Clan treasury is insufficient for summon contract fee.");
                }
                clan.Wealth -= fee;
            }
            else
            {
                if (ch.Wealth < fee)
                {
                    return CommandResult.Fail("INSUFFICIENT_FUNDS", "Character wealth is insufficient for summon contract fee.");
                }
                ch.Wealth -= fee;
            }

            ch.SummonContractId = summon.SummonId;

            SkillCatalog skills = _skillsProvider();
            if (skills != null && skills.TryGet("sk_summon_contract_beast", out SkillConfig summonSkill) &&
                !SkillLearningService.HasSkill(ch, summonSkill.SkillId))
            {
                SkillLearningService.LearnSkill(ch, summonSkill, ignorePrerequisites: true);
            }

            ch.AddBiography(world.CurrentDay, "Summon", "缔结通灵契约【" + summon.Name + "】（耗资 " + fee + " 两）。", ch.ClanId);
            world.AddHistory("SummonContractSigned", ch.Name + " 与【" + summon.Name + "】缔结通灵契约。", ch.Id, ch.ClanId);
            _eventBus?.Publish(new SummonContractSignedEvent(world.CurrentDay, ch.Id, summon.SummonId, fee));

            return CommandResult.Ok("Signed summon contract: " + summon.Name);
        }
    }

    public sealed class LearnNinjaSkillHandler : ICommandHandler<LearnNinjaSkillCommand>
    {
        private readonly Func<SkillCatalog> _skillsProvider;

        public LearnNinjaSkillHandler(Func<SkillCatalog> skillsProvider)
        {
            _skillsProvider = skillsProvider ?? throw new ArgumentNullException(nameof(skillsProvider));
        }

        public CommandResult Handle(WorldState world, LearnNinjaSkillCommand command)
        {
            if (!world.Characters.TryGetValue(command.CharacterId, out CharacterRecord ch) || !ch.IsAlive)
            {
                return CommandResult.Fail("CHARACTER_INVALID", "Character does not exist or is deceased.");
            }

            if (command.AuthTargetClanId.IsValid && ch.ClanId != command.AuthTargetClanId)
            {
                return CommandResult.Fail("CLAN_MISMATCH", "Character does not belong to authorized clan.");
            }

            SkillCatalog skills = _skillsProvider();
            if (skills == null || !skills.TryGet(command.SkillId, out SkillConfig skill))
            {
                return CommandResult.Fail("SKILL_NOT_FOUND", "Unknown skill: " + command.SkillId);
            }

            if (SkillLearningService.HasSkill(ch, skill.SkillId))
            {
                return CommandResult.Fail("ALREADY_LEARNED", "Character already knows skill: " + skill.SkillId);
            }

            if (!SkillLearningService.CanLearn(ch, skill))
            {
                return CommandResult.Fail("PREREQUISITE_NOT_MET", "Character does not meet attribute, bloodline, or summon prerequisites.");
            }

            SkillLearningService.LearnSkill(ch, skill);
            ch.AddBiography(world.CurrentDay, "Skill", "习得忍术【" + skill.Name + "】（" + skill.Rank + " 级）。", ch.ClanId);
            return CommandResult.Ok("Learned skill: " + skill.Name);
        }
    }
}
