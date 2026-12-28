using System;
using System.Collections.Generic;
using Nindoryu.Core.Common;
using Nindoryu.Core.EventBus;
using Nindoryu.Core.GameTime;
using Nindoryu.Core.Random;
using Nindoryu.Domain.Characters;
using Nindoryu.Domain.Configs;
using Nindoryu.Domain.World;

namespace Nindoryu.Domain.Events
{
    /// <summary>
    /// 世界随机事件与后续事件链调度系统（所有选项直接改变真实世界状态）。
    /// </summary>
    public static class WorldEventSystem
    {
        public static ActiveWorldEventRecord TriggerEvent(
            WorldState world,
            WorldEventTemplateConfig template,
            EntityId regionId,
            EntityId villageId,
            EntityId clanId,
            EntityId characterId,
            IEventBus eventBus = null)
        {
            if (world == null) throw new ArgumentNullException(nameof(world));
            if (template == null) throw new ArgumentNullException(nameof(template));

            ActiveWorldEventRecord rec = new ActiveWorldEventRecord
            {
                Id = world.IdGenerator.Next(EntityKind.WorldEvent),
                TemplateId = template.TemplateId,
                Title = template.Title,
                TriggeredDay = world.CurrentDay,
                RegionId = regionId,
                VillageId = villageId,
                ClanId = clanId,
                CharacterId = characterId,
                IsResolved = false
            };

            world.ActiveEvents[rec.Id] = rec;
            eventBus?.Publish(new WorldEventTriggeredEvent(world.CurrentDay, rec.Id, rec.TemplateId, rec.Title));
            return rec;
        }

        public static void ProcessDailyScheduledEvents(
            WorldState world,
            GameDate date,
            WorldEventCatalog catalog,
            IEventBus eventBus = null)
        {
            if (world == null || catalog == null || world.ScheduledEvents.Count == 0) return;

            for (int i = 0; i < world.ScheduledEvents.Count; i++)
            {
                ScheduledWorldEvent s = world.ScheduledEvents[i];
                if (s.ScheduledDay > date.TotalDays) continue;

                if (catalog.TryGet(s.TemplateId, out WorldEventTemplateConfig tpl))
                {
                    TriggerEvent(world, tpl, s.RegionId, s.VillageId, s.ClanId, s.CharacterId, eventBus);
                }

                world.ScheduledEvents.RemoveAt(i);
                i--;
            }
        }

        public static ActiveWorldEventRecord TryTriggerPeriodicEvent(
            WorldState world,
            GameDate date,
            WorldEventCatalog catalog,
            DeterministicRng rng,
            IEventBus eventBus = null)
        {
            if (world == null || catalog == null || rng == null) return null;

            // 若当前已有未决事件则不再叠压弹窗
            foreach (ActiveWorldEventRecord existing in world.ActiveEvents.Values)
            {
                if (!existing.IsResolved) return null;
            }

            if (!rng.Chance(0.50)) return null;

            EntityId heroId = world.PlayerProfile.ControlledCharacterId;
            EntityId clanId = EntityId.None;
            EntityId villageId = EntityId.None;
            EntityId regionId = EntityId.None;

            if (heroId.IsValid && world.Characters.TryGetValue(heroId, out CharacterRecord hero))
            {
                clanId = hero.ClanId;
                villageId = hero.VillageId;
                regionId = hero.RegionId;
            }

            int regionSecurity = 70;
            if (regionId.IsValid && world.Regions.TryGetValue(regionId, out RegionRecord region))
            {
                regionSecurity = region.Security;
            }

            List<WorldEventTemplateConfig> candidates = new List<WorldEventTemplateConfig>();
            for (int i = 0; i < catalog.AllTemplates.Count; i++)
            {
                WorldEventTemplateConfig tpl = catalog.AllTemplates[i];
                if (tpl.TriggerType == WorldEventTriggerType.FollowUpOnly) continue;
                if (tpl.TriggerType == WorldEventTriggerType.LowRegionSecurity && regionSecurity > tpl.TriggerThreshold) continue;
                candidates.Add(tpl);
            }

            if (candidates.Count == 0) return null;
            WorldEventTemplateConfig chosen = rng.Pick(candidates);
            return TriggerEvent(world, chosen, regionId, villageId, clanId, heroId, eventBus);
        }

        public static bool ResolveEvent(
            WorldState world,
            EntityId eventId,
            string optionId,
            WorldEventCatalog catalog,
            GlobalBalanceConfig balance,
            IEventBus eventBus,
            out string error)
        {
            error = string.Empty;
            if (world == null || catalog == null || balance == null)
            {
                error = "Invalid arguments.";
                return false;
            }

            if (!world.ActiveEvents.TryGetValue(eventId, out ActiveWorldEventRecord active))
            {
                error = "World event not found: " + eventId;
                return false;
            }

            if (active.IsResolved)
            {
                error = "World event has already been resolved.";
                return false;
            }

            WorldEventTemplateConfig tpl = catalog.GetRequired(active.TemplateId);
            EventOptionConfig option = null;
            for (int i = 0; i < tpl.Options.Count; i++)
            {
                if (string.Equals(tpl.Options[i].OptionId, optionId, StringComparison.Ordinal))
                {
                    option = tpl.Options[i];
                    break;
                }
            }

            if (option == null)
            {
                error = "Invalid option ID '" + optionId + "' for event " + active.TemplateId;
                return false;
            }

            // 真实改变世界状态
            if (active.ClanId.IsValid && world.Clans.TryGetValue(active.ClanId, out ClanRecord clan))
            {
                clan.Wealth = Math.Max(0, clan.Wealth + option.ClanWealthDelta);
                clan.Reputation = Math.Max(0, clan.Reputation + option.ClanReputationDelta);

                if (option.ClanHealInjuryDelta > 0 || option.ClanReduceFatigueDelta > 0)
                {
                    IReadOnlyList<EntityId> members = world.Index.GetClanMembers(clan.Id);
                    for (int i = 0; i < members.Count; i++)
                    {
                        CharacterRecord member = world.Characters[members[i]];
                        if (!member.IsAlive) continue;
                        if (option.ClanHealInjuryDelta > 0)
                            member.Condition.InjurySeverity = Math.Max(0, member.Condition.InjurySeverity - option.ClanHealInjuryDelta);
                        if (option.ClanReduceFatigueDelta > 0)
                            member.Condition.Fatigue = Math.Max(0, member.Condition.Fatigue - option.ClanReduceFatigueDelta);
                    }
                }
            }

            if (active.VillageId.IsValid && world.Villages.TryGetValue(active.VillageId, out VillageRecord village))
            {
                village.Treasury = Math.Max(0, village.Treasury + option.VillageTreasuryDelta);
            }

            if (active.RegionId.IsValid && world.Regions.TryGetValue(active.RegionId, out RegionRecord region))
            {
                int sec = region.Security + option.RegionSecurityDelta;
                if (sec < 0) sec = 0;
                if (sec > 100) sec = 100;
                region.Security = sec;
            }

            if (active.CharacterId.IsValid && world.Characters.TryGetValue(active.CharacterId, out CharacterRecord ch))
            {
                int morale = ch.Condition.Morale + option.CharacterMoraleDelta;
                if (morale < 0) morale = 0;
                if (morale > 100) morale = 100;
                ch.Condition.Morale = morale;

                ch.CombatExperience = Math.Max(0, ch.CombatExperience + option.CharacterCombatExpDelta);
                ch.TrainingProgress = Math.Max(0, ch.TrainingProgress + option.CharacterTrainingProgressDelta);
                ch.AddBiography(world.CurrentDay, "Event", "[" + active.Title + "] " + option.Label + "：" + option.OutcomeLogText, active.Id);
            }

            if (!string.IsNullOrEmpty(option.FollowUpTemplateId))
            {
                world.ScheduledEvents.Add(new ScheduledWorldEvent
                {
                    ScheduledDay = world.CurrentDay + option.FollowUpDelayDays,
                    TemplateId = option.FollowUpTemplateId,
                    RegionId = active.RegionId,
                    VillageId = active.VillageId,
                    ClanId = active.ClanId,
                    CharacterId = active.CharacterId
                });
            }

            world.AddHistory("WorldEvent", active.Title + " → " + option.Label, active.Id, active.ClanId);

            active.IsResolved = true;
            active.ChosenOptionId = optionId;
            active.ResolvedDay = world.CurrentDay;

            eventBus?.Publish(new WorldEventResolvedEvent(world.CurrentDay, active.Id, optionId));
            return true;
        }
    }
}
