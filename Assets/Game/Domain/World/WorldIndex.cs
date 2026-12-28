using System.Collections.Generic;
using Nindoryu.Core.Common;
using Nindoryu.Domain.Characters;
using Nindoryu.Domain.Diplomacy;
using Nindoryu.Domain.Events;
using Nindoryu.Domain.Missions;
using Nindoryu.Domain.Player;
using Nindoryu.Domain.Relationships;
using Nindoryu.Domain.Rogue;

namespace Nindoryu.Domain.World
{
    /// <summary>
    /// 运行时内存反向索引器（单一事实来源原则）：不在存档中冗余持久化成员列表，读档或变更时同步维护。
    /// </summary>
    public sealed class WorldIndex
    {
        private readonly Dictionary<EntityId, SortedSet<EntityId>> _clanMembers = new Dictionary<EntityId, SortedSet<EntityId>>();
        private readonly Dictionary<EntityId, SortedSet<EntityId>> _countryVillages = new Dictionary<EntityId, SortedSet<EntityId>>();
        private readonly Dictionary<EntityId, SortedSet<EntityId>> _countryRegions = new Dictionary<EntityId, SortedSet<EntityId>>();
        private readonly Dictionary<EntityId, SortedSet<EntityId>> _villageOwnedRegions = new Dictionary<EntityId, SortedSet<EntityId>>();
        private readonly Dictionary<EntityId, SortedSet<EntityId>> _regionNeighbors = new Dictionary<EntityId, SortedSet<EntityId>>();
        private readonly Dictionary<EntityId, SortedSet<string>> _regionLinks = new Dictionary<EntityId, SortedSet<string>>();
        private readonly Dictionary<EntityId, SortedSet<EntityId>> _villageResidents = new Dictionary<EntityId, SortedSet<EntityId>>();
        private readonly Dictionary<EntityId, SortedSet<EntityId>> _villageClans = new Dictionary<EntityId, SortedSet<EntityId>>();
        private readonly Dictionary<EntityId, SortedSet<EntityId>> _regionCharacters = new Dictionary<EntityId, SortedSet<EntityId>>();
        private readonly Dictionary<EntityId, SortedSet<EntityId>> _villageMissions = new Dictionary<EntityId, SortedSet<EntityId>>();
        private readonly Dictionary<EntityId, EntityId> _activeCharacterMission = new Dictionary<EntityId, EntityId>();
        private readonly Dictionary<EntityId, SortedSet<string>> _characterRelationships = new Dictionary<EntityId, SortedSet<string>>();
        private readonly Dictionary<EntityId, SortedSet<EntityId>> _characterChildren = new Dictionary<EntityId, SortedSet<EntityId>>();
        private readonly Dictionary<EntityId, SortedSet<EntityId>> _characterSpouses = new Dictionary<EntityId, SortedSet<EntityId>>();
        private readonly Dictionary<EntityId, SortedSet<EntityId>> _organizationMembers = new Dictionary<EntityId, SortedSet<EntityId>>();
        private readonly SortedSet<EntityId> _tier1Characters = new SortedSet<EntityId>();
        private readonly SortedSet<EntityId> _aliveRogues = new SortedSet<EntityId>();

        private static readonly EntityId[] EmptyIds = new EntityId[0];
        private static readonly string[] EmptyKeys = new string[0];

        public void Rebuild(WorldState world)
        {
            _clanMembers.Clear();
            _countryVillages.Clear();
            _countryRegions.Clear();
            _villageOwnedRegions.Clear();
            _regionNeighbors.Clear();
            _regionLinks.Clear();
            _villageResidents.Clear();
            _villageClans.Clear();
            _regionCharacters.Clear();
            _villageMissions.Clear();
            _activeCharacterMission.Clear();
            _characterRelationships.Clear();
            _characterChildren.Clear();
            _characterSpouses.Clear();
            _organizationMembers.Clear();
            _tier1Characters.Clear();
            _aliveRogues.Clear();

            foreach (RegionRecord region in world.Regions.Values)
            {
                if (region.CountryId.IsValid)
                {
                    AddToBucket(_countryRegions, region.CountryId, region.Id);
                }
                if (region.OwnerVillageId.IsValid)
                {
                    AddToBucket(_villageOwnedRegions, region.OwnerVillageId, region.Id);
                }
            }

            foreach (RegionLinkRecord link in world.RegionLinks.Values)
            {
                IndexRegionLink(link);
            }

            foreach (VillageRecord village in world.Villages.Values)
            {
                if (village.CountryId.IsValid)
                {
                    AddToBucket(_countryVillages, village.CountryId, village.Id);
                }
            }

            foreach (ClanRecord clan in world.Clans.Values)
            {
                if (clan.VillageId.IsValid)
                {
                    AddToBucket(_villageClans, clan.VillageId, clan.Id);
                }
            }

            foreach (CharacterRecord character in world.Characters.Values)
            {
                IndexCharacter(character);
            }

            foreach (MissionRecord mission in world.Missions.Values)
            {
                IndexMission(mission);
            }

            foreach (RelationshipRecord rel in world.Relationships.Values)
            {
                IndexRelationship(rel);
            }
        }

        public void IndexRegionLink(RegionLinkRecord link)
        {
            if (link == null || string.IsNullOrEmpty(link.PairKey)) return;
            AddToBucket(_regionNeighbors, link.RegionAId, link.RegionBId);
            AddToBucket(_regionNeighbors, link.RegionBId, link.RegionAId);
            AddKeyToBucket(_regionLinks, link.RegionAId, link.PairKey);
            AddKeyToBucket(_regionLinks, link.RegionBId, link.PairKey);
        }

        public void IndexRelationship(RelationshipRecord relationship)
        {
            if (relationship == null || string.IsNullOrEmpty(relationship.PairKey)) return;
            AddKeyToBucket(_characterRelationships, relationship.CharacterAId, relationship.PairKey);
            AddKeyToBucket(_characterRelationships, relationship.CharacterBId, relationship.PairKey);

            if (relationship.Kind == RelationshipKind.Spouse)
            {
                AddToBucket(_characterSpouses, relationship.CharacterAId, relationship.CharacterBId);
                AddToBucket(_characterSpouses, relationship.CharacterBId, relationship.CharacterAId);
            }
        }

        public void OnRelationshipChanged(RelationshipRecord relationship)
        {
            if (relationship == null || string.IsNullOrEmpty(relationship.PairKey)) return;
            if (relationship.Kind == RelationshipKind.Spouse)
            {
                AddToBucket(_characterSpouses, relationship.CharacterAId, relationship.CharacterBId);
                AddToBucket(_characterSpouses, relationship.CharacterBId, relationship.CharacterAId);
            }
            else
            {
                RemoveFromBucket(_characterSpouses, relationship.CharacterAId, relationship.CharacterBId);
                RemoveFromBucket(_characterSpouses, relationship.CharacterBId, relationship.CharacterAId);
            }
        }

        public void IndexMission(MissionRecord mission)
        {
            if (mission == null) return;
            if (mission.IssuerVillageId.IsValid)
            {
                AddToBucket(_villageMissions, mission.IssuerVillageId, mission.Id);
            }

            OnMissionStatusChanged(mission);
        }

        public void OnMissionStatusChanged(MissionRecord mission)
        {
            if (mission == null) return;

            bool isActive = mission.Status == MissionStatus.InProgress || mission.Status == MissionStatus.PendingBattle;
            for (int i = 0; i < mission.AssignedCharacterIds.Count; i++)
            {
                EntityId charId = mission.AssignedCharacterIds[i];
                if (isActive)
                {
                    _activeCharacterMission[charId] = mission.Id;
                }
                else if (_activeCharacterMission.TryGetValue(charId, out EntityId current) && current == mission.Id)
                {
                    _activeCharacterMission.Remove(charId);
                }
            }
        }

        public void IndexCharacter(CharacterRecord character)
        {
            if (character.ClanId.IsValid)
            {
                AddToBucket(_clanMembers, character.ClanId, character.Id);
            }

            if (character.VillageId.IsValid)
            {
                AddToBucket(_villageResidents, character.VillageId, character.Id);
            }

            if (character.RegionId.IsValid)
            {
                AddToBucket(_regionCharacters, character.RegionId, character.Id);
            }

            if (character.FatherId.IsValid)
            {
                AddToBucket(_characterChildren, character.FatherId, character.Id);
            }

            if (character.MotherId.IsValid && character.MotherId != character.FatherId)
            {
                AddToBucket(_characterChildren, character.MotherId, character.Id);
            }

            if (character.SimulationTier == SimulationTier.Tier1Full && character.IsAlive)
            {
                _tier1Characters.Add(character.Id);
            }

            if (character.OrganizationId.IsValid)
            {
                AddToBucket(_organizationMembers, character.OrganizationId, character.Id);
            }

            if (character.IsAlive && character.IsRogue)
            {
                _aliveRogues.Add(character.Id);
            }
        }

        public void OnCharacterDied(EntityId characterId)
        {
            _tier1Characters.Remove(characterId);
            _aliveRogues.Remove(characterId);
        }

        public void OnCharacterOrganizationChanged(EntityId characterId, EntityId oldOrgId, EntityId newOrgId)
        {
            if (oldOrgId.IsValid) RemoveFromBucket(_organizationMembers, oldOrgId, characterId);
            if (newOrgId.IsValid) AddToBucket(_organizationMembers, newOrgId, characterId);
        }

        public void OnCharacterRogueStatusChanged(CharacterRecord character)
        {
            if (character == null) return;
            if (character.IsAlive && character.IsRogue)
            {
                _aliveRogues.Add(character.Id);
            }
            else
            {
                _aliveRogues.Remove(character.Id);
            }
        }

        public void SyncCharacterTier(CharacterRecord character)
        {
            if (character == null) return;
            if (character.IsAlive && character.SimulationTier == SimulationTier.Tier1Full)
            {
                _tier1Characters.Add(character.Id);
            }
            else
            {
                _tier1Characters.Remove(character.Id);
            }
        }

        public void OnCharacterClanChanged(EntityId characterId, EntityId oldClanId, EntityId newClanId)
        {
            if (oldClanId.IsValid) RemoveFromBucket(_clanMembers, oldClanId, characterId);
            if (newClanId.IsValid) AddToBucket(_clanMembers, newClanId, characterId);
        }

        public void OnCharacterVillageChanged(EntityId characterId, EntityId oldVillageId, EntityId newVillageId)
        {
            if (oldVillageId.IsValid) RemoveFromBucket(_villageResidents, oldVillageId, characterId);
            if (newVillageId.IsValid) AddToBucket(_villageResidents, newVillageId, characterId);
        }

        public void OnCharacterRegionChanged(EntityId characterId, EntityId oldRegionId, EntityId newRegionId)
        {
            if (oldRegionId.IsValid) RemoveFromBucket(_regionCharacters, oldRegionId, characterId);
            if (newRegionId.IsValid) AddToBucket(_regionCharacters, newRegionId, characterId);
        }

        public void OnRegionOwnershipChanged(
            EntityId regionId,
            EntityId oldVillageId,
            EntityId newVillageId,
            EntityId oldCountryId,
            EntityId newCountryId)
        {
            if (oldVillageId.IsValid) RemoveFromBucket(_villageOwnedRegions, oldVillageId, regionId);
            if (newVillageId.IsValid) AddToBucket(_villageOwnedRegions, newVillageId, regionId);

            if (oldCountryId.IsValid) RemoveFromBucket(_countryRegions, oldCountryId, regionId);
            if (newCountryId.IsValid) AddToBucket(_countryRegions, newCountryId, regionId);
        }

        public IReadOnlyList<EntityId> GetClanMembers(EntityId clanId) => SnapshotBucket(_clanMembers, clanId);
        public IReadOnlyList<EntityId> GetCountryVillages(EntityId countryId) => SnapshotBucket(_countryVillages, countryId);
        public IReadOnlyList<EntityId> GetCountryRegions(EntityId countryId) => SnapshotBucket(_countryRegions, countryId);
        public IReadOnlyList<EntityId> GetVillageOwnedRegions(EntityId villageId) => SnapshotBucket(_villageOwnedRegions, villageId);
        public IReadOnlyList<EntityId> GetNeighborRegionIds(EntityId regionId) => SnapshotBucket(_regionNeighbors, regionId);

        public bool AreRegionsAdjacent(EntityId a, EntityId b)
        {
            return _regionNeighbors.TryGetValue(a, out SortedSet<EntityId> set) && set.Contains(b);
        }

        public IReadOnlyList<RegionLinkRecord> GetRegionLinks(WorldState world, EntityId regionId)
        {
            if (world == null || !_regionLinks.TryGetValue(regionId, out SortedSet<string> keys) || keys.Count == 0)
            {
                return new RegionLinkRecord[0];
            }

            List<RegionLinkRecord> list = new List<RegionLinkRecord>(keys.Count);
            foreach (string key in keys)
            {
                if (world.RegionLinks.TryGetValue(key, out RegionLinkRecord link))
                {
                    list.Add(link);
                }
            }
            return list;
        }
        public IReadOnlyList<EntityId> GetVillageResidents(EntityId villageId) => SnapshotBucket(_villageResidents, villageId);
        public IReadOnlyList<EntityId> GetVillageClans(EntityId villageId) => SnapshotBucket(_villageClans, villageId);
        public IReadOnlyList<EntityId> GetOrganizationMembers(EntityId orgId) => SnapshotBucket(_organizationMembers, orgId);
        public IReadOnlyList<EntityId> GetRegionCharacters(EntityId regionId) => SnapshotBucket(_regionCharacters, regionId);
        public IReadOnlyList<EntityId> GetVillageMissions(EntityId villageId) => SnapshotBucket(_villageMissions, villageId);
        public IReadOnlyList<EntityId> GetChildren(EntityId parentId) => SnapshotBucket(_characterChildren, parentId);

        public EntityId GetAliveSpouse(WorldState world, EntityId characterId)
        {
            if (world == null || !_characterSpouses.TryGetValue(characterId, out SortedSet<EntityId> set) || set.Count == 0)
            {
                return EntityId.None;
            }

            foreach (EntityId spouseId in set)
            {
                if (world.Characters.TryGetValue(spouseId, out CharacterRecord spouse) && spouse.IsAlive)
                {
                    return spouseId;
                }
            }

            return EntityId.None;
        }

        public EntityId GetActiveMissionForCharacter(EntityId characterId)
        {
            return _activeCharacterMission.TryGetValue(characterId, out EntityId missionId) ? missionId : EntityId.None;
        }

        public bool IsCharacterOnMission(EntityId characterId)
        {
            return _activeCharacterMission.ContainsKey(characterId);
        }

        public IReadOnlyList<string> GetCharacterRelationshipKeys(EntityId characterId)
        {
            if (!_characterRelationships.TryGetValue(characterId, out SortedSet<string> set) || set.Count == 0)
            {
                return EmptyKeys;
            }
            string[] arr = new string[set.Count];
            set.CopyTo(arr);
            return arr;
        }

        public IReadOnlyList<RelationshipRecord> GetCharacterRelationships(WorldState world, EntityId characterId)
        {
            IReadOnlyList<string> keys = GetCharacterRelationshipKeys(characterId);
            if (keys.Count == 0) return new RelationshipRecord[0];
            List<RelationshipRecord> result = new List<RelationshipRecord>(keys.Count);
            for (int i = 0; i < keys.Count; i++)
            {
                if (world.Relationships.TryGetValue(keys[i], out RelationshipRecord rec))
                {
                    result.Add(rec);
                }
            }
            return result;
        }

        public IReadOnlyList<EntityId> GetAliveTier1Characters()
        {
            if (_tier1Characters.Count == 0) return EmptyIds;
            EntityId[] result = new EntityId[_tier1Characters.Count];
            _tier1Characters.CopyTo(result);
            return result;
        }

        public IReadOnlyList<EntityId> GetAliveRogueCharacters()
        {
            if (_aliveRogues.Count == 0) return EmptyIds;
            EntityId[] result = new EntityId[_aliveRogues.Count];
            _aliveRogues.CopyTo(result);
            return result;
        }

        /// <summary>
        /// 校验全部实体外键引用的完整性，用于生成后与读档后的自动健康检查。
        /// </summary>
        public List<string> ValidateIntegrity(WorldState world)
        {
            List<string> errors = new List<string>();

            foreach (CountryRecord country in world.Countries.Values)
            {
                if (country.CapitalRegionId.IsValid && !world.Regions.ContainsKey(country.CapitalRegionId))
                {
                    errors.Add("Country " + country.Id + " references missing CapitalRegionId " + country.CapitalRegionId);
                }
                if (country.PrimaryVillageId.IsValid && !world.Villages.ContainsKey(country.PrimaryVillageId))
                {
                    errors.Add("Country " + country.Id + " references missing PrimaryVillageId " + country.PrimaryVillageId);
                }
            }

            foreach (RegionRecord region in world.Regions.Values)
            {
                if (region.CountryId.IsValid && !world.Countries.ContainsKey(region.CountryId))
                {
                    errors.Add("Region " + region.Id + " references missing CountryId " + region.CountryId);
                }
                if (region.OwnerVillageId.IsValid && !world.Villages.ContainsKey(region.OwnerVillageId))
                {
                    errors.Add("Region " + region.Id + " references missing OwnerVillageId " + region.OwnerVillageId);
                }
            }

            foreach (RegionLinkRecord link in world.RegionLinks.Values)
            {
                if (!world.Regions.ContainsKey(link.RegionAId))
                    errors.Add("RegionLink " + link.PairKey + " references missing RegionAId " + link.RegionAId);
                if (!world.Regions.ContainsKey(link.RegionBId))
                    errors.Add("RegionLink " + link.PairKey + " references missing RegionBId " + link.RegionBId);
                if (link.RegionAId == link.RegionBId)
                    errors.Add("RegionLink " + link.PairKey + " cannot link region to itself.");
                if (link.Distance < 1)
                    errors.Add("RegionLink " + link.PairKey + " has invalid Distance " + link.Distance);
            }

            foreach (VillageRecord village in world.Villages.Values)
            {
                if (village.CountryId.IsValid && !world.Countries.ContainsKey(village.CountryId))
                {
                    errors.Add("Village " + village.Id + " references missing CountryId " + village.CountryId);
                }
                if (village.RegionId.IsValid && !world.Regions.ContainsKey(village.RegionId))
                {
                    errors.Add("Village " + village.Id + " references missing RegionId " + village.RegionId);
                }
                if (village.LeaderCharacterId.IsValid && !world.Characters.ContainsKey(village.LeaderCharacterId))
                {
                    errors.Add("Village " + village.Id + " references missing LeaderCharacterId " + village.LeaderCharacterId);
                }
                if (village.Departments != null)
                {
                    for (int d = 0; d < village.Departments.Count; d++)
                    {
                        EntityId headId = village.Departments[d].HeadCharacterId;
                        if (headId.IsValid && !world.Characters.ContainsKey(headId))
                        {
                            errors.Add("Village " + village.Id + " department " + village.Departments[d].DepartmentType +
                                       " references missing HeadCharacterId " + headId);
                        }
                    }
                }
            }

            foreach (RegionRecord region in world.Regions.Values)
            {
                if (region.CountryId.IsValid)
                {
                    AddToBucket(_countryRegions, region.CountryId, region.Id);
                }
                if (region.OwnerVillageId.IsValid)
                {
                    AddToBucket(_villageOwnedRegions, region.OwnerVillageId, region.Id);
                }
            }

            foreach (RegionLinkRecord link in world.RegionLinks.Values)
            {
                IndexRegionLink(link);
            }

            foreach (VillageRecord village in world.Villages.Values)
            {
                if (village.CountryId.IsValid)
                {
                    AddToBucket(_countryVillages, village.CountryId, village.Id);
                }
            }

            foreach (ClanRecord clan in world.Clans.Values)
            {
                if (clan.VillageId.IsValid && !world.Villages.ContainsKey(clan.VillageId))
                {
                    errors.Add("Clan " + clan.Id + " references missing VillageId " + clan.VillageId);
                }
                if (clan.LeaderCharacterId.IsValid && !world.Characters.ContainsKey(clan.LeaderCharacterId))
                {
                    errors.Add("Clan " + clan.Id + " references missing LeaderCharacterId " + clan.LeaderCharacterId);
                }
                if (clan.HeirCharacterId.IsValid && !world.Characters.ContainsKey(clan.HeirCharacterId))
                {
                    errors.Add("Clan " + clan.Id + " references missing HeirCharacterId " + clan.HeirCharacterId);
                }
            }

            foreach (CharacterRecord character in world.Characters.Values)
            {
                if (character.ClanId.IsValid && !world.Clans.ContainsKey(character.ClanId))
                {
                    errors.Add("Character " + character.Id + " references missing ClanId " + character.ClanId);
                }
                if (character.VillageId.IsValid && !world.Villages.ContainsKey(character.VillageId))
                {
                    errors.Add("Character " + character.Id + " references missing VillageId " + character.VillageId);
                }
                if (character.RegionId.IsValid && !world.Regions.ContainsKey(character.RegionId))
                {
                    errors.Add("Character " + character.Id + " references missing RegionId " + character.RegionId);
                }
                if (character.OrganizationId.IsValid && !world.Organizations.ContainsKey(character.OrganizationId))
                {
                    errors.Add("Character " + character.Id + " references missing OrganizationId " + character.OrganizationId);
                }
                if (character.FatherId.IsValid)
                {
                    if (character.FatherId == character.Id)
                        errors.Add("Character " + character.Id + " references self as FatherId.");
                    else if (!world.Characters.ContainsKey(character.FatherId))
                        errors.Add("Character " + character.Id + " references missing FatherId " + character.FatherId);
                }
                if (character.MotherId.IsValid)
                {
                    if (character.MotherId == character.Id)
                        errors.Add("Character " + character.Id + " references self as MotherId.");
                    else if (!world.Characters.ContainsKey(character.MotherId))
                        errors.Add("Character " + character.Id + " references missing MotherId " + character.MotherId);
                }
            }

            if (world.PlayerProfile.ControlledCharacterId.IsValid &&
                !world.Characters.ContainsKey(world.PlayerProfile.ControlledCharacterId))
            {
                errors.Add("PlayerProfile references missing ControlledCharacterId " + world.PlayerProfile.ControlledCharacterId);
            }

            for (int i = 0; i < world.PlayerProfile.Permissions.Count; i++)
            {
                ManagementPermission perm = world.PlayerProfile.Permissions[i];
                if (perm.DelegateCharacterId.IsValid && !world.Characters.ContainsKey(perm.DelegateCharacterId))
                {
                    errors.Add("PlayerProfile permission " + perm.TargetEntityId + "/" + perm.Scope +
                               " references missing DelegateCharacterId " + perm.DelegateCharacterId);
                }
            }

            foreach (MissionRecord mission in world.Missions.Values)
            {
                if (mission.IssuerVillageId.IsValid && !world.Villages.ContainsKey(mission.IssuerVillageId))
                {
                    errors.Add("Mission " + mission.Id + " references missing IssuerVillageId " + mission.IssuerVillageId);
                }
                if (mission.TargetRegionId.IsValid && !world.Regions.ContainsKey(mission.TargetRegionId))
                {
                    errors.Add("Mission " + mission.Id + " references missing TargetRegionId " + mission.TargetRegionId);
                }
                if (mission.AssignedClanId.IsValid && !world.Clans.ContainsKey(mission.AssignedClanId))
                {
                    errors.Add("Mission " + mission.Id + " references missing AssignedClanId " + mission.AssignedClanId);
                }
                for (int i = 0; i < mission.AssignedCharacterIds.Count; i++)
                {
                    EntityId charId = mission.AssignedCharacterIds[i];
                    if (!world.Characters.ContainsKey(charId))
                    {
                        errors.Add("Mission " + mission.Id + " references missing AssignedCharacterId " + charId);
                    }
                }
            }

            foreach (RelationshipRecord rel in world.Relationships.Values)
            {
                if (!world.Characters.ContainsKey(rel.CharacterAId))
                    errors.Add("Relationship " + rel.PairKey + " references missing CharacterAId " + rel.CharacterAId);
                if (!world.Characters.ContainsKey(rel.CharacterBId))
                    errors.Add("Relationship " + rel.PairKey + " references missing CharacterBId " + rel.CharacterBId);
                if (rel.MentorId.IsValid && !world.Characters.ContainsKey(rel.MentorId))
                    errors.Add("Relationship " + rel.PairKey + " references missing MentorId " + rel.MentorId);
            }

            foreach (ActiveWorldEventRecord ev in world.ActiveEvents.Values)
            {
                if (ev.RegionId.IsValid && !world.Regions.ContainsKey(ev.RegionId))
                    errors.Add("WorldEvent " + ev.Id + " references missing RegionId " + ev.RegionId);
                if (ev.VillageId.IsValid && !world.Villages.ContainsKey(ev.VillageId))
                    errors.Add("WorldEvent " + ev.Id + " references missing VillageId " + ev.VillageId);
                if (ev.ClanId.IsValid && !world.Clans.ContainsKey(ev.ClanId))
                    errors.Add("WorldEvent " + ev.Id + " references missing ClanId " + ev.ClanId);
                if (ev.CharacterId.IsValid && !world.Characters.ContainsKey(ev.CharacterId))
                    errors.Add("WorldEvent " + ev.Id + " references missing CharacterId " + ev.CharacterId);
            }

            foreach (DiplomaticRelationRecord dip in world.Diplomacy.Values)
            {
                if (!world.Villages.ContainsKey(dip.VillageAId))
                    errors.Add("Diplomacy " + dip.PairKey + " references missing VillageAId " + dip.VillageAId);
                if (!world.Villages.ContainsKey(dip.VillageBId))
                    errors.Add("Diplomacy " + dip.PairKey + " references missing VillageBId " + dip.VillageBId);
                if (dip.VillageAId == dip.VillageBId)
                    errors.Add("Diplomacy " + dip.PairKey + " cannot link village to itself.");
            }

            foreach (WarRecord war in world.Wars.Values)
            {
                if (!world.Villages.ContainsKey(war.AttackerVillageId))
                    errors.Add("War " + war.Id + " references missing AttackerVillageId " + war.AttackerVillageId);
                if (!world.Villages.ContainsKey(war.DefenderVillageId))
                    errors.Add("War " + war.Id + " references missing DefenderVillageId " + war.DefenderVillageId);
                if (war.AttackerVillageId == war.DefenderVillageId)
                    errors.Add("War " + war.Id + " cannot target same village.");
            }

            foreach (RogueOrganizationRecord org in world.Organizations.Values)
            {
                if (org.HideoutRegionId.IsValid && !world.Regions.ContainsKey(org.HideoutRegionId))
                    errors.Add("Organization " + org.Id + " references missing HideoutRegionId " + org.HideoutRegionId);
                if (org.LeaderCharacterId.IsValid && !world.Characters.ContainsKey(org.LeaderCharacterId))
                    errors.Add("Organization " + org.Id + " references missing LeaderCharacterId " + org.LeaderCharacterId);
            }

            return errors;
        }

        private static void AddKeyToBucket(Dictionary<EntityId, SortedSet<string>> dict, EntityId key, string value)
        {
            if (!dict.TryGetValue(key, out SortedSet<string> set))
            {
                set = new SortedSet<string>(System.StringComparer.Ordinal);
                dict[key] = set;
            }
            set.Add(value);
        }

        private static void AddToBucket(Dictionary<EntityId, SortedSet<EntityId>> dict, EntityId key, EntityId value)
        {
            if (!dict.TryGetValue(key, out SortedSet<EntityId> set))
            {
                set = new SortedSet<EntityId>();
                dict[key] = set;
            }

            set.Add(value);
        }

        private static void RemoveFromBucket(Dictionary<EntityId, SortedSet<EntityId>> dict, EntityId key, EntityId value)
        {
            if (dict.TryGetValue(key, out SortedSet<EntityId> set))
            {
                set.Remove(value);
                if (set.Count == 0)
                {
                    dict.Remove(key);
                }
            }
        }

        private static IReadOnlyList<EntityId> SnapshotBucket(Dictionary<EntityId, SortedSet<EntityId>> dict, EntityId key)
        {
            if (!dict.TryGetValue(key, out SortedSet<EntityId> set) || set.Count == 0)
            {
                return EmptyIds;
            }

            EntityId[] result = new EntityId[set.Count];
            set.CopyTo(result);
            return result;
        }
    }
}
