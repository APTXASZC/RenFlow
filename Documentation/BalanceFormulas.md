# 《忍道流》核心数值与平衡规则（Balance Formulas）

> 所有可调参数集中在 `Assets/Game/Content/Configs/balance_global.json`，严禁在逻辑代码中散落魔数。

## 1. 精简 6 维基础属性体系

相比初版 9 维基础属性，精简并明确职责边界，常规范围 `1 ~ 100`（特殊血统/绝世强者允许软突破至 `150`）：

| 属性 | 英文标识 | 核心职责 | 主要派生影响 |
| ---- | -------- | -------- | ------------ |
| **体魄** | `Body` | 力量、体质与耐力合一 | 生命上限、体术攻击、物理防御、负重与抗伤病 |
| **敏捷** | `Agility` | 移动、反应与出手速度 | 战斗行动条速率（CT）、移动力、闪避、暴击、先手 |
| **精神** | `Mind` | 精神强度、意志与抗干扰 | 忍术威力、幻术攻防、异常状态抗性、心理承压 |
| **感知** | `Perception` | 洞察、侦察与精准度 | 命中率、侦破隐匿、暴击校正、情报与探索收益 |
| **查克拉量** | `ChakraPool` | 体内能量储备规模 | 查克拉上限、自然恢复量、高耗大招续航 |
| **查克拉控制** | `ChakraControl` | 精细操控与性质形态变化 | 忍术查克拉减耗、高难度术式成功率、医疗/精细术效果 |

## 2. 战斗伤害公式（减伤比率模型）

摒弃易导致“刮痧/秒杀断层”的纯减法公式，采用平滑的**减伤比率模型**：

$$D = \max\left(D_{\min},\; A \times M \times \frac{C}{C + R \times K} \times E_{\text{attr}} \times E_{\text{terrain}} \times E_{\text{crit}} \times \eta\right)$$

- $A$：攻击方有效攻击值（物理取 `Body` 派生，忍术取 `Mind` 与 `ChakraControl` 派生）
- $M$：技能倍率（随忍术熟练度平滑提升）
- $R$：防守方对应防御值
- $C$：全局防御常数（初版建议 `100`）
- $K$：防御权重系数（初版建议 `1.0`）
- $E_{\text{attr}}$：五属性（炎/岚/霆/岩/潮）相生相克与环境联动系数（常规 `0.85 ~ 1.25`，避免绝对秒杀）
- $E_{\text{terrain}}$：地形高差、掩体与隐匿修正
- $E_{\text{crit}}$：暴击倍率（默认 `1.5`）
- $\eta$：确定性小幅随机浮动（默认 `0.95 ~ 1.05`）

## 3. 五属性交互设计（炎 / 岚 / 霆 / 岩 / 潮）

采用“温和克制 + 战场地形联动”双轨机制：
- **属性循环**：`炎 → 岚 → 霆 → 岩 → 潮 → 炎`（克制增伤 `+15%`，被克制 `-10%`）。
- **特色场地联动（`ElementRules.GetTerrainSynergyMultiplier`）**：
  - `潮` 在 `River`/`Lake`/`Coast`/`Swamp` 水域地形 → 增伤 `elementTerrainSynergyBonus`（默认 `1.15`）
  - `霆` 命中潮湿目标或水域地形 → 增伤 `1.15` 并额外提升麻痹触发率 `+wetThunderParalyzeBonus`（默认 `+0.25`）
  - `岚` 命中灼烧目标或火焰地块 → 增伤 `1.15`
  - `岩` 在 `Mountain` 山地地形 → 增伤 `1.15`
  - `炎` 在 `Forest`/`Desert` 地形 → 增伤 `1.15`
- **技能等级与状态效果系数（`balance_global.json`）**：
  - 技能倍率成长：`BaseMultiplier × (1 + (Level - 1) × skillLevelBonusPerLevel)`（默认每级 `+6%`，满级 `10` 级）
  - `Stealth`（雾影潜行）：闪避 `+stealthEvasionBonus`（`+35`），下次攻击奇袭增伤 `stealthAttackDamageBonus`（`1.25×`）并解除隐匿
  - `Substitution`（替身术）：自动拦截下次敌方攻击的全部伤害与负面效果并消耗替身
  - `Paralyze`（麻痹）：回合开始有 `paralyzeSkipTurnChance`（`35%`）概率跳过行动
  - `AttackUp` / `DefenseUp`：`+20%`；`SpeedDown`：`-25%`
- **SRPG 战棋引擎参数（`balance_global.json`）**：
  - CT 行动阈值 `ctActionThreshold`：`1000`（整数步进，每 Tick 累加单位 `ActionSpeed`）
  - 最大战斗回合 `maxBattleRounds`：`50`（超时判定 `DrawTimeout`）
  - 高地增伤：每高 1 层 `+8%`（封顶 `+24%`）；低地减伤：每低 1 层 `-6%`（封顶 `-18%`）
  - 击退碰撞伤害 `knockbackCollisionDamage`：`15`（撞墙或撞击其他单位双方受创）
  - 燃烧地块伤害 `burningTileDamage`：`10`（踏入或回合开始结算）
  - 最大攀爬高度差 `maxClimbHeight`：`2`
- **三层战斗 AI 评分权重（`balance_global.json`）**：
  - 击杀额外激励 `aiKillBonus`：`200.0`
  - 医疗救护权重 `aiHealWeight`：`1.35`（低于 `aiWoundedHpThreshold = 0.45` 时触发紧急护卫姿态）
  - 地形掩体权重 `aiTerrainCoverWeight`：`2.5`；高地权重 `aiElevationWeight`：`8.0`
  - 燃烧地块惩罚 `aiBurningTilePenalty`：`45.0`；查克拉消耗惩罚 `aiChakraCostPenalty`：`0.35`

## 4. 派生战斗属性公式（`CharacterStatCalculator`）

全部系数从 `balance_global.json` 读取，支持传入 `StatBonus` 叠加装备/状态修正：

| 派生属性 | 公式 |
| -------- | ---- |
| 生命上限 `MaxHp` | `baseMaxHp + Body × hpPerBody + bonus` |
| 查克拉上限 `MaxChakra` | `baseMaxChakra + ChakraPool × chakraPerPool + bonus` |
| 回合查克拉恢复 `ChakraRegenPerTurn` | `max(1, round(ChakraPool × chakraRegenPerPool + ChakraControl × chakraRegenPerControl) + bonus)` |
| 物理攻击 `PhysicalAttack` | `max(1, round(Body × physicalAttackPerBody + Agility × physicalAttackPerAgility) + bonus)` |
| 忍术攻击 `NinjutsuAttack` | `max(1, round(Mind × ninjutsuAttackPerMind + ChakraControl × ninjutsuAttackPerControl) + bonus)` |
| 物理防御 `PhysicalDefense` | `max(0, round(Body × physicalDefensePerBody) + bonus)` |
| 忍术防御 `NinjutsuDefense` | `max(0, round(Mind × ninjutsuDefensePerMind + ChakraControl × ninjutsuDefensePerControl) + bonus)` |
| 命中 `Accuracy` | `baseAccuracy + Perception × accuracyPerPerception + Agility × accuracyPerAgility + bonus` |
| 闪避 `Evasion` | `baseEvasion + Agility × evasionPerAgility + Perception × evasionPerPerception + bonus` |
| 暴击率 `CritChance` | `clamp(baseCritChance + Agility × critPerAgility + Perception × critPerPerception + bonus, 0, maxCritChance)` |
| 行动速率 `ActionSpeed` | `max(1, baseActionSpeed + round(Agility × actionSpeedPerAgility) + bonus)` |
| 移动力 `MoveRange` | `clamp(baseMoveRange + floor(Agility / moveRangeAgilityStep) + bonus, 1, maxMoveRange)` |
| 查克拉消耗倍率 `ChakraCostMultiplier` | `1 - clamp(ChakraControl × chakraCostReductionPerControl, 0, maxChakraCostReduction)` |

## 5. 天赋与修炼收益模型

- **十级天赋底层值**：底层保存 `1 ~ 100` 连续整数分数（`BodyPotential`、`ChakraPotential`、`NinjutsuPotential`、`TaijutsuPotential`、`GenjutsuPotential`、`CombatPotential`），每 10 分对应 1 个展示评级（`1~10 资质低劣` 至 `91~100 绝世天骄`）。
- **单日修炼收益公式（`TrainingSystem.ProcessDailyTraining`）**：

$$G = B \times I_{\text{intensity}} \times P_{\text{talent}} \times (1 + M_{\text{mentor}} + F_{\text{facility}}) \times L_{\text{stage}} \times \frac{1}{1 + \lambda \cdot \text{CurrentAttr}} \times (1 - \text{FatiguePenalty}) \times (1 - \text{InjuryPenalty}) \times \eta$$

- 关键参数（全部读取 `balance_global.json`）：
  - 基础日收益 `baseDailyTrainingGain = 35.0`，每升 1 点属性需要 `trainingPointsPerAttribute = 1000`
  - 强度倍率：轻度 `0.75× / 0.5× 疲劳`、常规 `1.0× / 1.0×`、高强度 `1.35× / 1.6×`
  - 导师加成封顶 `mentorMaxBonus = 0.35`（导师对应属性高于弟子时生效）
  - 六阶段学习倍率 `lifeStageLearningMultipliers`：`[0.40, 1.20, 1.15, 1.00, 0.75, 0.45]`（幼年/学习/成长/巅峰/衰退/老年）
  - 疲劳预警 `fatigueWarningThreshold = 65`，满疲劳训练效率惩罚上限 `0.60`，伤病基础风险 `0.25`（高强度 `1.5×`）
  - 伤势严重度 `>= injuryDisableThreshold (60)` 时强制休养恢复（每日减疲劳 `25`、愈伤 `8`）
- **任务系统参数（`balance_global.json`）**：
  - 每个忍村任务板目标可接数量 `missionBoardTargetPerVillage = 4`（月初自动补满）
  - 家族派遣赏金抽成比例 `clanMissionRewardShare = 0.40`（余下 `60%` 均分至参战队员，余数给首名成员，确保总赏金守恒）
  - 战后伤病折算：战败倒地 `+45` 伤势；存活且血量 `< 85%` 按 `round((1 - hpRatio) × 45)` 折算伤势

## 6. 血统遗传、婚育与自然寿元模型（M3-01）

所有参数集中在 `balance_global.json` 与 `bloodlines.json`，杜绝“父母双血统叠加”：

- **血统遗传规则（`BloodlineSystem.InheritBloodline`）**：
  - 隐性隔代候选：若父母显性为 `bl_common` 且携带 `RecessiveBloodlineId`，按 `atavismChance` 触发隔代显性候选（纯度 `max(15, 45 - decay/2)`）。
  - 同源父母：纯度 `clamp((pA + pB)/2 + sameBloodlinePurityBonus, 15, 100)`，遗传率 `min(0.98, inheritChance + 0.15)`。
  - 混合父母（不同非凡血统）：按 `inheritChance × purity` 权重二选一作为唯一显性候选，另一方仅可写入 `RecessiveBloodlineId`，纯度扣除 `decayPerGeneration`（最低 `15`）。
  - 单方携带：有效遗传率 `inheritChance × (purity / 100)`，命中后纯度扣除 `decayPerGeneration`；未中则以 `50%` 概率留存隐性基因。
- **血统觉醒条件与加成**：
  - 条件：存活、未觉醒、非凡脉、`age >= awakeningMinAge` 且 `combatExp >= awakeningMinCombatExp`。
  - 觉醒概率：`min(0.95, manifestChance × (0.4 + 0.6 × purity/100) × (0.5 + 0.5 × awakeningPotential/100))`。
  - 仅在觉醒后激活对应战斗属性 `StatBonus` 与修炼速度加成 `trainingSpeedBonus`。
- **天赋与亲和遗传**：
  - 单维天赋：`round((f + m)/2 + triangular(-1..1) × talentInheritanceVariance + mutationBonus + bloodlineBonus)`（默认方差 `12`，突变概率 `5%` 额外 `+10..20`）。
  - 五属性亲和：`clamp(round((f + m) × 0.45) + rand(5..24) + primaryElementBiasBonus(15), 0, 100)`。
- **婚育与自然寿元死亡率**：
  - 适婚最小年龄 `minMarriageAge = 16`，适育上限 `maxFertileAge = 45`，单对夫妻子女上限 `maxChildrenPerCouple = 4`，生育冷却 `childbirthCooldownDays = 540`，年生育概率 `annualChildbirthChance = 0.28`。
  - 年自然死亡率（`age >= mortalityStartAge (60)`）：`min(0.95, mortalityBaseAnnualRate (0.03) + (age - 60) × mortalityRatePerYearAfterStart (0.025) + heavyInjuryBonus(0.10))`；达到 `maxLifespanAge (95)` 时必定寿终正寝。

## 7. 忍族派系、长老会与政变平衡规则（M3-02）

所有参数集中在 `balance_global.json`：

- **长老会规模与票权**：单族在世长老上限 `maxClanElders = 3`、最小任职年龄 `elderMinAge = 22`、长老票权 `elderVoteWeight = 2`（继承人/替补议事成员票权 `1`）；任命长老忠诚 `+12`，罢免忠诚 `-18`、稳定度 `-5`。
- **忠诚度与津贴**：发放家族津贴每 `100` 资金提升受领人忠诚 `allowanceLoyaltyPer100Wealth = 4`（单次上限 `+25`）。
- **月度忠诚漂移与稳定度**：单月忠诚变化限制在 `[-3, +3]`；目标稳定度 = `clamp(avgLoyalty + reputation/10 - challengerCount × 8, 10, 100)`，每月向目标平滑趋近最多 `2` 点。
- **政变与挑战判定**：仅当 `stability < coupStabilityThreshold (40)`、距上次议会/政变 `>= 90` 日且存在成年在世 `Challenger` 派成员时判定触发，概率 `min(0.45, (40 - stability) × 0.015)`；挑战方实力 > 保皇方实力（含 `stability × 1.5` 基底）则政变成功。

## 8. 忍村五部门与月度财政平衡规则（M3-03）

所有参数集中在 `balance_global.json`，财务计算严格使用 `long` / `int` 整数防漂移：

- **部门效率**：无在世部长时 `80 + (Level - 1) × 10`；有在世部长时 `clamp(80 + CoreAttr + (Level - 1) × 10, 80, 180)`（各部门核心属性取相关双维均值）。
- **税收与治安反馈**：单区月税 = `(CivilianPopulation × TaxRatePermille × max(20, Security)) / 20000`；税率允许 `[50‰, 250‰]`（默认 `100‰`），高于 `highTaxSecurityPenaltyThreshold (150‰)` 每月辖区治安 `-2`，不高于 `80‰` 则 `+1`。
- **贸易收入与维护费**：经济部月贸易收入 = `(Level × baseTradeIncomePerLevel(300) × EfficiencyPercent) / 100`；五部门月维护费 = `Σ Level × baseDepartmentUpkeepPerLevel(100)`；升级费用 = `departmentUpgradeBaseCost(1500) × CurrentLevel`（上限 `maxDepartmentLevel = 5`）。
- **科研设施修炼加成**：`(ResearchDept.Level - 1) × facilityBonusPerLevel(0.10)`，自动接入 `TrainingSystem.ProcessDailyTraining`。
- **月度守恒与欠薪**：`NetBalance = (TaxIncome + TradeIncome) - (SalaryExpense + PaidUpkeep)`，村库不足以支付薪资时计入 `UnpaidSalariesCount` 并令对应忍者士气 `-5`。

## 9. 外交关系与战争平衡规则（M4-02）

所有参数集中在 `balance_global.json`：

- **遣使与结盟**：遣使耗资 `200` 村库、提升关系 `+15`；关系 `>= allianceRelationThreshold (50)` 方可缔结同盟；关系 `<= warDeclareRelationCap (20)` 且非同盟/非停战期内方可宣战。
- **战分与领土易主**：忍村军力综合在世忍者战力、军事部等级/效率与战备村库；月度军费 `warMonthlyTreasuryCost = 250`（不足时厌战度由 `+6` 翻倍为 `+12`）；战分达到 `±warScoreAnnexThreshold (35)` 夺取对方相邻非驻地边境区域并消耗 `25` 战分（保护驻地主城不被吞并）。
- **媾和与停战**：`|WarScore| >= 85` 或双方厌战度均 `>= warExhaustionAutoPeaceThreshold (80)` 时自动停战；`|WarScore| >= 20` 时战败方赔款 `min(loser.Treasury / 4, 1000)`（严格守恒）；停战持续 `truceDurationDays = 360` 日后自动解除。

## 10. 叛忍、悬赏追剿与秘境探索规则（M5-01）

所有参数集中在 `balance_global.json`：

- **叛逃与悬赏**：非族长/村长成年 NPC 当 `ClanLoyalty <= defectionLoyaltyThreshold (20)` 且具 `Ambitious`/`Vengeful` 特质时，每月以确定性子流 `12%` 概率叛逃；叛逃者悬赏 `max(baseRogueBounty, baseRogueBounty * (rankIndex + 1))`（`baseRogueBounty = 400`）。
- **悬赏追剿**：双方战力差达 `1.45×` 时直接定胜负，其余区间胜率 `clamp(hunterPower / (hunterPower + targetPower), 0.15, 0.90)`；胜利后赏金按 `clanMissionRewardShare` 在忍族与个人间**严格守恒**分配（声望 `+8`、实战经验 `+45`）；失利时追剿者负伤 `+25`，叛忍赏金 `+150` 且组织恶名 `+5`。
- **组织袭扰**：仅当活跃组织存在在世成员且 `Notoriety >= rogueRaidNotorietyThreshold (40)` 时，每月降低据点治安 `-2`、组织金库 `+120`、恶名 `+2`。
- **秘境探索**：消耗疲劳 `secretRealmExploreFatigueCost (22)`，结合确定性子流随机与 `min(20, (Perception + ResourceRichness) / 8)` 修正判定三类遭遇：`>= 65` 古卷奇遇（修炼进度 `+350`、财富 `+120`、经验 `+25`），`>= 30` 秘境宝藏（财富 `200 + ResourceRichness * 3`、经验 `+15`），其余机关陷阱（伤势 `+18`、经验 `+20`）。

## 11. 经济与实力评价约束

- **所有金钱/资产严格采用 `long` 整数**，防止浮点舍入误差破坏财务平衡。
- **综合实力评级（F ~ SSS，`PowerRatingCalculator`）**：仅作为 UI 展示与 AI 威胁初筛的综合评分，战斗结算一律使用实时派生数值：
  $$\text{PowerScore} = \text{AttrSum} \cdot w_{\text{attr}} + \text{TalentAvg} \cdot w_{\text{talent}} + \text{SkillQuality} \cdot w_{\text{skill}} + \text{CombatExp} \cdot w_{\text{exp}}$$
  阈值数组 `powerRatingThresholds`（默认 `[100, 160, 230, 310, 400, 500, 620, 760]`）依次对应 `E` 至 `SSS`，低于首阈值为 `F`。
