using System;
using System.Collections.Generic;
using Nindoryu.Core.Common;
using Nindoryu.Core.EventBus;
using Nindoryu.Core.GameTime;
using Nindoryu.Domain.Characters;
using Nindoryu.Domain.Configs;
using Nindoryu.Domain.World;

namespace Nindoryu.Domain.Villages
{
    /// <summary>
    /// 忍村五部门与月度财政引擎：部门任免升级、税率调控、月度收支账本、科研设施加成与薪资结算。
    /// 全整数财政计算杜绝跨平台浮点漂移，按 EntityId 升序遍历保障严格确定性。
    /// </summary>
    public static class VillageEconomySystem
    {
        public static int ComputeDepartmentEfficiencyPercent(WorldState world, VillageDepartmentState dept)
        {
            if (dept == null) return 80;
            int levelBonus = Math.Max(0, dept.Level - 1) * 10;

            if (world == null ||
                !dept.HeadCharacterId.IsValid ||
                !world.Characters.TryGetValue(dept.HeadCharacterId, out CharacterRecord head) ||
                !head.IsAlive)
            {
                return ClampInt(80 + levelBonus, 80, 180);
            }

            CoreAttributes a = head.Attributes;
            int coreAttr;
            switch (dept.DepartmentType)
            {
                case VillageDepartmentType.Administration:
                    coreAttr = (a.Mind + a.Perception) / 2;
                    break;
                case VillageDepartmentType.Military:
                    coreAttr = (a.Body + a.Agility) / 2;
                    break;
                case VillageDepartmentType.Economy:
                    coreAttr = (a.Mind + a.ChakraControl) / 2;
                    break;
                case VillageDepartmentType.Research:
                    coreAttr = (a.Mind + a.ChakraControl) / 2;
                    break;
                case VillageDepartmentType.Intelligence:
                    coreAttr = (a.Perception + a.Agility) / 2;
                    break;
                default:
                    coreAttr = 20;
                    break;
            }

            return ClampInt(80 + coreAttr + levelBonus, 80, 180);
        }

        public static bool AppointDepartmentHead(
            WorldState world,
            EntityId villageId,
            VillageDepartmentType deptType,
            EntityId characterId,
            IEventBus eventBus,
            out string error)
        {
            error = string.Empty;
            if (world == null)
            {
                error = "World is null.";
                return false;
            }

            if (!world.Villages.TryGetValue(villageId, out VillageRecord village))
            {
                error = "Village does not exist.";
                return false;
            }

            village.EnsureDepartments();
            VillageDepartmentState dept = village.GetDepartment(deptType);
            EntityId prevHeadId = dept.HeadCharacterId;

            if (characterId.IsValid)
            {
                if (!world.Characters.TryGetValue(characterId, out CharacterRecord head) || !head.IsAlive)
                {
                    error = "Character does not exist or is deceased.";
                    return false;
                }

                if (head.VillageId != village.Id)
                {
                    error = "Character must belong to the village to lead a department.";
                    return false;
                }

                // 避免同一角色兼任本村多个部门部长
                for (int i = 0; i < village.Departments.Count; i++)
                {
                    VillageDepartmentState other = village.Departments[i];
                    if (other.DepartmentType != deptType && other.HeadCharacterId == characterId)
                    {
                        other.HeadCharacterId = EntityId.None;
                        other.EfficiencyPercent = ComputeDepartmentEfficiencyPercent(world, other);
                    }
                }

                dept.HeadCharacterId = characterId;
                dept.EfficiencyPercent = ComputeDepartmentEfficiencyPercent(world, dept);
                head.AddBiography(world.CurrentDay, "Office", "出任 " + village.Name + " " + deptType.ToDisplayName() + " 部长。", village.Id);
                world.AddHistory("VillageAppointment", head.Name + " 出任 " + village.Name + " " + deptType.ToDisplayName() + " 部长。", village.Id, head.Id);
            }
            else
            {
                dept.HeadCharacterId = EntityId.None;
                dept.EfficiencyPercent = ComputeDepartmentEfficiencyPercent(world, dept);
            }

            eventBus?.Publish(new VillageDepartmentHeadChangedEvent(world.CurrentDay, village.Id, deptType, prevHeadId, dept.HeadCharacterId));
            return true;
        }

        public static bool SetVillageTaxRate(
            WorldState world,
            EntityId villageId,
            int newTaxRatePermille,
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

            if (!world.Villages.TryGetValue(villageId, out VillageRecord village))
            {
                error = "Village does not exist.";
                return false;
            }

            if (newTaxRatePermille < balance.MinTaxRatePermille || newTaxRatePermille > balance.MaxTaxRatePermille)
            {
                error = "Tax rate must be in [" + balance.MinTaxRatePermille + ", " + balance.MaxTaxRatePermille + "] permille.";
                return false;
            }

            int prev = village.TaxRatePermille;
            village.TaxRatePermille = newTaxRatePermille;
            world.AddHistory(
                "VillagePolicy",
                village.Name + " 将税率由 " + prev + "‰ 调整为 " + newTaxRatePermille + "‰。",
                village.Id,
                EntityId.None);
            eventBus?.Publish(new VillagePolicyChangedEvent(world.CurrentDay, village.Id, prev, newTaxRatePermille));
            return true;
        }

        public static bool UpgradeDepartment(
            WorldState world,
            EntityId villageId,
            VillageDepartmentType deptType,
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

            if (!world.Villages.TryGetValue(villageId, out VillageRecord village))
            {
                error = "Village does not exist.";
                return false;
            }

            village.EnsureDepartments();
            VillageDepartmentState dept = village.GetDepartment(deptType);
            if (dept.Level >= balance.MaxDepartmentLevel)
            {
                error = deptType.ToDisplayName() + " is already at max level (" + balance.MaxDepartmentLevel + ").";
                return false;
            }

            long cost = balance.DepartmentUpgradeBaseCost * dept.Level;
            if (village.Treasury < cost)
            {
                error = "Insufficient village treasury (need " + cost + ", have " + village.Treasury + ").";
                return false;
            }

            village.Treasury -= cost;
            dept.Level++;
            dept.EfficiencyPercent = ComputeDepartmentEfficiencyPercent(world, dept);
            world.AddHistory(
                "VillageUpgrade",
                village.Name + " 耗资 " + cost + " 将" + deptType.ToDisplayName() + "升至 Lv." + dept.Level + "。",
                village.Id,
                EntityId.None);
            eventBus?.Publish(new VillageDepartmentUpgradedEvent(world.CurrentDay, village.Id, deptType, dept.Level, cost));
            return true;
        }

        public static double GetVillageFacilityTrainingBonus(
            WorldState world,
            EntityId villageId,
            GlobalBalanceConfig balance)
        {
            if (world == null || balance == null || !villageId.IsValid) return 0.0;
            if (!world.Villages.TryGetValue(villageId, out VillageRecord village)) return 0.0;
            if (village.Departments == null || village.Departments.Count == 0) return 0.0;

            for (int i = 0; i < village.Departments.Count; i++)
            {
                if (village.Departments[i].DepartmentType == VillageDepartmentType.Research)
                {
                    int extraLevels = Math.Max(0, village.Departments[i].Level - 1);
                    return extraLevels * balance.FacilityBonusPerLevel;
                }
            }

            return 0.0;
        }

        public static long CalculateMonthlySalary(NinjaRank rank, long baseSalary)
        {
            switch (rank)
            {
                case NinjaRank.Genin: return baseSalary;
                case NinjaRank.Chunin: return baseSalary * 2;
                case NinjaRank.SpecialJonin: return baseSalary * 3;
                case NinjaRank.Jonin: return baseSalary * 4;
                case NinjaRank.Kage: return baseSalary * 6;
                default: return 0;
            }
        }

        public static void ClearCharacterFromDepartmentHeads(WorldState world, EntityId characterId)
        {
            if (world == null || !characterId.IsValid) return;
            List<EntityId> villageIds = WorldState.SortedKeys(world.Villages);
            for (int v = 0; v < villageIds.Count; v++)
            {
                VillageRecord village = world.Villages[villageIds[v]];
                if (village.Departments == null) continue;
                for (int d = 0; d < village.Departments.Count; d++)
                {
                    VillageDepartmentState dept = village.Departments[d];
                    if (dept.HeadCharacterId == characterId)
                    {
                        dept.HeadCharacterId = EntityId.None;
                        dept.EfficiencyPercent = ComputeDepartmentEfficiencyPercent(world, dept);
                    }
                }
            }
        }

        public static void ProcessMonthlyVillageEconomy(
            WorldState world,
            GameDate date,
            GlobalBalanceConfig balance,
            IEventBus eventBus = null)
        {
            if (world == null || balance == null) return;

            List<EntityId> regionIds = WorldState.SortedKeys(world.Regions);
            List<EntityId> villageIds = WorldState.SortedKeys(world.Villages);

            for (int v = 0; v < villageIds.Count; v++)
            {
                VillageRecord village = world.Villages[villageIds[v]];
                village.EnsureDepartments();

                // 清理失效部长并刷新 5 部门效率
                for (int d = 0; d < village.Departments.Count; d++)
                {
                    VillageDepartmentState dept = village.Departments[d];
                    if (dept.HeadCharacterId.IsValid &&
                        (!world.Characters.TryGetValue(dept.HeadCharacterId, out CharacterRecord head) ||
                         !head.IsAlive ||
                         head.VillageId != village.Id))
                    {
                        dept.HeadCharacterId = EntityId.None;
                    }
                    dept.EfficiencyPercent = ComputeDepartmentEfficiencyPercent(world, dept);
                }

                // 1) 辖区税收与税率治安反馈
                long taxIncome = 0;
                RegionRecord lowestSecurityRegion = null;
                for (int r = 0; r < regionIds.Count; r++)
                {
                    RegionRecord region = world.Regions[regionIds[r]];
                    if (region.OwnerVillageId != village.Id) continue;

                    long tax = (region.CivilianPopulation * village.TaxRatePermille * Math.Max(20, region.Security)) / 20000L;
                    taxIncome += tax;

                    if (village.TaxRatePermille > balance.HighTaxSecurityPenaltyThreshold)
                    {
                        region.Security = ClampInt(region.Security - 2, 0, 100);
                    }
                    else if (village.TaxRatePermille <= 80)
                    {
                        region.Security = ClampInt(region.Security + 1, 0, 100);
                    }

                    if (lowestSecurityRegion == null || region.Security < lowestSecurityRegion.Security)
                    {
                        lowestSecurityRegion = region;
                    }
                }

                // 2) 经济部贸易收入
                VillageDepartmentState econDept = village.GetDepartment(VillageDepartmentType.Economy);
                long tradeIncome = (econDept.Level * balance.BaseTradeIncomePerLevel * econDept.EfficiencyPercent) / 100L;

                village.Treasury += taxIncome + tradeIncome;

                // 3) 部门维护费
                long totalUpkeep = 0;
                for (int d = 0; d < village.Departments.Count; d++)
                {
                    totalUpkeep += village.Departments[d].Level * balance.BaseDepartmentUpkeepPerLevel;
                }

                long paidUpkeep = Math.Min(village.Treasury, totalUpkeep);
                village.Treasury -= paidUpkeep;
                bool underfunded = paidUpkeep < totalUpkeep;

                // 4) 五部门月度职能产出
                VillageDepartmentState adminDept = village.GetDepartment(VillageDepartmentType.Administration);
                if (!underfunded && village.Security < 65 + (adminDept.Level * 5))
                {
                    int boost = adminDept.EfficiencyPercent >= 120 ? 2 : 1;
                    village.Security = ClampInt(village.Security + boost, 0, 100);
                }

                VillageDepartmentState milDept = village.GetDepartment(VillageDepartmentType.Military);
                if (!underfunded && lowestSecurityRegion != null && lowestSecurityRegion.Security < 70 + (milDept.Level * 5))
                {
                    lowestSecurityRegion.Security = ClampInt(lowestSecurityRegion.Security + 1, 0, 100);
                }

                econDept.Progress += underfunded ? tradeIncome / 2 : tradeIncome;

                VillageDepartmentState resDept = village.GetDepartment(VillageDepartmentType.Research);
                long resGain = (resDept.Level * 20L * resDept.EfficiencyPercent) / 100L;
                if (underfunded) resGain /= 2;
                resDept.Progress += resGain;
                village.ResearchPoints += resGain;

                VillageDepartmentState intelDept = village.GetDepartment(VillageDepartmentType.Intelligence);
                long intelGain = (intelDept.Level * 20L * intelDept.EfficiencyPercent) / 100L;
                if (underfunded) intelGain /= 2;
                intelDept.Progress += intelGain;
                village.IntelligencePoints += intelGain;

                // 5) 在册忍者月度薪资发放（足额扣村库入私囊；欠薪降士气）
                long salaryExpense = 0;
                int unpaidCount = 0;
                IReadOnlyList<EntityId> residents = world.Index.GetVillageResidents(village.Id);
                for (int i = 0; i < residents.Count; i++)
                {
                    CharacterRecord resident = world.Characters[residents[i]];
                    if (!resident.IsAlive || resident.SocialRole != SocialIdentity.Ninja)
                    {
                        continue;
                    }

                    long salary = CalculateMonthlySalary(resident.NinjaRank, balance.BaseMonthlyNinjaSalary);
                    if (salary <= 0) continue;

                    if (village.Treasury >= salary)
                    {
                        village.Treasury -= salary;
                        resident.Wealth += salary;
                        salaryExpense += salary;
                    }
                    else
                    {
                        unpaidCount++;
                        resident.Condition.Morale = Math.Max(0, resident.Condition.Morale - 5);
                    }
                }

                // 6) 记录严格守恒月度收支账本
                long netBalance = (taxIncome + tradeIncome) - (salaryExpense + paidUpkeep);
                VillageLedgerEntry entry = new VillageLedgerEntry
                {
                    RecordedDay = date.TotalDays,
                    Year = date.Year,
                    Month = date.Month,
                    TaxIncome = taxIncome,
                    TradeIncome = tradeIncome,
                    SalaryExpense = salaryExpense,
                    DepartmentUpkeepExpense = paidUpkeep,
                    NetBalance = netBalance,
                    EndingTreasury = village.Treasury,
                    UnpaidSalariesCount = unpaidCount
                };
                village.AddLedgerEntry(entry);

                eventBus?.Publish(new VillageMonthlyLedgerRecordedEvent(
                    date.TotalDays, village.Id, netBalance, village.Treasury, unpaidCount));
            }
        }

        private static int ClampInt(int value, int min, int max)
        {
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }
    }
}
