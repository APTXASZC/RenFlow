using System;
using System.Collections.Generic;
using Nindoryu.Domain.Characters;

namespace Nindoryu.Domain.NinjaArts
{
    /// <summary>
    /// 通灵兽契约静态配置定义（从 summons.json 加载）。
    /// </summary>
    public sealed class SummonConfig
    {
        public string SummonId { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public ChakraElement Element { get; set; } = ChakraElement.None;
        public SkillRank Rank { get; set; } = SkillRank.B;
        public int DurationTurns { get; set; } = 4;

        public int Body { get; set; } = 25;
        public int Agility { get; set; } = 25;
        public int Mind { get; set; } = 25;
        public int Perception { get; set; } = 25;
        public int ChakraPool { get; set; } = 30;
        public int ChakraControl { get; set; } = 25;

        public int RequiredMind { get; set; }
        public int RequiredChakraControl { get; set; }
        public long ContractFee { get; set; }
        public List<string> SkillIds { get; set; } = new List<string>();

        public CoreAttributes ToCoreAttributes()
        {
            return new CoreAttributes(Body, Agility, Mind, Perception, ChakraPool, ChakraControl);
        }

        public void Validate()
        {
            if (string.IsNullOrWhiteSpace(SummonId)) throw new InvalidOperationException("SummonId cannot be empty.");
            if (string.IsNullOrWhiteSpace(Name)) throw new InvalidOperationException("Summon " + SummonId + " Name cannot be empty.");
            if (DurationTurns < 1) throw new InvalidOperationException("Summon " + SummonId + " DurationTurns must be >= 1.");
            if (ContractFee < 0) throw new InvalidOperationException("Summon " + SummonId + " ContractFee cannot be negative.");
            if (RequiredMind < 0 || RequiredChakraControl < 0)
                throw new InvalidOperationException("Summon " + SummonId + " has negative attribute requirement.");
            if (Body < 1 || Agility < 1 || Mind < 1 || Perception < 1 || ChakraPool < 1 || ChakraControl < 1)
                throw new InvalidOperationException("Summon " + SummonId + " attributes must all be >= 1.");
        }
    }

    /// <summary>
    /// 只读通灵兽契约目录，按 SummonId 确定性排序。
    /// </summary>
    public sealed class SummonCatalog
    {
        private readonly Dictionary<string, SummonConfig> _byId;
        public int SchemaVersion { get; }
        public IReadOnlyList<SummonConfig> AllSummons { get; }

        public SummonCatalog(int schemaVersion, IEnumerable<SummonConfig> summons)
        {
            SchemaVersion = schemaVersion;
            _byId = new Dictionary<string, SummonConfig>(StringComparer.Ordinal);
            List<SummonConfig> ordered = new List<SummonConfig>();

            if (summons != null)
            {
                foreach (SummonConfig summon in summons)
                {
                    if (summon == null) continue;
                    summon.Validate();
                    if (_byId.ContainsKey(summon.SummonId))
                    {
                        throw new InvalidOperationException("Duplicate SummonId in SummonCatalog: " + summon.SummonId);
                    }

                    _byId[summon.SummonId] = summon;
                    ordered.Add(summon);
                }
            }

            ordered.Sort((a, b) => string.CompareOrdinal(a.SummonId, b.SummonId));
            AllSummons = ordered;
            Validate();
        }

        public void Validate()
        {
            if (SchemaVersion < 1) throw new InvalidOperationException("SummonCatalog.SchemaVersion must be >= 1.");
            if (AllSummons.Count == 0) throw new InvalidOperationException("SummonCatalog must contain at least one summon.");
        }

        public bool TryGet(string summonId, out SummonConfig summon)
        {
            if (string.IsNullOrEmpty(summonId))
            {
                summon = null;
                return false;
            }

            return _byId.TryGetValue(summonId, out summon);
        }

        public SummonConfig GetRequired(string summonId)
        {
            if (!TryGet(summonId, out SummonConfig summon))
            {
                throw new KeyNotFoundException("Summon not found in SummonCatalog: " + summonId);
            }

            return summon;
        }

        public IReadOnlyList<SummonConfig> GetByElement(ChakraElement element)
        {
            List<SummonConfig> list = new List<SummonConfig>();
            for (int i = 0; i < AllSummons.Count; i++)
            {
                if (AllSummons[i].Element == element)
                {
                    list.Add(AllSummons[i]);
                }
            }
            return list;
        }
    }
}
