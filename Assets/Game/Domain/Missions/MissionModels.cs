using System;
using System.Collections.Generic;
using Nindoryu.Core.Common;

namespace Nindoryu.Domain.Missions
{
    public enum MissionRank
    {
        D = 0,
        C = 1,
        B = 2,
        A = 3,
        S = 4
    }

    public enum MissionType
    {
        Patrol = 0,
        Escort = 1,
        Recon = 2,
        Subjugation = 3,
        Assassination = 4
    }

    public enum MissionStatus
    {
        Available = 0,
        InProgress = 1,
        PendingBattle = 2,
        Completed = 3,
        Failed = 4,
        Expired = 5
    }

    public enum MissionResolutionMode
    {
        AutoResolve = 0,
        ManualBattle = 1
    }

    /// <summary>
    /// 任务静态配置模板（从 missions.json 加载，运行时只读）。
    /// </summary>
    public sealed class MissionTemplateConfig
    {
        public string TemplateId { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public MissionType Type { get; set; }
        public MissionRank Rank { get; set; }
        public int MinSquadSize { get; set; } = 1;
        public int MaxSquadSize { get; set; } = 4;
        public int DurationDays { get; set; } = 3;
        public bool RequiresBattle { get; set; }
        public int EnemyCount { get; set; }
        public int EnemyBaseAttribute { get; set; }
        public long BaseWealthReward { get; set; }
        public int BaseReputationReward { get; set; }
        public int BaseCombatExpReward { get; set; }
        public int FatigueCost { get; set; }
        public int ExpiryDays { get; set; } = 30;

        public void Validate()
        {
            if (string.IsNullOrWhiteSpace(TemplateId)) throw new InvalidOperationException("MissionTemplateConfig.TemplateId cannot be empty.");
            if (string.IsNullOrWhiteSpace(Title)) throw new InvalidOperationException("MissionTemplate " + TemplateId + " Title cannot be empty.");
            if (MinSquadSize < 1 || MaxSquadSize < MinSquadSize || MaxSquadSize > 6)
                throw new InvalidOperationException("MissionTemplate " + TemplateId + " has invalid squad size bounds.");
            if (DurationDays < 1) throw new InvalidOperationException("MissionTemplate " + TemplateId + " DurationDays must be >= 1.");
            if (RequiresBattle && (EnemyCount < 1 || EnemyBaseAttribute < 1))
                throw new InvalidOperationException("Combat mission template " + TemplateId + " requires EnemyCount >= 1 and EnemyBaseAttribute >= 1.");
            if (BaseWealthReward < 0 || BaseReputationReward < 0 || BaseCombatExpReward < 0 || FatigueCost < 0)
                throw new InvalidOperationException("MissionTemplate " + TemplateId + " cannot have negative rewards or fatigue.");
            if (ExpiryDays < 1) throw new InvalidOperationException("MissionTemplate " + TemplateId + " ExpiryDays must be >= 1.");
        }
    }

    public sealed class MissionCatalog
    {
        private readonly Dictionary<string, MissionTemplateConfig> _byId;
        public int SchemaVersion { get; }
        public IReadOnlyList<MissionTemplateConfig> AllTemplates { get; }

        public MissionCatalog(int schemaVersion, IEnumerable<MissionTemplateConfig> templates)
        {
            SchemaVersion = schemaVersion;
            _byId = new Dictionary<string, MissionTemplateConfig>(StringComparer.Ordinal);
            List<MissionTemplateConfig> ordered = new List<MissionTemplateConfig>();

            if (templates != null)
            {
                foreach (MissionTemplateConfig tpl in templates)
                {
                    if (tpl == null) continue;
                    tpl.Validate();
                    if (_byId.ContainsKey(tpl.TemplateId))
                    {
                        throw new InvalidOperationException("Duplicate TemplateId in MissionCatalog: " + tpl.TemplateId);
                    }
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
            if (SchemaVersion < 1) throw new InvalidOperationException("MissionCatalog.SchemaVersion must be >= 1.");
            if (AllTemplates.Count == 0) throw new InvalidOperationException("MissionCatalog must contain at least one template.");
        }

        public bool TryGet(string templateId, out MissionTemplateConfig template)
        {
            if (string.IsNullOrEmpty(templateId))
            {
                template = null;
                return false;
            }
            return _byId.TryGetValue(templateId, out template);
        }

        public MissionTemplateConfig GetRequired(string templateId)
        {
            if (!TryGet(templateId, out MissionTemplateConfig tpl))
            {
                throw new KeyNotFoundException("Mission template not found: " + templateId);
            }
            return tpl;
        }
    }

    /// <summary>
    /// 持久化任务实例记录。
    /// </summary>
    public sealed class MissionRecord
    {
        public EntityId Id { get; set; }
        public string TemplateId { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public MissionType Type { get; set; }
        public MissionRank Rank { get; set; }
        public MissionStatus Status { get; set; } = MissionStatus.Available;
        public MissionResolutionMode ResolutionMode { get; set; } = MissionResolutionMode.AutoResolve;

        public EntityId IssuerVillageId { get; set; } = EntityId.None;
        public EntityId TargetRegionId { get; set; } = EntityId.None;
        public EntityId AssignedClanId { get; set; } = EntityId.None;
        public List<EntityId> AssignedCharacterIds { get; set; } = new List<EntityId>();

        public long PostedDay { get; set; }
        public long ExpiryDay { get; set; }
        public long StartDay { get; set; }
        public int RemainingDays { get; set; }

        public bool RequiresBattle { get; set; }
        public int EnemyCount { get; set; }
        public int EnemyBaseAttribute { get; set; }

        public long WealthReward { get; set; }
        public int ReputationReward { get; set; }
        public int CombatExpReward { get; set; }
        public int FatigueCost { get; set; }

        public int BattleSeed { get; set; }
        public string OutcomeSummary { get; set; } = string.Empty;

        public void WriteToHash(DeterministicHasher hasher)
        {
            hasher.Write(Id);
            hasher.Write(TemplateId);
            hasher.Write(Title);
            hasher.Write((int)Type);
            hasher.Write((int)Rank);
            hasher.Write((int)Status);
            hasher.Write((int)ResolutionMode);
            hasher.Write(IssuerVillageId);
            hasher.Write(TargetRegionId);
            hasher.Write(AssignedClanId);

            List<EntityId> sortedSquad = new List<EntityId>(AssignedCharacterIds);
            sortedSquad.Sort();
            hasher.Write(sortedSquad.Count);
            for (int i = 0; i < sortedSquad.Count; i++)
            {
                hasher.Write(sortedSquad[i]);
            }

            hasher.Write(PostedDay);
            hasher.Write(ExpiryDay);
            hasher.Write(StartDay);
            hasher.Write(RemainingDays);
            hasher.Write(RequiresBattle);
            hasher.Write(EnemyCount);
            hasher.Write(EnemyBaseAttribute);
            hasher.Write(WealthReward);
            hasher.Write(ReputationReward);
            hasher.Write(CombatExpReward);
            hasher.Write(FatigueCost);
            hasher.Write(BattleSeed);
            hasher.Write(OutcomeSummary ?? string.Empty);
        }
    }
}
