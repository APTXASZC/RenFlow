using System;
using System.Collections.Generic;
using Nindoryu.Core.Common;

namespace Nindoryu.Domain.Events
{
    public enum WorldEventTriggerType
    {
        AnyTime = 0,
        LowRegionSecurity = 1,
        FollowUpOnly = 2
    }

    /// <summary>
    /// 随机事件单个决策选项配置（所有效果直接改变真实世界状态）。
    /// </summary>
    public sealed class EventOptionConfig
    {
        public string OptionId { get; set; } = string.Empty;
        public string Label { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;

        public long ClanWealthDelta { get; set; }
        public long VillageTreasuryDelta { get; set; }
        public int RegionSecurityDelta { get; set; }
        public int ClanReputationDelta { get; set; }
        public int CharacterMoraleDelta { get; set; }
        public int CharacterCombatExpDelta { get; set; }
        public int CharacterTrainingProgressDelta { get; set; }
        public int ClanHealInjuryDelta { get; set; }
        public int ClanReduceFatigueDelta { get; set; }

        public string FollowUpTemplateId { get; set; } = string.Empty;
        public int FollowUpDelayDays { get; set; }
        public string OutcomeLogText { get; set; } = string.Empty;

        public void Validate(string templateId)
        {
            if (string.IsNullOrWhiteSpace(OptionId))
                throw new InvalidOperationException("Event " + templateId + " has option with empty OptionId.");
            if (string.IsNullOrWhiteSpace(Label))
                throw new InvalidOperationException("Event " + templateId + " option " + OptionId + " has empty Label.");
            if (!string.IsNullOrEmpty(FollowUpTemplateId) && FollowUpDelayDays < 1)
                throw new InvalidOperationException("Event " + templateId + " option " + OptionId + " FollowUpDelayDays must be >= 1.");
        }
    }

    public sealed class WorldEventTemplateConfig
    {
        public string TemplateId { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public WorldEventTriggerType TriggerType { get; set; } = WorldEventTriggerType.AnyTime;
        public int TriggerThreshold { get; set; }
        public List<EventOptionConfig> Options { get; set; } = new List<EventOptionConfig>();

        public void Validate()
        {
            if (string.IsNullOrWhiteSpace(TemplateId)) throw new InvalidOperationException("Event TemplateId cannot be empty.");
            if (string.IsNullOrWhiteSpace(Title)) throw new InvalidOperationException("Event " + TemplateId + " Title cannot be empty.");
            if (Options == null || Options.Count == 0) throw new InvalidOperationException("Event " + TemplateId + " must declare at least one option.");

            HashSet<string> ids = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < Options.Count; i++)
            {
                if (Options[i] == null) throw new InvalidOperationException("Event " + TemplateId + " contains null option.");
                Options[i].Validate(TemplateId);
                if (!ids.Add(Options[i].OptionId))
                    throw new InvalidOperationException("Event " + TemplateId + " has duplicate OptionId: " + Options[i].OptionId);
            }
        }
    }

    public sealed class WorldEventCatalog
    {
        private readonly Dictionary<string, WorldEventTemplateConfig> _byId;
        public int SchemaVersion { get; }
        public IReadOnlyList<WorldEventTemplateConfig> AllTemplates { get; }

        public WorldEventCatalog(int schemaVersion, IEnumerable<WorldEventTemplateConfig> templates)
        {
            SchemaVersion = schemaVersion;
            _byId = new Dictionary<string, WorldEventTemplateConfig>(StringComparer.Ordinal);
            List<WorldEventTemplateConfig> ordered = new List<WorldEventTemplateConfig>();

            if (templates != null)
            {
                foreach (WorldEventTemplateConfig tpl in templates)
                {
                    if (tpl == null) continue;
                    tpl.Validate();
                    if (_byId.ContainsKey(tpl.TemplateId))
                        throw new InvalidOperationException("Duplicate Event TemplateId: " + tpl.TemplateId);

                    _byId[tpl.TemplateId] = tpl;
                    ordered.Add(tpl);
                }
            }

            ordered.Sort((a, b) => string.CompareOrdinal(a.TemplateId, b.TemplateId));
            AllTemplates = ordered;
            Validate();
        }

        public void Validate()
        {
            if (SchemaVersion < 1) throw new InvalidOperationException("WorldEventCatalog.SchemaVersion must be >= 1.");
            if (AllTemplates.Count == 0) throw new InvalidOperationException("WorldEventCatalog must contain at least one template.");

            for (int i = 0; i < AllTemplates.Count; i++)
            {
                WorldEventTemplateConfig tpl = AllTemplates[i];
                for (int o = 0; o < tpl.Options.Count; o++)
                {
                    string followUp = tpl.Options[o].FollowUpTemplateId;
                    if (!string.IsNullOrEmpty(followUp) && !_byId.ContainsKey(followUp))
                    {
                        throw new InvalidOperationException("Event " + tpl.TemplateId + " references missing FollowUpTemplateId: " + followUp);
                    }
                }
            }
        }

        public bool TryGet(string templateId, out WorldEventTemplateConfig template)
        {
            if (string.IsNullOrEmpty(templateId))
            {
                template = null;
                return false;
            }
            return _byId.TryGetValue(templateId, out template);
        }

        public WorldEventTemplateConfig GetRequired(string templateId)
        {
            if (!TryGet(templateId, out WorldEventTemplateConfig tpl))
                throw new KeyNotFoundException("WorldEvent template not found: " + templateId);
            return tpl;
        }
    }

    public sealed class ActiveWorldEventRecord
    {
        public EntityId Id { get; set; }
        public string TemplateId { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public long TriggeredDay { get; set; }
        public EntityId RegionId { get; set; } = EntityId.None;
        public EntityId VillageId { get; set; } = EntityId.None;
        public EntityId ClanId { get; set; } = EntityId.None;
        public EntityId CharacterId { get; set; } = EntityId.None;
        public bool IsResolved { get; set; }
        public string ChosenOptionId { get; set; } = string.Empty;
        public long ResolvedDay { get; set; }

        public void WriteToHash(DeterministicHasher hasher)
        {
            hasher.Write(Id);
            hasher.Write(TemplateId);
            hasher.Write(Title);
            hasher.Write(TriggeredDay);
            hasher.Write(RegionId);
            hasher.Write(VillageId);
            hasher.Write(ClanId);
            hasher.Write(CharacterId);
            hasher.Write(IsResolved);
            hasher.Write(ChosenOptionId ?? string.Empty);
            hasher.Write(ResolvedDay);
        }
    }

    public sealed class ScheduledWorldEvent
    {
        public long ScheduledDay { get; set; }
        public string TemplateId { get; set; } = string.Empty;
        public EntityId RegionId { get; set; } = EntityId.None;
        public EntityId VillageId { get; set; } = EntityId.None;
        public EntityId ClanId { get; set; } = EntityId.None;
        public EntityId CharacterId { get; set; } = EntityId.None;

        public void WriteToHash(DeterministicHasher hasher)
        {
            hasher.Write(ScheduledDay);
            hasher.Write(TemplateId);
            hasher.Write(RegionId);
            hasher.Write(VillageId);
            hasher.Write(ClanId);
            hasher.Write(CharacterId);
        }
    }
}
