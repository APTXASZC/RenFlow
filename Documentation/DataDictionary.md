# 《忍道流》核心数据字典（Data Dictionary）

> 所有核心数据模型均遵循“纯 C#、显式强类型 ID、单一事实来源、可确定性序列化”原则。

## 1. 基础值类型（`Nindoryu.Core`）

### 1.1 `EntityId`
- 强类型实体标识符（`readonly struct`），格式为 `{KindPrefix}_{SequenceNumber:D6}`（如 `CHR_000001`、`CLN_000001`、`VLG_000001`、`REG_000001`、`EVT_000001`）。
- 由确定性 `IdGenerator` 按类型单调分配，持久化保存各类型当前计数器，杜绝 `Guid.NewGuid()` 带来的非确定性。

### 1.2 `EntityKind`
| 枚举值 | 前缀 | 说明 |
| ------ | ---- | ---- |
| `World` | `WLD` | 世界实例 |
| `Country` | `CTY` | 国家 |
| `Region` | `REG` | 地图区域 |
| `Village` | `VLG` | 忍村 |
| `Clan` | `CLN` | 忍族 |
| `Character` | `CHR` | 人物角色 |
| `SkillInstance` | `SKI` | 动态衍生忍术（研究/自创） |
| `Mission` | `MSN` | 任务实例 |
| `Battle` | `BTL` | 战斗实例 |
| `HistoryEvent` | `HST` | 历史/传记记录 |

### 1.3 `GameDate`
- 以 `TotalDays`（`long`，从 `0` 开始）为单一事实来源。
- 派生属性（固定 30 日/月、12 月/年、360 日/年）：
  - `Year = (int)(TotalDays / 360) + 1`
  - `Month = (int)((TotalDays % 360) / 30) + 1`
  - `Day = (int)(TotalDays % 30) + 1`
  - `IsMonthStart => Day == 1`
  - `IsYearStart => Month == 1 && Day == 1`

## 2. 世界与组织模型（`Nindoryu.Domain`）

### 2.1 `WorldState`
| 字段 | 类型 | 说明 |
| ---- | ---- | ---- |
| `WorldId` | `EntityId` | 世界唯一 ID |
| `WorldName` | `string` | 世界名称 |
| `Seed` | `int` | 初始生成种子 |
| `CurrentDay` | `long` | 当前累计天数 |
| `IdCounters` | `Dictionary<EntityKind, long>` | 各类实体 ID 分配计数器 |
| `RngState` | `RngStateSnapshot` | 主随机流状态快照 |
| `Countries` | `Dictionary<EntityId, CountryRecord>` | 国家表（M4 扩充） |
| `Regions` | `Dictionary<EntityId, RegionRecord>` | 区域表 |
| `Villages` | `Dictionary<EntityId, VillageRecord>` | 忍村表 |
| `Clans` | `Dictionary<EntityId, ClanRecord>` | 忍族表 |
| `Characters` | `Dictionary<EntityId, CharacterRecord>` | 人物表（按 `SimulationTier` 分级） |
| `HistoryLog` | `List<HistoryRecord>` | 世界重大历史记录 |

> **注意**：`ClanRecord` 与 `VillageRecord` **不持久化** `MemberIds` / `ResidentIds` 冗余列表；成员查询统一走 `WorldIndex.GetClanMembers(clanId)`、`WorldIndex.GetVillageResidents(villageId)`。

### 2.2 `CharacterRecord`（M0 骨架 → M1 完整填充）
| 字段 | 类型 | 说明 |
| ---- | ---- | ---- |
| `Id` | `EntityId` | 唯一角色 ID |
| `Name` | `string` | 姓名 |
| `BirthDay` | `long` | 出生日（`AgeYears = (CurrentDay - BirthDay) / 360` 动态派生） |
| `IsAlive` | `bool` | 是否存活 |
| `SimulationTier` | `SimulationTier` | `Tier1Full` / `Tier2Light` |
| `SocialRole` | `SocialIdentity` | 社会身份（平民/忍者/商人/贵族等） |
| `NinjaRank` | `NinjaRank` | 忍者职级（学员/下忍/中忍/特别上忍/上忍/影级等） |
| `ClanId` | `EntityId` | 所属忍族（可空 `EntityId.None`） |
| `VillageId` | `EntityId` | 所属忍村（可空 `EntityId.None`） |
| `RegionId` | `EntityId` | 当前所在区域 |
| `Attributes` | `CoreAttributes` | 6 维精简基础属性（体魄/敏捷/精神/感知/查克拉量/查克拉控制） |
| `Talents` | `CharacterTalents` | 6 维成长潜力（`1~100` 整数，对应 `TalentGrade` 十级展示评级） |
| `ChakraAffinities` | `ChakraAffinities` | 原创五属性亲和度（`0..100`）与主属性 `PrimaryElement` |
| `LearnedSkills` | `List<CharacterSkillState>` | 已习得技能动态状态（`SkillId`、`Level`、`Proficiency`），与静态配置分离 |
| `Condition` | `CharacterCondition` | 运行时身心状态（`Fatigue`、`InjurySeverity`、`Morale`、派生 `InjuryLevel`） |
| `AttributeProgress` | `AttributeProgress` | 6 维基础属性各自的修炼累计进度桶 |
| `TrainingQueue` | `List<TrainingTask>` | 修炼队列（类型、强度、剩余天数、导师 ID、目标技能 ID，上限由配置决定） |
| `CombatExperience` | `int` | 实战经验积累，参与 `PowerRank` 综合评估 |
| `Wealth` | `long` | 个人资产（整数防浮点漂移） |
| `TrainingProgress` | `long` | 当前修炼累计进度 |

### 2.3 忍术、查克拉与战斗运行时模型（`Nindoryu.Domain.NinjaArts`）
| 类型 | 关键字段 | 说明 |
| ---- | -------- | ---- |
| `ChakraElement` | `None` / `Flame(炎)` / `Gale(岚)` / `Thunder(霆)` / `Earth(岩)` / `Tide(潮)` | 五属性循环相克及地形/状态联动规则（`ElementRules`） |
| `SkillConfig` / `SkillCatalog` | `SkillId`、`SkillType`、`Element`、`Rank`、`ChakraCost`、`Cooldown`、`MinRange`/`MaxRange`、`AreaShape`、`Effects` | 纯 C# 只读技能配置，从 `skills_base.json` 加载并校验 |
| `SkillEffectConfig` | `Damage` / `Heal` / `Shield` / `ApplyStatus` / `DispelDebuffs` / `Knockback` / `ChangeTerrain` | 数据驱动的模块化技能效果定义 |
| `ActiveStatusEffect` | `Burn` / `Paralyze` / `Wet` / `Stealth` / `Substitution` / `AttackUp` / `DefenseUp` / `SpeedDown` | 战斗单位身上的持续状态效果 |
| `CombatActorState` | `CurrentHp`、`CurrentChakra`、`CurrentShield`、`ActiveStatuses`、冷却表 | 由 `CharacterRecord` 初始化的战斗运行时单位状态 |
| `SkillExecutionPipeline` | `Execute(request, balance, rng)` | 统一结算消耗、冷却、隐匿奇袭、替身拦截、伤害、治疗、护盾、状态、净化、击退与地形变更钩子 |

### 2.4 SRPG 战棋引擎模型（`Nindoryu.Domain.Battle`）
| 类型 | 关键字段 | 说明 |
| ---- | -------- | ---- |
| `TerrainConfig` / `TerrainCatalog` | `Terrain`、`IsWalkable`、`MoveCost`、`DefaultElevation`、`BlocksLineOfSight`、`DefenseBonus`、`EvasionBonus`、`CanIgnite` | 从 `terrains.json` 加载的 10 种地形静态配置目录 |
| `GridCoord` / `BattleGrid` | `Width`/`Height`（4..30）、`BattleCell`（地形/高度/障碍/燃烧回合/占位） | 纯 C# 网格地图，支持高差视线遮挡（LOS）与确定性哈希 |
| `GridPathfinder` | `ComputeReachable`（Dijkstra）、`FindPath`（A*） | 支持地形消耗、最大攀爬高差、友军穿行与障碍/敌军阻挡 |
| `SkillAreaCalculator` | `GetCastableTargetTiles`、`GetAffectedCells` | 覆盖 `Single`/`Self`/`Line`/`Cross`/`Circle`/`Cone` |
| `BattleUnit` / `BattleEngine` | `ChargeTime`、回合行动标记、`MoveActiveUnit`、`UseSkill`、`EndTurn`、`GetTurnOrderPreview` | 整数 CT 行动条、高地/掩体修正、击退碰撞、地形改造与胜负结算 |
| `TacticalPosture` / `BattleAiPlan` | `Aggressive` / `Balanced` / `Defensive` / `ProtectWounded` / `Retreat`；自由技、移动格、主技能与目标格 | 三层确定性战术 AI（`BattleAiController`）输出 |
| `AutoBattleSummary` / `BattleBenchmarkReport` | 胜负、回合数、存活数、哈希；千场压测胜率/平局率/五属性胜率统计 | `BattleAiController.RunBattleToCompletion` 与 `BattleBenchmarkService` 输出 |

### 2.5 动态任务与双模式结算模型（`Nindoryu.Domain.Missions`）
| 类型 | 关键字段 | 说明 |
| ---- | -------- | ---- |
| `MissionTemplateConfig` / `MissionCatalog` | `TemplateId`、`Type`、`Rank(D..S)`、小队人数、耗时、是否战斗、敌方规模/属性、赏金/声望/经验/疲劳 | 从 `missions.json` 加载的 8 个任务模板 |
| `MissionRecord` | `Status`（`Available`/`InProgress`/`PendingBattle`/`Completed`/`Failed`/`Expired`）、`ResolutionMode`（`AutoResolve`/`ManualBattle`）、`AssignedClanId`、`AssignedCharacterIds`、`BattleSeed` | 持久化任务实例；运行期忙碌锁由 `WorldIndex._activeCharacterMission` 维护 |
| `DispatchMissionCommand` / `SettleManualMissionBattleCommand` | 任务派遣与手动战棋结算命令 | 个人模式限单人自控，忍族模式支持小队编成与权限校验 |

### 2.6 性格、关系、传记与事件链模型
| 类型 | 关键字段 | 说明 |
| ---- | -------- | ---- |
| `PersonalityProfile` / `NpcUtilityAi` | 8 种性格特质 + 4 项倾向轴（勇敢/野心/忠诚/社交） | 驱动空闲 Tier 1 NPC 在休养/修炼/接任务/社交间进行效用评分决策 |
| `RelationshipRecord` | `PairKey`（规范序 `SmallId\|LargeId`）、`Kind`（熟人/挚友/劲敌/仇敌/师徒/亲族/配偶）、`Affinity`（`-100..+100`） | **单一事实来源**：仅存于 `WorldState.Relationships`，反向查询走 `WorldIndex.GetCharacterRelationships` / `GetAliveSpouse` |
| `BiographyEntry` | `OccurredDay`、`Category`、`Summary`、`RelatedEntityId` | 角色结构化人生传记（保留最新 60 条防膨胀） |
| `WorldEventCatalog` / `ActiveWorldEventRecord` / `ScheduledWorldEvent` | 从 `events.json` 加载的模板与运行期事件/延迟事件链 | `ResolveWorldEventCommand` 执行真实世界状态变更并预约后续事件 |

### 2.7 血统遗传与家族谱系传代模型（M3-01）
| 类型 | 关键字段 | 说明 |
| ---- | -------- | ---- |
| `BloodlineTier` / `BloodlineConfig` / `BloodlineCatalog` | `Common` / `Superior` / `Special` / `Legacy`、`InheritChance`、`ManifestChance`、`AtavismChance`、`DecayPerGeneration`、`AwakeningMinAge`、`AwakeningMinCombatExp`、天赋与战斗属性加成 | 从 `bloodlines.json` 加载的 5 个原创血统只读目录（强制包含凡脉 `bl_common`） |
| `CharacterBloodlineState` | `BloodlineId`、`RecessiveBloodlineId`、`Purity(0..100)`、`IsAwakened`、`AwakeningPotential` | 单显性主血统 + 可选隐性基因（支持隔代遗传），严禁叠加父母双血统 |
| `CharacterRecord` 谱系扩展 | `FatherId`、`MotherId`、`DeathDay`、`CauseOfDeath`、`Generation`、`Bloodline` | 单一事实来源：子女与配偶反向查询统一走 `WorldIndex.GetChildren` / `GetAliveSpouse` |
| `ClanRecord` 扩展 | `FounderBloodlineId` | 忍族创族血统标识 |
| `ArrangeMarriageCommand` / `DesignateClanHeirCommand` | 联姻与指定继承人受控命令 | 校验适婚年龄、非近亲、无在世配偶及管理权限 |

### 2.8 忍族派系、长老会与继承法模型（M3-02）
| 类型 | 关键字段 | 说明 |
| ---- | -------- | ---- |
| `ClanRole` / `ClanFactionType` / `ClanSuccessionLaw` | `Member`/`Elder`/`Heir`/`Leader`；保皇/保守/改革/夺权；指定继承/实力推举/血统嫡系 | **单一事实来源**：长老与派系统一持久化于 `CharacterRecord`，不冗余保存 `ElderIds` |
| `ClanRecord` 政治扩展 | `SuccessionLaw`、`Stability(0..100)`、`LastCouncilDay` | 驱动继承择优、月度政治稳态与政变冷却 |
| `CharacterRecord` 政治扩展 | `ClanRole`、`ClanFaction`、`ClanLoyalty(0..100)` | 参与长老会投票权重、派系演化与挑战实力结算 |
| `ClanCouncilProposalType` | `ApproveHeir` / `ChangeSuccessionLaw` / `DistributeStipend` / `CensureLeader` | 长老会四大表决动议（由 `ClanPoliticsSystem.ConveneElderCouncil` 确定性计票执行） |
| `AppointClanElderCommand` / `DismissClanElderCommand` / `ChangeSuccessionLawCommand` / `ConveneClanCouncilCommand` | 忍族政治受控命令 | 弹劾族长动议允许本族长老凭 `PersonalControl` 发起，其余需 `ClanManagement` |

### 2.9 忍村五部门与经济收支账本模型（M3-03）
| 类型 | 关键字段 | 说明 |
| ---- | -------- | ---- |
| `VillageDepartmentType` / `VillageDepartmentState` | `Administration`/`Military`/`Economy`/`Research`/`Intelligence`；`HeadCharacterId`、`Level`、`EfficiencyPercent(80..180)`、`Progress` | 部门效率与财政全采用整数计算，杜绝浮点漂移；科研部等级驱动全村修炼设施加成 |
| `VillageLedgerEntry` | `TaxIncome`、`TradeIncome`、`SalaryExpense`、`DepartmentUpkeepExpense`、`NetBalance`、`EndingTreasury`、`UnpaidSalariesCount` | 严格守恒月度账本（保留最新 24 个月） |
| `VillageRecord` 扩展 | `TaxRatePermille`、`ResearchPoints`、`IntelligencePoints`、`Departments`、`MonthlyLedger` | 角色死亡/迁离时自动清空部长占位并由 `WorldIndex.ValidateIntegrity` 校验 |
| `AppointDepartmentHeadCommand` / `SetVillageTaxRateCommand` / `UpgradeVillageDepartmentCommand` | 忍村治理受控命令 | 按部门与职能细分校验 `VillageAdministration`/`VillageEconomy`/`VillageMilitary` 或 `VillageFull` |

### 2.10 多视角切换与 NPC 委任托管模型（M3-04）
| 类型 | 关键字段 | 说明 |
| ---- | -------- | ---- |
| `DelegationSystem` | `DelegatePermission`、`ReclaimDelegatedPermission`、`ClearDeadDelegate`、`SwitchControlledCharacter`、`ProcessMonthlyDelegatedGovernance` | 复用 `PlayerProfile.Permissions` 中的 `IsDelegatedToNpc`/`DelegateCharacterId`（单一事实来源）；受托人按性格驱动族务/村务托管，辞世时自动回收 |
| `DelegatePermissionCommand` / `ReclaimDelegatedPermissionCommand` / `SwitchControlledCharacterCommand` | 权限委任、收回与主控切换命令 | 仅限受控忍族成员/在世子女/继承人间切换主控；严禁委任 `PersonalControl` 或代管玩家主控角色队列 |

### 2.11 国家实体、大地图区域拓扑与路网模型（M4-01）
| 类型 | 关键字段 | 说明 |
| ---- | -------- | ---- |
| `CountryRecord` | `Id`、`Name`、`CapitalRegionId`、`PrimaryVillageId`、`Treasury`、`Prosperity`、`MilitaryPower` | 国家顶层政治单位（存于 `WorldState.Countries`） |
| `RegionRecord` 大地图扩展 | `CountryId`、`MapX`/`MapY`、`Climate`、`PrimaryResource`、`ResourceRichness`、`StrategicValue`、`TrafficQuality` | 坐标 `[40..960]` 与纬度气候/资源、战略与交通指标 |
| `RegionLinkRecord` | `PairKey(SmallId\|LargeId)`、`RegionAId`、`RegionBId`、`Distance`、`RoadTier`、`IsSeaRoute` | **单一事实来源**：仅于 `WorldState.RegionLinks` 存储一份无向邻接边 |
| `WorldMapTopology` | `BuildConnectedTopology`、`ComputeEdgeTravelCost`、`FindShortestRoute`、`IsGraphConnected`、`GetBorderRegions`、`GetNeighborCountryIds` | Voronoi 疆域划分、BFS 单连通桥接、官道/驿道升级与确定性整数 Dijkstra 寻路 |

### 2.12 外交关系矩阵与战争系统模型（M4-02）
| 类型 | 关键字段 | 说明 |
| ---- | -------- | ---- |
| `DiplomaticStance` / `DiplomaticRelationRecord` | `PairKey(SmallVillageId\|LargeVillageId)`、`Neutral`/`Friendly`/`Allied`/`Rival`/`AtWar`/`Truce`、`RelationScore(-100..+100)`、`TruceUntilDay` | **单一事实来源**：仅于 `WorldState.Diplomacy` 存储一份 |
| `WarRecord` | `Id(WAR_xxxxxx)`、`AttackerVillageId`/`DefenderVillageId`、`WarScore(-100..+100)`、`AttackerExhaustion`/`DefenderExhaustion`、占领计数 | 全整数战分与厌战度，支持决定性胜利/厌战自动媾和与守恒赔款 |
| `ImproveVillageRelationCommand` / `FormVillageAllianceCommand` / `DeclareVillageWarCommand` / `MakeVillagePeaceCommand` | 外交与战争受控命令 | 细分校验 `VillageAdministration` 与 `VillageMilitary`（或 `VillageFull`）权限 |

### 2.13 三级 LOD 模拟与 20 年真实历史推演模型（M4-03）
| 类型 | 关键字段 | 说明 |
| ---- | -------- | ---- |
| `SimulationTier` | `Tier1Full` / `Tier2Light` / `Tier3Statistical` | 焦点村与领袖每日完整模拟、远方具名忍者月度轻量推演、预备役统计人口池年度演化 |
| `VillagePopulationPool` | `AcademyStudents`、`ReserveGenin`、`ReserveChunin`、`ReserveJonin`、`AverageReadiness` | 挂于 `VillageRecord`，低开销支撑 3000~5000 忍界总人口并参与军力估值与战争损耗 |
| `WorldLodSystem` | `RebalanceSimulationTiers`、`ProcessYearlyTier3Population`、`PromoteFromTier3Reserve` | 切换主控驻地时动态迁移 Tier1/Tier2；从预备役晋升具名忍者时严格扣减统计池保证人口守恒 |
| `WorldHistoryGenerator` | `SimulatePreGameHistory` / `WorldHistoryReport` | 开局前按月/年真实推演经济、派系、婚育、觉醒、寿终与外交战争，确保全图 0 完整性错误 |

### 2.14 叛忍、独立组织与秘境探索模型（M5-01）
| 类型 | 关键字段 | 说明 |
| ---- | -------- | ---- |
| `EntityKind.Organization` | 前缀 `ORG`（枚举值 `13`） | 独立/流浪组织强类型实体 ID 分桶 |
| `OrganizationKind` | `RogueSyndicate` / `MercenaryGuild` / `SecretSect` | 叛忍结社、佣兵公会、隐世密宗三类独立组织 |
| `RogueOrganizationRecord` | `Id`、`Name`、`Kind`、`HideoutRegionId`、`LeaderCharacterId`、`Treasury`、`Notoriety(0..100)`、`FoundedDay`、`IsActive` | **单一事实来源**：不保存成员列表，成员反向查询统一走 `WorldIndex.GetOrganizationMembers` |
| `CharacterRecord` 叛忍扩展 | `OrganizationId`、`IsRogue`、`Bounty` | 叛逃时剥离原忍族/忍村身份并加入组织，悬赏随实力评级动态生成并在追剿失利时追加 |
| `DefectCharacterCommand` / `HuntRogueBountyCommand` / `ExploreSecretRealmCommand` | 叛逃、悬赏追剿与秘境探索受控命令 | 支持个人直控或 `ClanManagement` 族务派遣，全程走确定性子流 RNG |
| `events.json` 秘境事件链 | `evt_ancient_ruin_discovered` → `evt_ruin_scroll_vault` | 古老秘境残碑与古卷石室双段串联交互事件 |
| `WorldQueryService` 扩展 | `GetOrganizations()` / `GetBountyBoard()` | 返回只读 `RogueOrganizationDto`、`BountyBoardEntryDto` 并在 `CharacterSheetDto` 中暴露叛忍与组织字段 |

### 2.15 忍术/血统扩充与通灵契约模型（M5-02）
| 类型 | 关键字段 | 说明 |
| ---- | -------- | ---- |
| `summons.json` / `SummonConfig` / `SummonCatalog` | `SummonId`、`Name`、`Element`、`Rank`、`DurationTurns`、6 维属性、`RequiredMind`/`RequiredChakraControl`、`ContractFee`、`SkillIds` | 五属性 5 种原创通灵兽契约配置，按 `SummonId` 升序索引 |
| `SkillConfig` / `SkillEffectConfig` 扩展 | `SkillEffectKind.Summon`、`SummonId`、`RequiredBloodlineId`、`RequiresSummonContract` | 支持血继秘术（觉醒门禁）与通灵召唤术（契约门禁），`skills_base.json` 扩充至 **25** 项（含 5 个 A 级、2 个 S 级禁术/奥义、4 个血继秘术与通灵召唤术） |
| `bloodlines.json` 扩充 | 5 → **8** 种血统 | 新增 `bl_frost_tide`（冰澜）、`bl_earth_bastion`（磐石）、`bl_thunder_emperor`（鸣雷），完整覆盖五属性 |
| `CharacterRecord.SummonContractId` | `string` | 记录角色当前缔结的通灵契约 ID，已纳入哈希与存档（可选字段兼容旧档） |
| `BattleUnit` 通灵运行时扩展 | `SummonContractId`、`IsSummon`、`OwnerUnitId`、`RemainingSummonTurns` | 纯 C# SRPG 战棋支持召唤入场、CT 参战、回合到期退场、禁止套娃召唤与召唤者阵亡同步退场 |
| `SignSummonContractCommand` / `LearnNinjaSkillCommand` | 签约与学技受控命令 | 签约扣费守恒并自动传授 `sk_summon_contract_beast`；学技严格执行属性/血统觉醒/契约三重门禁 |
| `WorldQueryService` 扩展 | `GetSummonCatalogSummary()` / `GetLearnableSkills(EntityId)` | 返回 `SummonEntryDto` 与 `LearnableSkillDto`，`CharacterSheetDto` 增加 `SummonContractId`/`SummonContractName` |

### 2.16 Mod 内容覆盖加载器与跨版本迁移模型（M5-03）
| 类型 | 关键字段 | 说明 |
| ---- | -------- | ---- |
| `ModManifest`（`mod.json`） | `modId`、`name`、`version`、`author`、`loadOrder(默认100)`、`enabled`、`minGameSchemaVersion` | 唯一 `modId` 校验；按 `(loadOrder, modId)` 升序确定性加载并生成 `ComputeModLoadOrderSignature()` 指纹 |
| `ModConfigProvider` | 继承 `JsonConfigProvider`，覆盖 `ReadJsonObject(string)` | 支持目录 `Configs/<file>` 或 `<file>` 覆盖；目录数组文件（`skills_base`/`bloodlines`/`summons`/`missions`/`events`/`terrains`）支持按主键 Upsert 与可选 `removeIds` 移除；键值配置文件支持局部键覆盖；全部合并结果统一经父类强 Schema 与 `Validate()` 校验 |
| `SaveMigrationV1ToV2` | `FromVersion=1` → `ToVersion=2` | `SaveMigrationPipeline` 默认构造自动注册；补全 `formatRevision`、`War`/`Organization` ID 计数器、`diplomacy`/`wars`/`organizations` 容器及角色 `organizationId`/`isRogue`/`bounty`/`summonContractId` 默认值，兼容明文与 GZip 压缩存档 |

### 2.17 表现层契约与桥接 DTO（M5-04）
| 类型 | 所在层 | 说明 |
| ---- | ------ | ---- |
| `PortraitAppearanceDescriptor` / `PortraitDescriptorBuilder` | `Application.Presentation`（纯 C#） | 基于只读 `CharacterSheetDto` 使用 FNV-1a 32 位确定性算法生成体型/发型/发色/瞳孔/服饰/护额/灵气/血统徽记/通灵徽记描述 |
| `BattlePresentationBridge` / `BattlePresentationCue` / `BattleBoardSnapshotDto` | `Application.Presentation`（纯 C#） | 拦截 `BattleEngine` 移动/技能/AI/回合结束前后差异，派发有序 `BattleCueKind` 演出指令序列及只读棋盘快照 |
| `GameHudPresenter` / `GameHudSnapshotDto` / `IGameHudView` | `Application.Presentation`（纯 C#） | 订阅 `EventBus` 推送聚合只读快照，所有操作经 `CommandDispatcher` 派发并反馈 `CommandResult`，支持幂等 `Dispose()` |
| `UnityHudViewBridge` / `UnityBattlePresentationBridge` / `UnityPortraitBridge` | `Presentation`（Unity 薄层） | 对接 Unity 生命周期、按节奏消费战棋演出队列、提供零美术可交互 IMGUI 调试视图与立绘槽位映射事件 |

### 2.3 派生战斗属性与实力评估（运行时只读，不持久化）
| 类型 | 关键字段 | 说明 |
| ---- | -------- | ---- |
| `DerivedCombatStats` | `MaxHp`、`MaxChakra`、`ChakraRegenPerTurn`、`PhysicalAttack`、`NinjutsuAttack`、`PhysicalDefense`、`NinjutsuDefense`、`Accuracy`、`Evasion`、`CritChance`、`ActionSpeed`、`MoveRange`、`ChakraCostMultiplier` | 由 `CharacterStatCalculator.Calculate` 基于 `CoreAttributes`、`GlobalBalanceConfig` 与可选 `StatBonus` 实时计算 |
| `PowerEvaluation` | `Score` (`double`)、`Rank` (`PowerRank`: `F..SSS`) | 由 `PowerRatingCalculator.Evaluate` 计算 |
| `DamageRequest` / `DamageResult` | 攻击类别（`Physical`/`Ninjutsu`/`Genjutsu`/`TrueDamage`）、攻防值、技能倍率、属性克制、地形/状态修正、命中/暴击/护盾 | 由 `DamageCalculator` 统一结算，支持无随机消耗的 `EstimateExpectedDamage` |

### 2.4 `PlayerProfile`
| 字段 | 类型 | 说明 |
| ---- | ---- | ---- |
| `ControlledCharacterId` | `EntityId` | 玩家当前扮演的角色 ID |
| `CurrentViewMode` | `PlayerViewMode` | `Personal` / `Clan` / `Village` / `WorldObserver` |
| `SelectedEntityId` | `EntityId` | 当前选中的实体 ID |
| `Permissions` | `List<ManagementPermission>` | 玩家持有的显式管理权限（含目标实体 ID、权限范围、是否委任给 NPC） |

## 3. 静态配置模型（JSON）

配置文件存放于 `Assets/Game/Content/Configs/`，加载时经过强 Schema 与版本校验：

| 文件名 | 对应 DTO | 用途 |
| ------ | -------- | ---- |
| `world_defaults.json` | `WorldGenerationConfig` | 默认世界生成参数（国家/忍村/忍族/初始人数/历史年限） |
| `balance_global.json` | `GlobalBalanceConfig` | 全局数值常数（防御常数 `C`、属性软上限、修炼衰减、薪资系数等） |
| `skills_base.json` | `SkillConfigCatalog` | 基础忍术/体术/幻术配置表（M1 填充） |
| `terrains.json` | `TerrainConfigCatalog` | 战棋与大地图地形移动消耗、防御/隐蔽/元素加成（M1 填充） |
| `bloodlines.json` | `BloodlineCatalog` | 四层原创血统配置表（遗传率/表现率/隔代率/纯度衰退/觉醒门槛与加成，M3-01） |
| `world_macro.json` | `WorldGenerationConfig` | 宏观大世界预设（5 国 / 100 区域 / 10 忍村 / 40 忍族，M4-01） |

## 4. 只读查询服务与视图模型 DTO（`Nindoryu.Application.Queries`）

> 所有向 UI / `Presentation` 与外部工具暴露的数据统一经由 `GameSession.Queries`（`WorldQueryService`）返回**解耦的只读 DTO 快照**，集合均使用 `AsReadOnly()` 封装，严禁泄露可变领域引用。

| 类型 / 方法 | 说明 |
| ----------- | ---- |
| `WorldQueryService.GetCharacterSheet(EntityId)` | 返回 `CharacterSheetDto`（含 6 维基础属性、派生战斗属性、实力评级、生命周期/伤病/疲劳、性格特质、已习得技能、修炼队列、人际关系与传记） |
| `WorldQueryService.GetClanDashboard(EntityId)` | 返回 `ClanDashboardDto`（忍族资金/声望、族长/继承人、总战力、活跃任务与待战数量及 `CharacterBriefDto` 成员卡片列表） |
| `WorldQueryService.GetVillageMissionBoard(EntityId, includeHistorical)` | 返回 `IReadOnlyList<MissionBoardItemDto>`（默认仅返回未完结任务；传 `true` 包含已完成/失败/过期历史） |
| `WorldQueryService.GetPendingBattleMissions()` | 返回所有处于 `PendingBattle` 状态等待手动战棋指挥或结算的任务 |
| `WorldQueryService.GetUnresolvedEvents()` | 返回 `IReadOnlyList<PendingWorldEventDto>`（含各选项 `EventOptionDto` 与后续事件链标识） |
| `WorldQueryService.GetRecentHistory(int maxCount)` | 按倒序返回最新 `HistoryEntryDto` 世界历史记录 |
| `WorldQueryService.GetClanBloodlineArchive(EntityId)` | 返回 `ClanBloodlineArchiveDto`（创族血统、在世/已故人数、觉醒人数、最大世代与 `BloodlineCountDto` 分布） |
| `WorldQueryService.GetClanPolitics(EntityId)` | 返回 `ClanPoliticsDto`（继承法、稳定度、政变风险标志、在世长老列表及 `ClanFactionSummaryDto` 派系分布） |
| `WorldQueryService.GetVillageDashboard(EntityId, maxLedgerMonths)` | 返回 `VillageDashboardDto`（五部门状态、科研训练加成、在世居民数及倒序近期收支账本） |
| `WorldQueryService.GetPlayerDashboard()` | 返回 `PlayerDashboardDto`（当前视角、主控角色、各视角权限可达性、托管计数与 `PermissionEntryDto` 列表） |
| `WorldQueryService.GetWorldMap()` / `GetCountrySummary` / `FindRegionRoute` | 返回 `WorldMapDto`、`CountrySummaryDto` 与 `WorldRouteDto`（大地图节点、邻接边、边境/邻国与最短路线） |
| `WorldQueryService.GetVillageDiplomacy(EntityId)` / `GetActiveWars()` | 返回 `VillageDiplomacyDto` 与 `WarSummaryDto`（双边立场、军力估值、战分与厌战度） |
| `WorldQueryService.GetWorldLodSummary()` | 返回 `WorldLodSummaryDto`（Tier1/Tier2/Tier3 人数统计、全忍界总人口与焦点忍村） |

## 5. 存档信封协议（`SaveManifest`）

> `FileSaveStorage` 默认输出明文缩进 JSON 便于调试；启用 `compressPayloads: true` 时，`manifest.json` 仍保留明文以便 `ListSlots()` 极速扫描，其余数据域（`world`/`entities`/`player`/`history`）以紧凑 JSON 经 `GZipStream` 写入 `*.json.gz`，读档时透明探测并兼容明文与压缩格式。

| 字段 | 类型 | 说明 |
| ---- | ---- | ---- |
| `SchemaVersion` | `int` | 存档结构版本号（当前 `2`），`SaveMigrationPipeline` 默认内置 `v1 -> v2` 自动迁移器 |
| `GameVersion` | `string` | 游戏构建版本（如 `0.1.0-m0`） |
| `SlotName` | `string` | 存档槽名称 |
| `WorldName` | `string` | 世界名称 |
| `Seed` | `int` | 世界种子 |
| `CurrentDay` | `long` | 存档时刻游戏天数 |
| `SavedAtUtc` | `string` | ISO-8601 真实保存时间（仅元数据展示，不参与模拟哈希） |
| `StateHash` | `string` | 模拟状态的确定性 SHA-256 哈希，用于读档完整性与复现验证 |
