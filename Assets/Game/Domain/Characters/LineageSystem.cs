using System;
using System.Collections.Generic;
using Nindoryu.Core.Common;
using Nindoryu.Core.EventBus;
using Nindoryu.Core.GameTime;
using Nindoryu.Core.Random;
using Nindoryu.Domain.Clans;
using Nindoryu.Domain.Configs;
using Nindoryu.Domain.NinjaArts;
using Nindoryu.Domain.Player;
using Nindoryu.Domain.Relationships;
using Nindoryu.Domain.Villages;
using Nindoryu.Domain.World;

namespace Nindoryu.Domain.Characters
{
    /// <summary>
    /// 家族谱系、联姻、生育、自然衰老死亡与组织/主角传代继承系统。
    /// 单一事实来源原则：仅在 CharacterRecord 持久化 FatherId/MotherId 单向引用，配偶关系统一写入 WorldState.Relationships。
    /// </summary>
    public static class LineageSystem
    {
        private const uint LifecycleSalt = 0x4C494E45u;

        private static readonly string[] FallbackGivenNames =
        {
            "岚", "川", "璃", "鸣", "炎", "澈", "月", "羽", "汐", "岳", "霜", "星", "影", "衡", "枫", "尘"
        };

        private static readonly ChakraElement[] FiveElements =
        {
            ChakraElement.Flame,
            ChakraElement.Gale,
            ChakraElement.Thunder,
            ChakraElement.Earth,
            ChakraElement.Tide
        };

        private static readonly PersonalityTrait[] AllTraits = (PersonalityTrait[])Enum.GetValues(typeof(PersonalityTrait));

        public static bool AreCloseKin(WorldState world, EntityId aId, EntityId bId)
        {
            if (world == null) throw new ArgumentNullException(nameof(world));
            if (aId == bId) return true;
            if (!world.Characters.TryGetValue(aId, out CharacterRecord a) ||
                !world.Characters.TryGetValue(bId, out CharacterRecord b))
            {
                return false;
            }

            // 直系亲子
            if (a.FatherId == b.Id || a.MotherId == b.Id || b.FatherId == a.Id || b.MotherId == a.Id)
            {
                return true;
            }

            // 同父或同母兄弟姐妹
            if (a.FatherId.IsValid && a.FatherId == b.FatherId) return true;
            if (a.MotherId.IsValid && a.MotherId == b.MotherId) return true;

            return false;
        }

        public static bool CanMarry(
            WorldState world,
            EntityId aId,
            EntityId bId,
            GlobalBalanceConfig balance,
            out string error)
        {
            error = string.Empty;
            if (world == null || balance == null)
            {
                error = "Invalid arguments.";
                return false;
            }

            if (aId == bId)
            {
                error = "Character cannot marry themselves.";
                return false;
            }

            if (!world.Characters.TryGetValue(aId, out CharacterRecord a) || !a.IsAlive)
            {
                error = "First character does not exist or is deceased.";
                return false;
            }

            if (!world.Characters.TryGetValue(bId, out CharacterRecord b) || !b.IsAlive)
            {
                error = "Second character does not exist or is deceased.";
                return false;
            }

            int ageA = world.CurrentDate.CalculateAgeYears(a.BirthDay);
            int ageB = world.CurrentDate.CalculateAgeYears(b.BirthDay);
            if (ageA < balance.MinMarriageAge || ageB < balance.MinMarriageAge)
            {
                error = "Both characters must be at least " + balance.MinMarriageAge + " years old to marry.";
                return false;
            }

            if (world.Index.GetAliveSpouse(world, aId).IsValid)
            {
                error = a.Name + " already has a living spouse.";
                return false;
            }

            if (world.Index.GetAliveSpouse(world, bId).IsValid)
            {
                error = b.Name + " already has a living spouse.";
                return false;
            }

            if (AreCloseKin(world, aId, bId))
            {
                error = "Close kin cannot marry.";
                return false;
            }

            return true;
        }

        public static bool ArrangeMarriage(
            WorldState world,
            EntityId aId,
            EntityId bId,
            EntityId targetClanId,
            GlobalBalanceConfig balance,
            IEventBus eventBus,
            out string error)
        {
            if (!CanMarry(world, aId, bId, balance, out error))
            {
                return false;
            }

            CharacterRecord a = world.Characters[aId];
            CharacterRecord b = world.Characters[bId];

            RelationshipSystem.EstablishSpouseBond(world, aId, bId, world.CurrentDay, minAffinity: 50, eventBus: eventBus);

            EntityId marriageClanId = targetClanId.IsValid && world.Clans.ContainsKey(targetClanId)
                ? targetClanId
                : a.ClanId;

            if (targetClanId.IsValid && world.Clans.TryGetValue(targetClanId, out ClanRecord targetClan))
            {
                TryMergeIntoClan(world, a, targetClan);
                TryMergeIntoClan(world, b, targetClan);
            }

            a.AddBiography(world.CurrentDay, "Marriage", "与 " + b.Name + " 结为眷侣。", b.Id);
            b.AddBiography(world.CurrentDay, "Marriage", "与 " + a.Name + " 结为眷侣。", a.Id);

            bool involvesLeader = IsOrganizationLeader(world, a.Id) || IsOrganizationLeader(world, b.Id);
            if (involvesLeader)
            {
                world.AddHistory("Marriage", a.Name + " 与 " + b.Name + " 喜结连理。", a.Id, b.Id);
            }

            eventBus?.Publish(new CharactersMarriedEvent(world.CurrentDay, a.Id, b.Id, marriageClanId));
            return true;
        }

        public static CharacterRecord CreateOffspring(
            WorldState world,
            EntityId fatherId,
            EntityId motherId,
            GlobalBalanceConfig balance,
            BloodlineCatalog bloodlines,
            WorldGenerationConfig worldConfig,
            DeterministicRng rng,
            IEventBus eventBus = null)
        {
            if (world == null) throw new ArgumentNullException(nameof(world));
            if (balance == null) throw new ArgumentNullException(nameof(balance));
            if (bloodlines == null) throw new ArgumentNullException(nameof(bloodlines));
            if (rng == null) throw new ArgumentNullException(nameof(rng));

            CharacterRecord father = world.Characters[fatherId];
            CharacterRecord mother = world.Characters[motherId];

            EntityId clanId = father.ClanId.IsValid ? father.ClanId : mother.ClanId;
            EntityId villageId = father.VillageId.IsValid ? father.VillageId : mother.VillageId;
            EntityId regionId = father.RegionId.IsValid ? father.RegionId : mother.RegionId;
            if (clanId.IsValid && world.Clans.TryGetValue(clanId, out ClanRecord clan))
            {
                villageId = clan.VillageId;
                if (villageId.IsValid && world.Villages.TryGetValue(villageId, out VillageRecord village))
                {
                    regionId = village.RegionId;
                }
            }

            SimulationTier tier = (father.SimulationTier == SimulationTier.Tier1Full || mother.SimulationTier == SimulationTier.Tier1Full)
                ? SimulationTier.Tier1Full
                : SimulationTier.Tier2Light;

            CharacterBloodlineState childBloodline = BloodlineSystem.InheritBloodline(
                father.Bloodline, mother.Bloodline, bloodlines, balance, rng);

            BloodlineConfig bloodlineCfg = null;
            if (!BloodlineSystem.IsCommon(childBloodline.BloodlineId))
            {
                bloodlines.TryGet(childBloodline.BloodlineId, out bloodlineCfg);
            }

            CharacterTalents childTalents = InheritTalents(father.Talents, mother.Talents, bloodlineCfg, balance, rng);
            ChakraAffinities childAffinities = InheritAffinities(father.ChakraAffinities, mother.ChakraAffinities, bloodlineCfg, rng);

            CoreAttributes childAttrs = new CoreAttributes(
                rng.NextInt(3, 7),
                rng.NextInt(3, 7),
                rng.NextInt(3, 7),
                rng.NextInt(3, 7),
                rng.NextInt(3, 7),
                rng.NextInt(3, 7));

            string surname = ExtractSurname(father.Name);
            string givenName = (worldConfig != null && worldConfig.GivenNamePool != null && worldConfig.GivenNamePool.Count > 0)
                ? rng.Pick(worldConfig.GivenNamePool)
                : rng.Pick(FallbackGivenNames);

            EntityId childId = world.IdGenerator.Next(EntityKind.Character);
            CharacterRecord child = new CharacterRecord
            {
                Id = childId,
                Name = surname + "·" + givenName,
                BirthDay = world.CurrentDay,
                IsAlive = true,
                SimulationTier = tier,
                SocialRole = SocialIdentity.Ninja,
                NinjaRank = NinjaRank.None,
                ClanId = clanId,
                VillageId = villageId,
                RegionId = regionId,
                FatherId = fatherId,
                MotherId = motherId,
                DeathDay = -1,
                CauseOfDeath = string.Empty,
                Generation = Math.Max(father.Generation, mother.Generation) + 1,
                Bloodline = childBloodline,
                Attributes = childAttrs,
                Talents = childTalents,
                ChakraAffinities = childAffinities,
                Personality = RollChildPersonality(rng),
                CombatExperience = 0,
                Wealth = 0,
                TrainingProgress = 0
            };

            world.Characters[child.Id] = child;
            world.Index.IndexCharacter(child);

            RelationshipSystem.EstablishKinBond(world, fatherId, child.Id, world.CurrentDay, initialAffinity: 60);
            RelationshipSystem.EstablishKinBond(world, motherId, child.Id, world.CurrentDay, initialAffinity: 60);

            string clanName = clanId.IsValid && world.Clans.TryGetValue(clanId, out ClanRecord clanRec) ? clanRec.Name : "本族";
            child.AddBiography(world.CurrentDay, "Birth", "出生于 " + clanName + "，为 " + father.Name + " 与 " + mother.Name + " 之子。", clanId);
            father.AddBiography(world.CurrentDay, "Family", "喜得子嗣 " + child.Name + "。", child.Id);
            mother.AddBiography(world.CurrentDay, "Family", "喜得子嗣 " + child.Name + "。", child.Id);

            world.AddHistory("Birth", father.Name + " 与 " + mother.Name + " 诞下子嗣 " + child.Name + "。", child.Id, clanId);
            eventBus?.Publish(new CharacterBornEvent(world.CurrentDay, child.Id, fatherId, motherId, clanId, childBloodline.BloodlineId));
            return child;
        }

        public static void KillCharacter(
            WorldState world,
            EntityId charId,
            string causeOfDeath,
            GlobalBalanceConfig balance,
            IEventBus eventBus = null)
        {
            if (world == null) throw new ArgumentNullException(nameof(world));
            if (balance == null) throw new ArgumentNullException(nameof(balance));
            if (!world.Characters.TryGetValue(charId, out CharacterRecord ch) || !ch.IsAlive)
            {
                return;
            }

            string reason = string.IsNullOrWhiteSpace(causeOfDeath) ? "寿终正寝" : causeOfDeath;
            int ageYears = world.CurrentDate.CalculateAgeYears(ch.BirthDay);

            ch.IsAlive = false;
            ch.DeathDay = world.CurrentDay;
            ch.CauseOfDeath = reason;
            ch.TrainingQueue.Clear();
            world.Index.OnCharacterDied(charId);
            VillageEconomySystem.ClearCharacterFromDepartmentHeads(world, charId);
            DelegationSystem.ClearDeadDelegate(world, charId, eventBus);

            ch.AddBiography(world.CurrentDay, "Death", "享年 " + ageYears + " 岁，因【" + reason + "】辞世。", ch.ClanId);
            world.AddHistory("Death", ch.Name + " 享年 " + ageYears + " 岁，因【" + reason + "】辞世。", ch.Id, ch.ClanId);
            eventBus?.Publish(new CharacterDiedEvent(world.CurrentDay, ch.Id, ageYears, reason));

            EntityId newClanLeaderId = EntityId.None;
            if (ch.ClanId.IsValid && world.Clans.TryGetValue(ch.ClanId, out ClanRecord clan))
            {
                if (clan.LeaderCharacterId == ch.Id)
                {
                    newClanLeaderId = SelectClanSuccessor(world, clan, ch.Id, balance);
                    clan.LeaderCharacterId = newClanLeaderId;
                    clan.HeirCharacterId = SelectClanHeir(world, clan, newClanLeaderId, balance);
                    ClanPoliticsSystem.SynchronizeClanRoles(world, clan);

                    if (newClanLeaderId.IsValid)
                    {
                        CharacterRecord newLeader = world.Characters[newClanLeaderId];
                        newLeader.AddBiography(world.CurrentDay, "Succession", "继任 " + clan.Name + " 族长。", clan.Id);
                        world.AddHistory("Succession", newLeader.Name + " 继任 " + clan.Name + " 族长。", clan.Id, newLeader.Id);
                    }

                    eventBus?.Publish(new SuccessionOccurredEvent(world.CurrentDay, clan.Id, ch.Id, newClanLeaderId, false));
                }
                else if (clan.HeirCharacterId == ch.Id)
                {
                    clan.HeirCharacterId = SelectClanHeir(world, clan, clan.LeaderCharacterId, balance);
                    ClanPoliticsSystem.SynchronizeClanRoles(world, clan);
                }
                else
                {
                    ClanPoliticsSystem.SynchronizeClanRoles(world, clan);
                }
            }

            // 个人遗产转移（守恒：转给继任族长/在世子女/在世配偶，否则归入家族金库）
            if (ch.Wealth > 0)
            {
                EntityId estateHeirId = DetermineEstateHeir(world, ch, newClanLeaderId, balance);
                if (estateHeirId.IsValid && world.Characters.TryGetValue(estateHeirId, out CharacterRecord estateHeir))
                {
                    estateHeir.Wealth += ch.Wealth;
                    estateHeir.AddBiography(world.CurrentDay, "Inheritance", "继承了 " + ch.Name + " 的遗产 " + ch.Wealth + "。", ch.Id);
                    ch.Wealth = 0;
                }
                else if (ch.ClanId.IsValid && world.Clans.TryGetValue(ch.ClanId, out ClanRecord estateClan))
                {
                    estateClan.Wealth += ch.Wealth;
                    ch.Wealth = 0;
                }
            }

            // 忍村领袖继任
            if (ch.VillageId.IsValid && world.Villages.TryGetValue(ch.VillageId, out VillageRecord village) && village.LeaderCharacterId == ch.Id)
            {
                EntityId newVillageLeaderId = SelectVillageSuccessor(world, village, ch.Id, balance);
                village.LeaderCharacterId = newVillageLeaderId;
                if (newVillageLeaderId.IsValid)
                {
                    CharacterRecord newVL = world.Characters[newVillageLeaderId];
                    newVL.AddBiography(world.CurrentDay, "Succession", "继任 " + village.Name + " 领袖。", village.Id);
                    world.AddHistory("Succession", newVL.Name + " 继任 " + village.Name + " 领袖。", village.Id, newVL.Id);
                }
                eventBus?.Publish(new SuccessionOccurredEvent(world.CurrentDay, village.Id, ch.Id, newVillageLeaderId, false));
            }

            // 玩家主控角色无缝传代
            if (world.PlayerProfile.ControlledCharacterId == ch.Id)
            {
                EntityId nextHeroId = SelectPlayerSuccessor(world, ch, newClanLeaderId, balance);
                world.PlayerProfile.RevokePermission(ch.Id, Player.PermissionScope.PersonalControl);
                world.PlayerProfile.ControlledCharacterId = nextHeroId;

                if (nextHeroId.IsValid)
                {
                    world.PlayerProfile.GrantPermission(nextHeroId, Player.PermissionScope.PersonalControl);
                    CharacterRecord nextHero = world.Characters[nextHeroId];
                    nextHero.AddBiography(world.CurrentDay, "Legacy", "承接 " + ch.Name + " 的遗志，成为新一代传承者。", ch.Id);
                    world.AddHistory("PlayerSuccession", "传承移交：" + ch.Name + " → " + nextHero.Name + "。", ch.Id, nextHeroId);
                }

                eventBus?.Publish(new SuccessionOccurredEvent(world.CurrentDay, world.WorldId, ch.Id, nextHeroId, true));
            }
        }

        public static void ProcessYearlyLifecycle(
            WorldState world,
            GameDate date,
            GlobalBalanceConfig balance,
            BloodlineCatalog bloodlines,
            SkillCatalog skills,
            WorldGenerationConfig worldConfig,
            IEventBus eventBus = null)
        {
            if (world == null || balance == null) return;

            // 快照按 EntityId 升序排列，避免遍历中产生子嗣修改字典
            List<EntityId> charIds = WorldState.SortedKeys(world.Characters);
            for (int i = 0; i < charIds.Count; i++)
            {
                EntityId charId = charIds[i];
                if (!world.Characters.TryGetValue(charId, out CharacterRecord ch) || !ch.IsAlive)
                {
                    continue;
                }

                int ageYears = date.CalculateAgeYears(ch.BirthDay);
                DeterministicRng subRng = DeterministicRng.DeriveSubStream(world.Seed, charId, date.TotalDays, LifecycleSalt);

                // 1) 成长里程碑：6 岁入学，12 岁毕业晋升下忍
                if (ageYears >= 6 && ch.NinjaRank == NinjaRank.None)
                {
                    ch.NinjaRank = NinjaRank.Academy;
                    ch.AddBiography(date.TotalDays, "Milestone", "年满六岁，进入忍者学堂修习。", ch.VillageId);
                }
                else if (ageYears >= 12 && ch.NinjaRank == NinjaRank.Academy)
                {
                    ch.NinjaRank = NinjaRank.Genin;
                    ch.AddBiography(date.TotalDays, "Milestone", "从忍者学堂毕业，正式成为下忍。", ch.VillageId);
                    if (skills != null)
                    {
                        GrantGraduationSkills(ch, skills);
                    }
                }

                // 2) 血统觉醒判定
                if (bloodlines != null && BloodlineSystem.CanAttemptAwakening(ch, ageYears, bloodlines))
                {
                    BloodlineSystem.TryAwaken(world, ch, ageYears, bloodlines, subRng, eventBus);
                }

                // 任务中角色跳过本年度婚育与寿终判定
                if (world.Index.IsCharacterOnMission(ch.Id))
                {
                    continue;
                }

                // 3) 自动婚育
                EntityId spouseId = world.Index.GetAliveSpouse(world, ch.Id);
                if (spouseId.IsValid && ch.Id < spouseId && bloodlines != null)
                {
                    CharacterRecord spouse = world.Characters[spouseId];
                    int spouseAge = date.CalculateAgeYears(spouse.BirthDay);
                    if (ageYears >= balance.MinMarriageAge && ageYears <= balance.MaxFertileAge &&
                        spouseAge >= balance.MinMarriageAge && spouseAge <= balance.MaxFertileAge)
                    {
                        int sharedChildren = CountSharedChildren(world, ch.Id, spouseId, out long latestBirthDay);
                        bool cooldownOk = sharedChildren == 0 || (date.TotalDays - latestBirthDay) >= balance.ChildbirthCooldownDays;
                        if (sharedChildren < balance.MaxChildrenPerCouple && cooldownOk &&
                            subRng.NextDouble() < balance.AnnualChildbirthChance)
                        {
                            CreateOffspring(world, ch.Id, spouseId, balance, bloodlines, worldConfig, subRng, eventBus);
                        }
                    }
                }
                else if (!spouseId.IsValid &&
                         ch.Id != world.PlayerProfile.ControlledCharacterId &&
                         ageYears >= 20 && ageYears <= 35 &&
                         IsClanLeaderOrHeir(world, ch.Id) &&
                         subRng.NextDouble() < 0.20)
                {
                    EntityId partnerId = FindEligiblePartner(world, ch, balance);
                    if (partnerId.IsValid)
                    {
                        ArrangeMarriage(world, ch.Id, partnerId, ch.ClanId, balance, eventBus, out _);
                    }
                }

                // 4) 高龄自然死亡判定
                if (ageYears >= balance.MortalityStartAge)
                {
                    double mortalityRate;
                    if (ageYears >= balance.MaxLifespanAge)
                    {
                        mortalityRate = 1.0;
                    }
                    else
                    {
                        double injuryBonus = ch.Condition.InjurySeverity >= balance.InjuryDisableThreshold ? 0.10 : 0.0;
                        mortalityRate = balance.MortalityBaseAnnualRate +
                                        ((ageYears - balance.MortalityStartAge) * balance.MortalityRatePerYearAfterStart) +
                                        injuryBonus;
                        if (mortalityRate > 0.95) mortalityRate = 0.95;
                    }

                    if (subRng.NextDouble() < mortalityRate)
                    {
                        KillCharacter(world, ch.Id, "寿终正寝", balance, eventBus);
                    }
                }
            }
        }

        private static void TryMergeIntoClan(WorldState world, CharacterRecord member, ClanRecord targetClan)
        {
            if (member.ClanId == targetClan.Id) return;
            if (IsOrganizationLeader(world, member.Id)) return;

            EntityId oldClan = member.ClanId;
            EntityId oldVillage = member.VillageId;
            EntityId oldRegion = member.RegionId;

            member.ClanId = targetClan.Id;
            world.Index.OnCharacterClanChanged(member.Id, oldClan, targetClan.Id);

            if (targetClan.VillageId.IsValid && targetClan.VillageId != oldVillage)
            {
                member.VillageId = targetClan.VillageId;
                world.Index.OnCharacterVillageChanged(member.Id, oldVillage, targetClan.VillageId);

                if (world.Villages.TryGetValue(targetClan.VillageId, out VillageRecord v) && v.RegionId != oldRegion)
                {
                    member.RegionId = v.RegionId;
                    world.Index.OnCharacterRegionChanged(member.Id, oldRegion, v.RegionId);
                }
            }
        }

        private static bool IsOrganizationLeader(WorldState world, EntityId charId)
        {
            if (!world.Characters.TryGetValue(charId, out CharacterRecord ch)) return false;
            if (ch.ClanId.IsValid && world.Clans.TryGetValue(ch.ClanId, out ClanRecord c) && c.LeaderCharacterId == charId)
                return true;
            if (ch.VillageId.IsValid && world.Villages.TryGetValue(ch.VillageId, out VillageRecord v) && v.LeaderCharacterId == charId)
                return true;
            return false;
        }

        private static bool IsClanLeaderOrHeir(WorldState world, EntityId charId)
        {
            if (!world.Characters.TryGetValue(charId, out CharacterRecord ch) || !ch.ClanId.IsValid) return false;
            if (!world.Clans.TryGetValue(ch.ClanId, out ClanRecord c)) return false;
            return c.LeaderCharacterId == charId || c.HeirCharacterId == charId;
        }

        private static EntityId FindEligiblePartner(WorldState world, CharacterRecord seeker, GlobalBalanceConfig balance)
        {
            if (!seeker.VillageId.IsValid) return EntityId.None;
            IReadOnlyList<EntityId> residents = world.Index.GetVillageResidents(seeker.VillageId);
            for (int i = 0; i < residents.Count; i++)
            {
                EntityId candidateId = residents[i];
                if (candidateId == seeker.Id) continue;
                if (!world.Characters.TryGetValue(candidateId, out CharacterRecord candidate) || !candidate.IsAlive) continue;
                if (candidateId == world.PlayerProfile.ControlledCharacterId) continue;
                if (IsOrganizationLeader(world, candidateId)) continue;
                if (CanMarry(world, seeker.Id, candidateId, balance, out _))
                {
                    return candidateId;
                }
            }

            return EntityId.None;
        }

        private static int CountSharedChildren(WorldState world, EntityId aId, EntityId bId, out long latestBirthDay)
        {
            latestBirthDay = -1;
            int count = 0;
            IReadOnlyList<EntityId> children = world.Index.GetChildren(aId);
            for (int i = 0; i < children.Count; i++)
            {
                if (!world.Characters.TryGetValue(children[i], out CharacterRecord child)) continue;
                bool isShared = (child.FatherId == aId && child.MotherId == bId) ||
                                (child.FatherId == bId && child.MotherId == aId);
                if (!isShared) continue;
                count++;
                if (child.BirthDay > latestBirthDay) latestBirthDay = child.BirthDay;
            }
            return count;
        }

        private static EntityId SelectClanSuccessor(WorldState world, ClanRecord clan, EntityId deceasedId, GlobalBalanceConfig balance)
        {
            return ClanPoliticsSystem.SelectSuccessorByLaw(world, clan, deceasedId, balance);
        }

        private static EntityId SelectClanHeir(WorldState world, ClanRecord clan, EntityId currentLeaderId, GlobalBalanceConfig balance)
        {
            return SelectBestChildOrMember(world, clan.Id, currentLeaderId, balance);
        }

        private static EntityId SelectBestChildOrMember(WorldState world, EntityId clanId, EntityId excludeId, GlobalBalanceConfig balance)
        {
            EntityId bestChild = EntityId.None;
            double bestChildScore = -1.0;

            if (excludeId.IsValid)
            {
                IReadOnlyList<EntityId> children = world.Index.GetChildren(excludeId);
                for (int i = 0; i < children.Count; i++)
                {
                    if (!world.Characters.TryGetValue(children[i], out CharacterRecord c) || !c.IsAlive || c.ClanId != clanId) continue;
                    double score = PowerRatingCalculator.Evaluate(c, balance).Score;
                    if (score > bestChildScore || (Math.Abs(score - bestChildScore) < 0.0001 && (!bestChild.IsValid || c.Id < bestChild)))
                    {
                        bestChildScore = score;
                        bestChild = c.Id;
                    }
                }
            }

            if (bestChild.IsValid) return bestChild;

            EntityId bestMember = EntityId.None;
            double bestMemberScore = -1.0;
            IReadOnlyList<EntityId> members = world.Index.GetClanMembers(clanId);
            for (int i = 0; i < members.Count; i++)
            {
                EntityId mId = members[i];
                if (mId == excludeId) continue;
                if (!world.Characters.TryGetValue(mId, out CharacterRecord m) || !m.IsAlive) continue;
                double score = PowerRatingCalculator.Evaluate(m, balance).Score;
                if (score > bestMemberScore || (Math.Abs(score - bestMemberScore) < 0.0001 && (!bestMember.IsValid || m.Id < bestMember)))
                {
                    bestMemberScore = score;
                    bestMember = m.Id;
                }
            }

            return bestMember;
        }

        private static EntityId DetermineEstateHeir(WorldState world, CharacterRecord deceased, EntityId newClanLeaderId, GlobalBalanceConfig balance)
        {
            if (newClanLeaderId.IsValid && world.Characters.TryGetValue(newClanLeaderId, out CharacterRecord nl) && nl.IsAlive)
            {
                return nl.Id;
            }

            EntityId bestChild = EntityId.None;
            double bestChildScore = -1.0;
            IReadOnlyList<EntityId> children = world.Index.GetChildren(deceased.Id);
            for (int i = 0; i < children.Count; i++)
            {
                if (!world.Characters.TryGetValue(children[i], out CharacterRecord child) || !child.IsAlive) continue;
                double score = PowerRatingCalculator.Evaluate(child, balance).Score;
                if (score > bestChildScore)
                {
                    bestChildScore = score;
                    bestChild = child.Id;
                }
            }
            if (bestChild.IsValid) return bestChild;

            return world.Index.GetAliveSpouse(world, deceased.Id);
        }

        private static EntityId SelectVillageSuccessor(WorldState world, VillageRecord village, EntityId deceasedId, GlobalBalanceConfig balance)
        {
            EntityId best = EntityId.None;
            double bestScore = -1.0;

            IReadOnlyList<EntityId> clans = world.Index.GetVillageClans(village.Id);
            for (int i = 0; i < clans.Count; i++)
            {
                if (!world.Clans.TryGetValue(clans[i], out ClanRecord clan)) continue;
                if (!clan.LeaderCharacterId.IsValid || clan.LeaderCharacterId == deceasedId) continue;
                if (!world.Characters.TryGetValue(clan.LeaderCharacterId, out CharacterRecord leader) || !leader.IsAlive) continue;
                double score = PowerRatingCalculator.Evaluate(leader, balance).Score;
                if (score > bestScore)
                {
                    bestScore = score;
                    best = leader.Id;
                }
            }

            if (best.IsValid) return best;

            IReadOnlyList<EntityId> residents = world.Index.GetVillageResidents(village.Id);
            for (int i = 0; i < residents.Count; i++)
            {
                EntityId rId = residents[i];
                if (rId == deceasedId) continue;
                if (!world.Characters.TryGetValue(rId, out CharacterRecord r) || !r.IsAlive) continue;
                double score = PowerRatingCalculator.Evaluate(r, balance).Score;
                if (score > bestScore)
                {
                    bestScore = score;
                    best = r.Id;
                }
            }

            return best;
        }

        private static EntityId SelectPlayerSuccessor(WorldState world, CharacterRecord deceased, EntityId newClanLeaderId, GlobalBalanceConfig balance)
        {
            if (newClanLeaderId.IsValid && world.Characters.TryGetValue(newClanLeaderId, out CharacterRecord nl) && nl.IsAlive)
            {
                return nl.Id;
            }

            EntityId bestChild = DetermineEstateHeir(world, deceased, EntityId.None, balance);
            if (bestChild.IsValid) return bestChild;

            if (deceased.ClanId.IsValid)
            {
                EntityId clanMember = SelectBestChildOrMember(world, deceased.ClanId, deceased.Id, balance);
                if (clanMember.IsValid) return clanMember;
            }

            List<EntityId> allIds = WorldState.SortedKeys(world.Characters);
            for (int i = 0; i < allIds.Count; i++)
            {
                if (allIds[i] != deceased.Id && world.Characters[allIds[i]].IsAlive)
                {
                    return allIds[i];
                }
            }

            return EntityId.None;
        }

        private static CharacterTalents InheritTalents(
            CharacterTalents father,
            CharacterTalents mother,
            BloodlineConfig bloodlineCfg,
            GlobalBalanceConfig balance,
            DeterministicRng rng)
        {
            return new CharacterTalents(
                InheritSingleTalent(father.BodyPotential, mother.BodyPotential, bloodlineCfg != null ? bloodlineCfg.BodyTalentBonus : 0, balance, rng),
                InheritSingleTalent(father.ChakraPotential, mother.ChakraPotential, bloodlineCfg != null ? bloodlineCfg.ChakraTalentBonus : 0, balance, rng),
                InheritSingleTalent(father.NinjutsuPotential, mother.NinjutsuPotential, bloodlineCfg != null ? bloodlineCfg.NinjutsuTalentBonus : 0, balance, rng),
                InheritSingleTalent(father.TaijutsuPotential, mother.TaijutsuPotential, bloodlineCfg != null ? bloodlineCfg.TaijutsuTalentBonus : 0, balance, rng),
                InheritSingleTalent(father.GenjutsuPotential, mother.GenjutsuPotential, bloodlineCfg != null ? bloodlineCfg.GenjutsuTalentBonus : 0, balance, rng),
                InheritSingleTalent(father.CombatPotential, mother.CombatPotential, bloodlineCfg != null ? bloodlineCfg.CombatTalentBonus : 0, balance, rng));
        }

        private static int InheritSingleTalent(
            int fScore,
            int mScore,
            int bloodlineBonus,
            GlobalBalanceConfig balance,
            DeterministicRng rng)
        {
            double avg = (fScore + mScore) / 2.0;
            double triangular = rng.NextDouble() + rng.NextDouble() - 1.0; // [-1, 1]
            double value = avg + (triangular * balance.TalentInheritanceVariance);

            if (rng.NextDouble() < balance.TalentMutationChance)
            {
                value += rng.NextInt(10, 21);
            }

            value += bloodlineBonus;
            int rounded = (int)Math.Round(value, MidpointRounding.AwayFromZero);
            if (rounded < balance.TalentScoreMin) return balance.TalentScoreMin;
            if (rounded > balance.TalentScoreMax) return balance.TalentScoreMax;
            return rounded;
        }

        private static ChakraAffinities InheritAffinities(
            ChakraAffinities father,
            ChakraAffinities mother,
            BloodlineConfig bloodlineCfg,
            DeterministicRng rng)
        {
            ChakraAffinities result = new ChakraAffinities();
            ChakraElement bestElement = ChakraElement.Flame;
            int bestValue = -1;

            for (int i = 0; i < FiveElements.Length; i++)
            {
                ChakraElement el = FiveElements[i];
                int fVal = father != null ? father.GetAffinity(el) : 20;
                int mVal = mother != null ? mother.GetAffinity(el) : 20;
                int inherited = (int)Math.Round((fVal + mVal) * 0.45, MidpointRounding.AwayFromZero) + rng.NextInt(5, 25);
                if (bloodlineCfg != null && bloodlineCfg.PrimaryElementBias == el)
                {
                    inherited += 15;
                }
                if (inherited > 100) inherited = 100;
                if (inherited < 0) inherited = 0;
                result.SetAffinity(el, inherited);

                if (inherited > bestValue)
                {
                    bestValue = inherited;
                    bestElement = el;
                }
            }

            result.PrimaryElement = bestElement;
            return result;
        }

        private static PersonalityProfile RollChildPersonality(DeterministicRng rng)
        {
            PersonalityProfile profile = new PersonalityProfile
            {
                Bravery = rng.NextInt(25, 80),
                Ambition = rng.NextInt(25, 80),
                Loyalty = rng.NextInt(30, 85),
                Sociability = rng.NextInt(25, 80)
            };

            profile.AddTrait(AllTraits[rng.NextInt(0, AllTraits.Length)]);
            profile.AddTrait(AllTraits[rng.NextInt(0, AllTraits.Length)]);
            return profile;
        }

        private static void GrantGraduationSkills(CharacterRecord ch, SkillCatalog skills)
        {
            if (skills.TryGet("sk_basic_strike", out SkillConfig basic))
            {
                SkillLearningService.LearnSkill(ch, basic, ignorePrerequisites: true);
            }

            IReadOnlyList<SkillConfig> elSkills = skills.GetByElement(ch.ChakraAffinities.PrimaryElement);
            for (int i = 0; i < elSkills.Count; i++)
            {
                if (elSkills[i].Rank <= SkillRank.D && SkillLearningService.CanLearn(ch, elSkills[i]))
                {
                    SkillLearningService.LearnSkill(ch, elSkills[i]);
                    break;
                }
            }
        }

        private static string ExtractSurname(string fullName)
        {
            if (string.IsNullOrEmpty(fullName)) return "无名";
            int sepIdx = fullName.IndexOf('·');
            return sepIdx > 0 ? fullName.Substring(0, sepIdx) : fullName;
        }
    }
}
