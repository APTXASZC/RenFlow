using System;
using System.Collections.Generic;
using Nindoryu.Core.Common;
using Nindoryu.Core.EventBus;
using Nindoryu.Core.GameTime;
using Nindoryu.Core.Random;
using Nindoryu.Domain.Characters;
using Nindoryu.Domain.Configs;
using Nindoryu.Domain.Player;
using Nindoryu.Domain.Relationships;
using Nindoryu.Domain.World;

namespace Nindoryu.Domain.Clans
{
    /// <summary>
    /// 忍族内部政治引擎：长老任免、派系与忠诚演化、继承法择优、长老会投票表决与族长政变机制。
    /// 单一事实来源原则：不维护冗余 ElderIds / 派系列表，统一基于 WorldIndex.GetClanMembers 实时查询。
    /// </summary>
    public static class ClanPoliticsSystem
    {
        private const uint MonthlyPoliticsSalt = 0x504F4C49u;
        private const long StipendPerMember = 100L;
        private const int CouncilCooldownDaysForAutoCoup = 90;

        public static IReadOnlyList<EntityId> GetAliveElders(WorldState world, EntityId clanId)
        {
            if (world == null) throw new ArgumentNullException(nameof(world));
            IReadOnlyList<EntityId> members = world.Index.GetClanMembers(clanId);
            List<EntityId> elders = new List<EntityId>();
            for (int i = 0; i < members.Count; i++)
            {
                if (world.Characters.TryGetValue(members[i], out CharacterRecord ch) &&
                    ch.IsAlive &&
                    ch.ClanRole == ClanRole.Elder)
                {
                    elders.Add(ch.Id);
                }
            }
            return elders;
        }

        public static void SynchronizeClanRoles(WorldState world, ClanRecord clan)
        {
            if (world == null || clan == null) return;
            IReadOnlyList<EntityId> members = world.Index.GetClanMembers(clan.Id);
            for (int i = 0; i < members.Count; i++)
            {
                if (!world.Characters.TryGetValue(members[i], out CharacterRecord ch)) continue;

                if (!ch.IsAlive)
                {
                    ch.ClanRole = ClanRole.None;
                    continue;
                }

                if (ch.Id == clan.LeaderCharacterId)
                {
                    ch.ClanRole = ClanRole.Leader;
                    ch.ClanFaction = ClanFactionType.Loyalist;
                    ch.ClanLoyalty = 100;
                }
                else if (ch.Id == clan.HeirCharacterId)
                {
                    ch.ClanRole = ClanRole.Heir;
                }
                else if (ch.ClanRole == ClanRole.Leader || ch.ClanRole == ClanRole.Heir || ch.ClanRole == ClanRole.None)
                {
                    ch.ClanRole = ClanRole.Member;
                }
            }
        }

        public static bool AppointElder(
            WorldState world,
            EntityId clanId,
            EntityId memberId,
            GlobalBalanceConfig balance,
            IEventBus eventBus,
            out string error)
        {
            error = string.Empty;
            if (world == null || balance == null)
            {
                error = "Invalid arguments.";
                return false;
            }

            if (!world.Clans.TryGetValue(clanId, out ClanRecord clan))
            {
                error = "Clan does not exist.";
                return false;
            }

            if (!world.Characters.TryGetValue(memberId, out CharacterRecord member) || !member.IsAlive)
            {
                error = "Character does not exist or is deceased.";
                return false;
            }

            if (member.ClanId != clan.Id)
            {
                error = "Character does not belong to target clan.";
                return false;
            }

            if (member.Id == clan.LeaderCharacterId || member.Id == clan.HeirCharacterId)
            {
                error = "Clan leader or heir cannot be appointed as elder.";
                return false;
            }

            if (member.ClanRole == ClanRole.Elder)
            {
                error = "Character is already an elder.";
                return false;
            }

            int ageYears = world.CurrentDate.CalculateAgeYears(member.BirthDay);
            if (ageYears < balance.ElderMinAge)
            {
                error = "Character must be at least " + balance.ElderMinAge + " years old to become an elder.";
                return false;
            }

            IReadOnlyList<EntityId> currentElders = GetAliveElders(world, clan.Id);
            if (currentElders.Count >= balance.MaxClanElders)
            {
                error = "Clan elder council is full (max " + balance.MaxClanElders + ").";
                return false;
            }

            ClanRole prevRole = member.ClanRole;
            member.ClanRole = ClanRole.Elder;
            member.ClanLoyalty = ClampInt(member.ClanLoyalty + 12, 0, 100);
            member.AddBiography(world.CurrentDay, "Politics", "获任 " + clan.Name + " 长老。", clan.Id);
            world.AddHistory("ClanElderAppointed", member.Name + " 获任 " + clan.Name + " 长老。", clan.Id, member.Id);

            eventBus?.Publish(new ClanRoleChangedEvent(world.CurrentDay, clan.Id, member.Id, prevRole, ClanRole.Elder));
            return true;
        }

        public static bool DismissElder(
            WorldState world,
            EntityId clanId,
            EntityId memberId,
            IEventBus eventBus,
            out string error)
        {
            error = string.Empty;
            if (world == null)
            {
                error = "World is null.";
                return false;
            }

            if (!world.Clans.TryGetValue(clanId, out ClanRecord clan))
            {
                error = "Clan does not exist.";
                return false;
            }

            if (!world.Characters.TryGetValue(memberId, out CharacterRecord member) || !member.IsAlive || member.ClanId != clan.Id)
            {
                error = "Elder does not exist in target clan.";
                return false;
            }

            if (member.ClanRole != ClanRole.Elder)
            {
                error = "Character is not a clan elder.";
                return false;
            }

            member.ClanRole = ClanRole.Member;
            member.ClanLoyalty = ClampInt(member.ClanLoyalty - 18, 0, 100);
            clan.Stability = ClampInt(clan.Stability - 5, 0, 100);
            member.AddBiography(world.CurrentDay, "Politics", "被解除 " + clan.Name + " 长老之职。", clan.Id);
            world.AddHistory("ClanElderDismissed", member.Name + " 被解除 " + clan.Name + " 长老之职。", clan.Id, member.Id);

            eventBus?.Publish(new ClanRoleChangedEvent(world.CurrentDay, clan.Id, member.Id, ClanRole.Elder, ClanRole.Member));
            return true;
        }

        public static EntityId SelectSuccessorByLaw(
            WorldState world,
            ClanRecord clan,
            EntityId excludeId,
            GlobalBalanceConfig balance)
        {
            if (world == null || clan == null || balance == null) return EntityId.None;

            switch (clan.SuccessionLaw)
            {
                case ClanSuccessionLaw.Meritocracy:
                    return SelectByMeritocracy(world, clan.Id, excludeId, balance);

                case ClanSuccessionLaw.BloodlineSeniority:
                    return SelectByBloodlineSeniority(world, clan.Id, excludeId, balance);

                case ClanSuccessionLaw.DesignatedHeir:
                default:
                    if (clan.HeirCharacterId.IsValid &&
                        clan.HeirCharacterId != excludeId &&
                        world.Characters.TryGetValue(clan.HeirCharacterId, out CharacterRecord heir) &&
                        heir.IsAlive &&
                        heir.ClanId == clan.Id)
                    {
                        return heir.Id;
                    }
                    return SelectBestChildThenMember(world, clan.Id, excludeId, balance);
            }
        }

        public static ClanCouncilVoteReport ConveneElderCouncil(
            WorldState world,
            EntityId clanId,
            EntityId proposerId,
            ClanCouncilProposalType proposalType,
            EntityId targetCharacterId,
            ClanSuccessionLaw proposedLaw,
            GlobalBalanceConfig balance,
            IEventBus eventBus = null)
        {
            if (world == null) throw new ArgumentNullException(nameof(world));
            if (balance == null) throw new ArgumentNullException(nameof(balance));

            ClanRecord clan = world.Clans[clanId];
            SynchronizeClanRoles(world, clan);

            List<CharacterRecord> voters = BuildCouncilVoterPool(world, clan, balance);
            int votesFor = 0;
            int votesAgainst = 0;
            int abstentions = 0;

            for (int i = 0; i < voters.Count; i++)
            {
                CharacterRecord voter = voters[i];
                int weight = voter.ClanRole == ClanRole.Elder ? Math.Max(1, balance.ElderVoteWeight) : 1;
                int vote = EvaluateVoterStance(world, clan, voter, proposalType, targetCharacterId, proposedLaw, balance);

                if (vote > 0) votesFor += weight;
                else if (vote < 0) votesAgainst += weight;
                else abstentions += weight;
            }

            bool passed = votesFor > votesAgainst;
            string summary;

            if (passed)
            {
                switch (proposalType)
                {
                    case ClanCouncilProposalType.ApproveHeir:
                        if (targetCharacterId.IsValid &&
                            targetCharacterId != clan.LeaderCharacterId &&
                            world.Characters.TryGetValue(targetCharacterId, out CharacterRecord newHeir) &&
                            newHeir.IsAlive &&
                            newHeir.ClanId == clan.Id)
                        {
                            clan.HeirCharacterId = newHeir.Id;
                            SynchronizeClanRoles(world, clan);
                            clan.Stability = ClampInt(clan.Stability + 4, 0, 100);
                            summary = "长老会通过决议：正式册立 " + newHeir.Name + " 为继承人。";
                        }
                        else
                        {
                            passed = false;
                            summary = "提案目标无效，长老会未能完成册立。";
                        }
                        break;

                    case ClanCouncilProposalType.ChangeSuccessionLaw:
                        clan.SuccessionLaw = proposedLaw;
                        clan.Stability = ClampInt(clan.Stability - 2, 0, 100);
                        summary = "长老会通过决议：继承法变更为【" + proposedLaw.ToDisplayName() + "】。";
                        break;

                    case ClanCouncilProposalType.DistributeStipend:
                        List<CharacterRecord> aliveMembers = GetAliveClanMembers(world, clan.Id);
                        long totalCost = aliveMembers.Count * StipendPerMember;
                        if (aliveMembers.Count > 0 && clan.Wealth >= totalCost)
                        {
                            clan.Wealth -= totalCost;
                            for (int i = 0; i < aliveMembers.Count; i++)
                            {
                                CharacterRecord m = aliveMembers[i];
                                m.Wealth += StipendPerMember;
                                m.ClanLoyalty = ClampInt(m.ClanLoyalty + balance.AllowanceLoyaltyPer100Wealth, 0, 100);
                            }
                            clan.Stability = ClampInt(clan.Stability + 8, 0, 100);
                            summary = "长老会通过决议：向全族 " + aliveMembers.Count + " 人发放津贴共 " + totalCost + "。";
                        }
                        else
                        {
                            passed = false;
                            summary = "家族资金不足，津贴发放议案搁置。";
                        }
                        break;

                    case ClanCouncilProposalType.CensureLeader:
                        EntityId prevLeaderId = clan.LeaderCharacterId;
                        EntityId successorId = SelectSuccessorByLaw(world, clan, prevLeaderId, balance);
                        if (successorId.IsValid)
                        {
                            TransferClanLeadership(world, clan, successorId, balance, eventBus, isCoup: false);
                            clan.Stability = ClampInt(clan.Stability - 6, 0, 100);
                            string newName = world.Characters[successorId].Name;
                            summary = "长老会弹劾通过：原族长和平退位，由 " + newName + " 继任。";
                        }
                        else
                        {
                            passed = false;
                            summary = "族内无合适继任人选，弹劾议案未能执行。";
                        }
                        break;

                    default:
                        passed = false;
                        summary = "未知提案类型。";
                        break;
                }
            }
            else
            {
                summary = "长老会否决了提案【" + proposalType + "】（赞成 " + votesFor + " / 反对 " + votesAgainst + "）。";
            }

            clan.LastCouncilDay = world.CurrentDay;
            world.AddHistory("ClanCouncil", clan.Name + "：" + summary, clan.Id, proposerId);
            eventBus?.Publish(new ClanCouncilConvenedEvent(world.CurrentDay, clan.Id, proposalType, passed, votesFor, votesAgainst));

            return new ClanCouncilVoteReport
            {
                ClanId = clan.Id,
                ProposalType = proposalType,
                ProposerId = proposerId,
                Passed = passed,
                VotesFor = votesFor,
                VotesAgainst = votesAgainst,
                Abstentions = abstentions,
                Summary = summary
            };
        }

        public static ClanCoupResult TriggerLeadershipChallenge(
            WorldState world,
            EntityId clanId,
            EntityId challengerId,
            GlobalBalanceConfig balance,
            IEventBus eventBus = null)
        {
            if (world == null) throw new ArgumentNullException(nameof(world));
            if (balance == null) throw new ArgumentNullException(nameof(balance));

            ClanRecord clan = world.Clans[clanId];
            EntityId prevLeaderId = clan.LeaderCharacterId;
            CharacterRecord challenger = world.Characters[challengerId];

            double challengerPower = 0.0;
            double loyalistPower = clan.Stability * 1.5;

            List<CharacterRecord> aliveMembers = GetAliveClanMembers(world, clan.Id);
            for (int i = 0; i < aliveMembers.Count; i++)
            {
                CharacterRecord m = aliveMembers[i];
                double pScore = PowerRatingCalculator.Evaluate(m, balance).Score;
                if (m.Id == challengerId)
                {
                    challengerPower += pScore * 1.15;
                }
                else if (m.Id == prevLeaderId)
                {
                    loyalistPower += pScore * 1.15;
                }
                else if (m.ClanFaction == ClanFactionType.Challenger ||
                         (m.ClanFaction == ClanFactionType.Reformist && m.ClanLoyalty < balance.CoupLoyaltyThreshold))
                {
                    challengerPower += pScore * 0.85;
                }
                else if (m.ClanFaction == ClanFactionType.Loyalist ||
                         (m.ClanRole == ClanRole.Elder && m.ClanLoyalty >= 60))
                {
                    loyalistPower += pScore * 0.85;
                }
            }

            bool succeeded = challengerPower > loyalistPower;
            string summary;

            if (succeeded)
            {
                TransferClanLeadership(world, clan, challengerId, balance, eventBus, isCoup: true);
                clan.Stability = 45;
                clan.Reputation = Math.Max(0, clan.Reputation - 10);
                summary = challenger.Name + " 发动挑战成功，取代旧族长执掌 " + clan.Name + "。";
                world.AddHistory("ClanCoup", summary, clan.Id, challengerId);
            }
            else
            {
                challenger.Condition.InjurySeverity = Math.Min(100, challenger.Condition.InjurySeverity + 25);
                challenger.ClanLoyalty = ClampInt(challenger.ClanLoyalty - 15, 0, 100);
                clan.Stability = ClampInt(clan.Stability + 10, 0, 100);
                clan.Reputation += 5;
                challenger.AddBiography(world.CurrentDay, "Politics", "向 " + clan.Name + " 族长发起夺权挑战失败并负伤。", clan.Id);
                summary = challenger.Name + " 挑战失败，" + clan.Name + " 现族长稳固了地位。";
                world.AddHistory("ClanCoupFailed", summary, clan.Id, challengerId);
            }

            clan.LastCouncilDay = world.CurrentDay;
            eventBus?.Publish(new ClanCoupOccurredEvent(world.CurrentDay, clan.Id, challengerId, prevLeaderId, succeeded));

            return new ClanCoupResult
            {
                ClanId = clan.Id,
                ChallengerId = challengerId,
                PreviousLeaderId = prevLeaderId,
                Succeeded = succeeded,
                ChallengerPower = challengerPower,
                LoyalistPower = loyalistPower,
                StabilityAfter = clan.Stability,
                Summary = summary
            };
        }

        public static void ProcessMonthlyClanPolitics(
            WorldState world,
            GameDate date,
            GlobalBalanceConfig balance,
            IEventBus eventBus = null)
        {
            if (world == null || balance == null) return;

            List<EntityId> clanIds = WorldState.SortedKeys(world.Clans);
            for (int c = 0; c < clanIds.Count; c++)
            {
                ClanRecord clan = world.Clans[clanIds[c]];
                SynchronizeClanRoles(world, clan);

                if (!clan.LeaderCharacterId.IsValid ||
                    !world.Characters.TryGetValue(clan.LeaderCharacterId, out CharacterRecord leader) ||
                    !leader.IsAlive)
                {
                    continue;
                }

                double leaderPower = PowerRatingCalculator.Evaluate(leader, balance).Score;
                List<CharacterRecord> aliveMembers = GetAliveClanMembers(world, clan.Id);

                int loyaltySum = 0;
                int nonLeaderCount = 0;
                int challengerCount = 0;
                EntityId topChallengerId = EntityId.None;
                double topChallengerScore = -1.0;

                for (int i = 0; i < aliveMembers.Count; i++)
                {
                    CharacterRecord m = aliveMembers[i];
                    if (m.Id == leader.Id) continue;

                    nonLeaderCount++;
                    int delta = 0;

                    if (clan.Reputation >= 60) delta += 1;
                    else if (clan.Reputation < 15) delta -= 2;

                    if (m.Personality.HasTrait(PersonalityTrait.Loyal) || m.Personality.Loyalty >= 75) delta += 1;
                    if (m.Personality.HasTrait(PersonalityTrait.Ambitious) &&
                        PowerRatingCalculator.Evaluate(m, balance).Score > leaderPower * 0.90)
                    {
                        delta -= 2;
                    }

                    string relKey = RelationshipRecord.BuildPairKey(m.Id, leader.Id, out _, out _);
                    if (world.Relationships.TryGetValue(relKey, out RelationshipRecord rel))
                    {
                        if (rel.Affinity >= 40) delta += 1;
                        else if (rel.Affinity <= -25) delta -= 2;
                    }

                    // 限制单月自然漂移，保持政治演化温和可读
                    if (delta > 3) delta = 3;
                    if (delta < -3) delta = -3;

                    m.ClanLoyalty = ClampInt(m.ClanLoyalty + delta, 0, 100);
                    m.ClanFaction = EvaluateFaction(m, leaderPower, balance);

                    loyaltySum += m.ClanLoyalty;
                    if (m.ClanFaction == ClanFactionType.Challenger)
                    {
                        challengerCount++;
                        int ageYears = date.CalculateAgeYears(m.BirthDay);
                        if (ageYears >= 16 && !world.Index.IsCharacterOnMission(m.Id))
                        {
                            double pScore = PowerRatingCalculator.Evaluate(m, balance).Score;
                            if (pScore > topChallengerScore ||
                                (Math.Abs(pScore - topChallengerScore) < 0.0001 && (!topChallengerId.IsValid || m.Id < topChallengerId)))
                            {
                                topChallengerScore = pScore;
                                topChallengerId = m.Id;
                            }
                        }
                    }
                }

                if (nonLeaderCount > 0)
                {
                    int avgLoyalty = loyaltySum / nonLeaderCount;
                    int targetStability = ClampInt(avgLoyalty + (clan.Reputation / 10) - (challengerCount * 8), 10, 100);
                    if (clan.Stability < targetStability) clan.Stability = Math.Min(targetStability, clan.Stability + 2);
                    else if (clan.Stability > targetStability) clan.Stability = Math.Max(targetStability, clan.Stability - 2);
                }

                bool cooldownReady = clan.LastCouncilDay < 0 || (date.TotalDays - clan.LastCouncilDay) >= CouncilCooldownDaysForAutoCoup;
                if (cooldownReady &&
                    clan.Stability < balance.CoupStabilityThreshold &&
                    topChallengerId.IsValid)
                {
                    DeterministicRng subRng = DeterministicRng.DeriveSubStream(
                        world.Seed, clan.Id, date.TotalDays, MonthlyPoliticsSalt);
                    double coupChance = Math.Min(0.45, (balance.CoupStabilityThreshold - clan.Stability) * 0.015);
                    if (subRng.NextDouble() < coupChance)
                    {
                        TriggerLeadershipChallenge(world, clan.Id, topChallengerId, balance, eventBus);
                    }
                }
            }
        }

        private static void TransferClanLeadership(
            WorldState world,
            ClanRecord clan,
            EntityId newLeaderId,
            GlobalBalanceConfig balance,
            IEventBus eventBus,
            bool isCoup)
        {
            EntityId prevLeaderId = clan.LeaderCharacterId;
            if (prevLeaderId == newLeaderId) return;

            if (prevLeaderId.IsValid && world.Characters.TryGetValue(prevLeaderId, out CharacterRecord prevLeader) && prevLeader.IsAlive)
            {
                int currentElderCount = GetAliveElders(world, clan.Id).Count;
                prevLeader.ClanRole = currentElderCount < balance.MaxClanElders ? ClanRole.Elder : ClanRole.Member;
                prevLeader.ClanFaction = isCoup ? ClanFactionType.Conservative : ClanFactionType.Loyalist;
                prevLeader.ClanLoyalty = isCoup ? 25 : 65;
                prevLeader.AddBiography(world.CurrentDay, "Politics", isCoup ? "在家族政变中失去族长之位。" : "和平让出族长之位。", clan.Id);
            }

            clan.LeaderCharacterId = newLeaderId;
            if (clan.HeirCharacterId == newLeaderId)
            {
                clan.HeirCharacterId = SelectSuccessorByLaw(world, clan, newLeaderId, balance);
            }
            else if (!clan.HeirCharacterId.IsValid ||
                     !world.Characters.TryGetValue(clan.HeirCharacterId, out CharacterRecord curHeir) ||
                     !curHeir.IsAlive ||
                     curHeir.ClanId != clan.Id)
            {
                clan.HeirCharacterId = SelectSuccessorByLaw(world, clan, newLeaderId, balance);
            }

            SynchronizeClanRoles(world, clan);

            CharacterRecord newLeader = world.Characters[newLeaderId];
            newLeader.AddBiography(world.CurrentDay, "Succession", isCoup ? "通过挑战夺得 " + clan.Name + " 族长之位。" : "受长老会推举继任 " + clan.Name + " 族长。", clan.Id);

            // 若玩家当前扮演原族长，则失去本族管理权并退回个人视角
            if (world.PlayerProfile.ControlledCharacterId == prevLeaderId)
            {
                world.PlayerProfile.RevokePermission(clan.Id, PermissionScope.ClanManagement);
                if (world.PlayerProfile.CurrentViewMode == PlayerViewMode.Clan &&
                    world.PlayerProfile.SelectedEntityId == clan.Id)
                {
                    world.PlayerProfile.CurrentViewMode = PlayerViewMode.Personal;
                    world.PlayerProfile.SelectedEntityId = prevLeaderId;
                    eventBus?.Publish(new ViewModeChangedEvent(
                        world.CurrentDay,
                        PlayerViewMode.Clan,
                        PlayerViewMode.Personal,
                        prevLeaderId));
                }
            }

            eventBus?.Publish(new SuccessionOccurredEvent(world.CurrentDay, clan.Id, prevLeaderId, newLeaderId, false));
        }

        private static List<CharacterRecord> BuildCouncilVoterPool(WorldState world, ClanRecord clan, GlobalBalanceConfig balance)
        {
            List<CharacterRecord> voters = new List<CharacterRecord>();
            HashSet<EntityId> added = new HashSet<EntityId>();

            IReadOnlyList<EntityId> elders = GetAliveElders(world, clan.Id);
            for (int i = 0; i < elders.Count; i++)
            {
                voters.Add(world.Characters[elders[i]]);
                added.Add(elders[i]);
            }

            if (clan.HeirCharacterId.IsValid &&
                !added.Contains(clan.HeirCharacterId) &&
                world.Characters.TryGetValue(clan.HeirCharacterId, out CharacterRecord heir) &&
                heir.IsAlive &&
                heir.ClanId == clan.Id)
            {
                voters.Add(heir);
                added.Add(heir.Id);
            }

            // 小家族长老不足 2 人时，补充最多 2 名高战力成年族人参与议事
            if (elders.Count < 2)
            {
                List<CharacterRecord> candidates = new List<CharacterRecord>();
                IReadOnlyList<EntityId> members = world.Index.GetClanMembers(clan.Id);
                for (int i = 0; i < members.Count; i++)
                {
                    EntityId mId = members[i];
                    if (mId == clan.LeaderCharacterId || added.Contains(mId)) continue;
                    if (!world.Characters.TryGetValue(mId, out CharacterRecord m) || !m.IsAlive) continue;
                    if (world.CurrentDate.CalculateAgeYears(m.BirthDay) >= 16)
                    {
                        candidates.Add(m);
                    }
                }

                candidates.Sort((a, b) =>
                {
                    int cmp = PowerRatingCalculator.Evaluate(b, balance).Score
                        .CompareTo(PowerRatingCalculator.Evaluate(a, balance).Score);
                    return cmp != 0 ? cmp : a.Id.CompareTo(b.Id);
                });

                int take = Math.Min(2, candidates.Count);
                for (int i = 0; i < take; i++)
                {
                    voters.Add(candidates[i]);
                }
            }

            return voters;
        }

        private static int EvaluateVoterStance(
            WorldState world,
            ClanRecord clan,
            CharacterRecord voter,
            ClanCouncilProposalType proposalType,
            EntityId targetCharacterId,
            ClanSuccessionLaw proposedLaw,
            GlobalBalanceConfig balance)
        {
            switch (proposalType)
            {
                case ClanCouncilProposalType.DistributeStipend:
                    long requiredWealth = GetAliveClanMembers(world, clan.Id).Count * StipendPerMember;
                    if (clan.Wealth < requiredWealth) return -1;
                    if (voter.ClanFaction == ClanFactionType.Conservative && clan.Wealth < requiredWealth * 2) return -1;
                    return 1;

                case ClanCouncilProposalType.ApproveHeir:
                    if (!targetCharacterId.IsValid || targetCharacterId == clan.LeaderCharacterId) return -1;
                    if (voter.Id == targetCharacterId) return 1;
                    if (voter.ClanFaction == ClanFactionType.Challenger) return -1;
                    if (voter.ClanLoyalty >= 50 || voter.ClanFaction == ClanFactionType.Loyalist) return 1;
                    return -1;

                case ClanCouncilProposalType.ChangeSuccessionLaw:
                    if (voter.ClanFaction == ClanFactionType.Conservative)
                    {
                        return proposedLaw == ClanSuccessionLaw.BloodlineSeniority ? 1 : -1;
                    }
                    if (voter.ClanFaction == ClanFactionType.Reformist)
                    {
                        return proposedLaw == ClanSuccessionLaw.Meritocracy ? 1 : -1;
                    }
                    if (voter.ClanFaction == ClanFactionType.Challenger)
                    {
                        return proposedLaw == ClanSuccessionLaw.Meritocracy ? 1 : -1;
                    }
                    return voter.ClanLoyalty >= 55 ? 1 : -1;

                case ClanCouncilProposalType.CensureLeader:
                    if (voter.ClanFaction == ClanFactionType.Challenger) return 1;
                    if (voter.ClanLoyalty < balance.CoupLoyaltyThreshold) return 1;
                    if (voter.ClanFaction == ClanFactionType.Loyalist || voter.ClanLoyalty >= 60) return -1;
                    return 0;

                default:
                    return 0;
            }
        }

        private static ClanFactionType EvaluateFaction(CharacterRecord member, double leaderPower, GlobalBalanceConfig balance)
        {
            double myPower = PowerRatingCalculator.Evaluate(member, balance).Score;

            if (member.ClanLoyalty < balance.CoupLoyaltyThreshold &&
                (member.Personality.HasTrait(PersonalityTrait.Ambitious) || myPower >= leaderPower * 0.70))
            {
                return ClanFactionType.Challenger;
            }

            if (member.ClanLoyalty >= 70 &&
                (member.Personality.HasTrait(PersonalityTrait.Loyal) || member.ClanRole == ClanRole.Heir))
            {
                return ClanFactionType.Loyalist;
            }

            if (member.ClanRole == ClanRole.Elder || member.Personality.HasTrait(PersonalityTrait.Cautious))
            {
                return ClanFactionType.Conservative;
            }

            if (member.Personality.HasTrait(PersonalityTrait.Ambitious) || member.Personality.HasTrait(PersonalityTrait.Competitive))
            {
                return ClanFactionType.Reformist;
            }

            return member.ClanLoyalty >= 55 ? ClanFactionType.Loyalist : ClanFactionType.Conservative;
        }

        private static List<CharacterRecord> GetAliveClanMembers(WorldState world, EntityId clanId)
        {
            IReadOnlyList<EntityId> ids = world.Index.GetClanMembers(clanId);
            List<CharacterRecord> alive = new List<CharacterRecord>(ids.Count);
            for (int i = 0; i < ids.Count; i++)
            {
                if (world.Characters.TryGetValue(ids[i], out CharacterRecord ch) && ch.IsAlive)
                {
                    alive.Add(ch);
                }
            }
            return alive;
        }

        private static EntityId SelectByMeritocracy(WorldState world, EntityId clanId, EntityId excludeId, GlobalBalanceConfig balance)
        {
            EntityId bestAdult = EntityId.None;
            double bestAdultScore = -1.0;
            EntityId bestAny = EntityId.None;
            double bestAnyScore = -1.0;

            IReadOnlyList<EntityId> members = world.Index.GetClanMembers(clanId);
            for (int i = 0; i < members.Count; i++)
            {
                EntityId mId = members[i];
                if (mId == excludeId) continue;
                if (!world.Characters.TryGetValue(mId, out CharacterRecord m) || !m.IsAlive) continue;

                double score = PowerRatingCalculator.Evaluate(m, balance).Score;
                if (score > bestAnyScore || (Math.Abs(score - bestAnyScore) < 0.0001 && (!bestAny.IsValid || m.Id < bestAny)))
                {
                    bestAnyScore = score;
                    bestAny = m.Id;
                }

                if (world.CurrentDate.CalculateAgeYears(m.BirthDay) >= 16)
                {
                    if (score > bestAdultScore || (Math.Abs(score - bestAdultScore) < 0.0001 && (!bestAdult.IsValid || m.Id < bestAdult)))
                    {
                        bestAdultScore = score;
                        bestAdult = m.Id;
                    }
                }
            }

            return bestAdult.IsValid ? bestAdult : bestAny;
        }

        private static EntityId SelectByBloodlineSeniority(WorldState world, EntityId clanId, EntityId excludeId, GlobalBalanceConfig balance)
        {
            EntityId best = EntityId.None;
            double bestScore = -1.0;

            IReadOnlyList<EntityId> members = world.Index.GetClanMembers(clanId);
            for (int i = 0; i < members.Count; i++)
            {
                EntityId mId = members[i];
                if (mId == excludeId) continue;
                if (!world.Characters.TryGetValue(mId, out CharacterRecord m) || !m.IsAlive) continue;

                double score = 0.0;
                if (excludeId.IsValid && (m.FatherId == excludeId || m.MotherId == excludeId))
                {
                    score += 1000.0;
                }

                if (m.Bloodline != null && !BloodlineSystem.IsCommon(m.Bloodline.BloodlineId))
                {
                    score += m.Bloodline.Purity * 5.0;
                    if (m.Bloodline.IsAwakened) score += 150.0;
                }

                score += world.CurrentDate.CalculateAgeYears(m.BirthDay);

                if (score > bestScore || (Math.Abs(score - bestScore) < 0.0001 && (!best.IsValid || m.Id < best)))
                {
                    bestScore = score;
                    best = m.Id;
                }
            }

            return best;
        }

        private static EntityId SelectBestChildThenMember(WorldState world, EntityId clanId, EntityId excludeId, GlobalBalanceConfig balance)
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
            return SelectByMeritocracy(world, clanId, excludeId, balance);
        }

        private static int ClampInt(int value, int min, int max)
        {
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }
    }
}
