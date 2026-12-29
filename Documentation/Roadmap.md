# 《忍道流》开发路线图与任务看板（Roadmap）

> 遵循“纯 C# 无头模拟内核先行 → 垂直切片尽早可玩 → 横向扩展动态忍界”的迭代原则。

## 里程碑总览

| 里程碑 | 名称 | 核心目标 | 状态 |
| ------ | ---- | -------- | ---- |
| **M0** | 工程地基与纯 C# 无头模拟框架 | 5 层 `.asmdef` + MSBuild 离线双轨构建、确定性核心、JSON 配置、原子存档、状态哈希复现 | ✅ 已完成 |
| **M1** | 角色养成底层、查克拉忍术与 SRPG 核心 | 6 维属性、模块化忍术、10×10~20×20 纯逻辑战棋、三层战术 AI、千场压测收敛 | ✅ 已完成 |
| **M2** | 最小可玩垂直切片（一族一村 MVP） | 修炼队列、任务双模式（手动 SRPG/自动推演）、1 村 3 族、基础关系/传记、只读 UI 视图模型与 2 年闭环验收 | ✅ 已完成 |
| **M3** | 忍族忍村深度经营与多视角权责 | 血统遗传与传代、派系继承、忍村五部门与经济报表、个人/族长/村务无缝切换与 NPC 委任 | ✅ 已完成 |
| **M4** | 动态忍界、LOD 分级模拟与外交战争 | 20 年真实历史推演、80~150 区域大地图、三级 LOD 模拟、外交战争、GZip 压缩存储与性能压测 | ✅ 已完成 |
| **M5** | 内容生态扩展与商业化品质打磨 | 忍术/血统/叛忍/通灵内容池、纸娃娃立绘与战斗演出、新手剧本、Mod 与跨版本存档测试 | ✅ 已完成 |

---

## M0 详细任务清单（已验收）

- [x] **M0-01** 本地开发工具链检查与双兼容构建方案确认（Unity `.asmdef` + 零依赖 `.NET 4.7.1 / C# 9.0` MSBuild）
- [x] **M0-02** 创建精简活文档体系（`Architecture.md`、`DataDictionary.md`、`BalanceFormulas.md`、`Roadmap.md`）与 `AGENTS.md`
- [x] **M0-03** 搭建 `Assets/Game/` 模块化目录、5 层 `.asmdef`、Unity EditMode 测试桥接与 `Tools/Nindoryu.sln` 独立编译方案
- [x] **M0-04** 实现 `Nindoryu.Core`：强类型 `EntityId`、`IdGenerator`、`GameDate` 历法、分层 `TickScheduler`、确定性子流 `DeterministicRng`、强类型 `EventBus`、`DeterministicHasher`
- [x] **M0-05** 实现 `Nindoryu.Domain` 底座：`WorldState`、`WorldIndex`（单一事实来源 + 反向索引）、基础实体记录（Region/Village/Clan/Character/History）、`PlayerProfile` 与确定性世界生成器骨架
- [x] **M0-06** 实现 `Nindoryu.Application` 底座：`ICommand`/`CommandDispatcher`、`PlayerPermissionGuard`、`GameSession`
- [x] **M0-07** 实现 `Nindoryu.Infrastructure` 底座：零依赖确定性 RFC-8259 JSON 读写器、`JsonConfigProvider`（含版本号与 Schema 校验）、`FileSaveStorage`（分域打包 JSON + 原子写入 + 版本迁移管线 + 哈希校验）
- [x] **M0-08** 实现 `Nindoryu.Presentation` 最小 Unity 启动入口骨架（`GameBootstrap` + `UnityGameLogger`）
- [x] **M0-09** 实现独立 `HeadlessRunner` 与自动化测试套件（`./scripts/test.ps1`），11/11 通过且 360 日存档重启再跑 360 日与连续 720 日状态哈希 100% 一致

## M1 详细任务清单（已验收）

- [x] **M1-01** 角色天赋（十级评级）、6 维派生战斗属性、综合实力评级（F~SSS）与减伤比率 `DamageCalculator`（含存档集成与 6 项单测）
- [x] **M1-02** 查克拉与五属性（炎/岚/霆/岩/潮）系统 + 数据驱动忍术配置（`skills_base.json`，13 个基础忍术）与模块化效果管线（含 7 项单测）
- [x] **M1-03** 纯 C# SRPG 战棋引擎（10×10~20×20 网格、地形表 `terrains.json`、A* 寻路、LOS、CT 行动条、技能范围判定与 7 项单测）
- [x] **M1-04** 三层战斗 AI（战术/评分/执行）、`BattleBenchmarkService` 与 1000 场 4v4 无头压测及数值收敛（6 项单测，合计 37/37 全通）

### M1-04 千场 4v4 均衡基准实测结果（`Seed=20260401`，耗时 4.35 ms/场）
- 胜负分布：Player **47.80%** (478) / Enemy **50.60%** (506) / Draw **1.60%** (16)
- 平均回合：**10.00**（Min=3, Max=51）
- 五属性胜率：炎 **52.38%** / 岚 **45.36%** / 霆 **51.91%** / 岩 **44.88%** / 潮 **51.38%**

## M2 详细任务清单（已验收）

- [x] **M2-01** 角色生命周期六阶段、疲劳/伤病/士气状态、修炼任务队列、导师指导加成与受控命令（含 6 项单测与存档集成）
- [x] **M2-02** D~S 级动态任务系统（状态机、小队派遣、同源自动推演 vs 手动战棋双结算接口与命令层，含 6 项单测）
- [x] **M2-03** 性格标签、效用评分 AI（NPC 自主修炼/接任务/社交/休养）、单一事实来源人际关系与结构化传记/事件链（含 6 项单测）
- [x] **M2-04** 只读 UI 视图模型查询层（`WorldQueryService` + 11 个解耦 DTO）与 2 游戏年垂直切片全链路验收测试（4 项单测，合计 59/59 全通）

### M2-04 两游戏年垂直切片无头试玩验收结果（`Seed=20261228`，720 日，耗时 297 ms）
- 任务闭环：派遣 **34** / 完成 **16** / 失败 **18** / 手动战棋结算 **16**
- 事件与修炼：已处理事件 **16** / 排入修炼任务 **965**
- 主角成长：战力 **406.3 (A) → 470.3 (A)**，六维属性总和 **286 → 291**，传记 **28** 条，关系 **7** 段
- 忍族经营：资金 **3233 → 9224**，声望 **41 → 301**
- 世界健康：历史 **97** 条，总关系 **72** 段，完整性错误 **0**，中途存档读档哈希 **100% 一致**（`79f0fdb83abcd900fd9b789b694ba96a816d70af5edb30fca95e4d69ffecb218`）

## M3 详细任务清单（已验收）

- [x] **M3-01** 血统/资质遗传与自然生老病死传代系统（`bloodlines.json`、同源/混合/衰退/隔代遗传、觉醒加成、婚育谱系、自然死亡遗产与族长/主角无缝传代，含 6 项单测与存档集成）
- [x] **M3-02** 忍族派系、长老会与族长/继承人更替机制（忠诚度/声望演化、三大继承法、长老会表决、政变夺权与权限退回，含 6 项单测与存档集成）
- [x] **M3-03** 忍村五部门与经济收支账本（行政/军事/经济/科研/情报五部门、整数效率与科研设施加成、守恒月度账本与欠薪反馈，含 6 项单测与存档集成）
- [x] **M3-04** 多视角无缝切换与 NPC 委任托管（四视角切换、性格驱动族务/村务托管、主控传代切换、`PlayerDashboardDto` 与 5 游戏年闭环验收，含 6 项单测，合计 83/83 全通）

### M3-04 五游戏年传代与多视角治理验收结果（`Seed=20261228`，1800 日，耗时 366 ms）
- 传代与生命周期：主控切换 **CHR_000001 → CHR_000002**，最大世代 **2**，新生子嗣 **3** 人
- 政治与治理：长老会 **1** 次，部门升级 **5** 次，NPC 代理执政动作 **16** 次，月度账本留存 **24** 个月
- 经济与健康：忍族资金 **3943**，村库 **166884**，完整性错误 **0**，年中存读档哈希 **100% 一致**（`5dc29f08a06b3ab4b321c12b751ebb9928563f90b97b549ac05ee9d9847a82c`）

## M4 详细任务清单（已验收）

- [x] **M4-01** 国家实体（`CountryRecord`）、100 区域大地图拓扑与交通网络（`world_macro.json`、Voronoi 疆域、单连通桥接、干道升级、Dijkstra 寻路与 `WorldMapDto` 查询，含 6 项单测与存档集成）
- [x] **M4-02** 外交关系矩阵与战争系统（同盟/停战/宣战/媾和、军力对比、厌战度、边境领土夺取与索引同步，含 6 项单测与存档集成）
- [x] **M4-03** 三级 LOD 分级模拟与 20 年真实历史推演生成器（`Tier3Statistical` 预备役池、守恒晋升、动态焦点迁移、真实史前经济/婚育/战争推演，含 6 项单测与存档集成）
- [x] **M4-04** GZip 紧凑存档压缩、透明加载、大世界性能压测与 30 年（20 年史前 + 10 年实况）动态忍界验收（4 项单测，合计 105/105 全通）

### M4-04 大世界综合验收实测结果（`Seed=20261228`，20 年史前 + 10 年实况）
- 世界规模：**5 国 / 100 区域 / 212 路网边 / 10 忍村 / 40 忍族**
- 人口规模：具名 **411**（`Tier1=61`, `Tier2=303`）+ 预备役 **10,787** = 总忍界人口 **11,151**（平民 **566,735**）
- 历史与战争：编年史 **1,411** 条，累计爆发战争 **3** 场
- 模拟性能：创世 + 20 年真实历史 **`260 ms`**；10 年实况推演 **`2598 ms`**（**`259.8 ms / 年`** ≈ **`0.72 ms / 游戏日`**）
- 存储压缩：明文 JSON **`4342.1 KB`** (`121 ms`) → GZip 紧凑存档 **`205.8 KB`** (`124 ms` / 读档 `202 ms`)，体积缩减 **`95.3%`**
- 健康与确定性：完整性错误 **`0`**，单连通 **`True`**，年中与 GZip 读档哈希 **100% 一致**（`fe34c5422d17e28e40f94c00741d42997be0630646bceb140e72864a051fbfe8`）

## M5 详细任务清单（已验收）

- [x] **M5-01** 叛忍/流浪组织系统（`EntityKind.Organization`、`RogueOrganizationRecord`、叛逃权限回收与自动继任、高恶名月度袭扰、悬赏追剿胜负守恒、秘境探索与 `events.json` 秘境事件链、只读查询 DTO 与存档集成，含 6 项单测，合计 **111/111** 全通）
- [x] **M5-02** 忍术与血统内容池扩充（`skills_base.json` 13→25 项含 A/S 与 4 项血继秘术、`bloodlines.json` 5→8 种、`summons.json` 5 属性通灵兽、血统觉醒/契约门禁与纯 C# SRPG 通灵召唤/退场接口，含 6 项单测，合计 **117/117** 全通）
- [x] **M5-03** Mod 内容覆盖加载器与跨版本存档迁移验收（`ModConfigProvider` 支持 `mod.json`/加载顺序/按主键 Upsert/`removeIds`/重复校验、`SaveMigrationPipeline` 升至 `v2` 并内置 `SaveMigrationV1ToV2` 兼容明文与 GZip 旧档，含 6 项单测，合计 **123/123** 全通）
- [x] **M5-04** Unity 表现层契约与桥接（纯 C# `PortraitDescriptorBuilder`/`BattlePresentationBridge`/`GameHudPresenter`、Unity `GameBootstrap` 升级、`UnityHudViewBridge`/`UnityBattlePresentationBridge`/`UnityPortraitBridge` 与 `ReleaseChecklist.md`，含 6 项单测，合计 **129/129** 全通）

## 变更日志摘要
- **2026-12-28**：完成 `Guide.md` 深度评审并确立 M0–M5 开发路线；完成 **M0 工程地基与纯 C# 无头模拟框架** 全部实现与 11 项自动化验收测试。
- **2026-12-28**：初始化 Git 仓库（`main` 分支）并提交 M0 基线；完成 **M1-01**（天赋体系、派生战斗属性、综合实力评级与平滑减伤比率伤害计算器）。
- **2026-12-29**：关联并同步 GitHub 远端 `APTXASZC/RenFlow.git`；完成 **M1-02**（五属性查克拉亲和与场地联动、13 项基础忍术 JSON 目录、技能学习熟练度与模块化效果执行管线）。
- **2026-12-29**：完成 **M1-03**（纯 C# SRPG 战棋引擎：10 种地形配置、网格高差 LOS、A* 寻路、AOE、CT 行动条、击退碰撞、地形改造与确定性 4v4 战斗回放）。
- **2026-12-29**：完成 **M1-04**（三层战斗 AI 与千场 4v4 基准压测），根据实测数据完成 TTK 与五属性数值收敛，**M1 全部收官**。
- **2026-12-29**：完成 **M2-01**（六阶段生命周期倍率、疲劳/伤病强制休养、修炼队列、导师指导加成、权限校验命令与存档无损往返）。
- **2026-12-29**：完成 **M2-02**（D~S 级动态任务板、`MissionSystem` 状态机与忙碌锁、同源手动/自动 SRPG 双结算管道及存档集成）。
- **2026-12-29**：完成 **M2-03**（性格特质与 NPC 效用评分 AI、单一事实来源关系与反向索引、结构化传记、`events.json` 交互事件链及存档集成）。
- **2026-12-29**：完成 **M2-04**（`WorldQueryService` 只读解耦视图模型 DTO 层、`MvpPlaythroughService` 2 年闭环无头试玩验收与 `--mvp-playthrough` CLI），59/59 测试全通且 2 年实测零完整性错误、中途读档哈希 100% 一致，**M2 全部收官**。
- **2026-12-29**：完成 **M3-01**（四层 `bloodlines.json` 目录、不叠加单主+隐性血统遗传/衰退/隔代遗传、血统觉醒加成、婚育谱系命令与反向索引、自然死亡遗产守恒与主角/族长无缝传代及跨年存读档确定性）。
- **2026-12-29**：完成 **M3-02**（忍族职位/派系/忠诚度演化、三大继承法、长老会投票表决、政变挑战与废黜权限回收、`ClanPoliticsDto` 查询层及存档集成）。
- **2026-12-29**：完成 **M3-03**（忍村五部门与部长任免升级、科研设施修炼加成、税率与治安联动、严格守恒月度收支账本、`VillageDashboardDto` 查询层及存档集成）。
- **2026-12-29**：完成 **M3-04**（`DelegationSystem` NPC 委任托管与主控切换、`PlayerDashboardDto`、`--dynasty-playthrough` 5 年传代闭环验收），83/83 测试全通且零完整性错误、年中读档哈希 100% 一致，**M3 全部收官**。
- **2026-12-29**：完成 **M4-01**（`CountryRecord`、`RegionLinkRecord`、`world_macro.json` 5 国 100 区域大地图拓扑、Voronoi 疆域划分、BFS 单连通桥接、Dijkstra 整数寻路及 `WorldMapDto` 查询与存档集成）。
- **2026-12-29**：完成 **M4-02**（忍村外交矩阵、同盟/宣战/停战/媾和命令、战分与厌战度推演、非驻地边境领土易主及 `VillageDiplomacyDto` 查询与存档集成）。
- **2026-12-29**：完成 **M4-03**（三级 LOD `VillagePopulationPool` 支撑 3000+ 忍界规模、`WorldLodSystem` 守恒晋升与动态焦点迁移、`WorldHistoryGenerator` 20 年真实历史推演及 `WorldLodSummaryDto` 查询与存档集成）。
- **2026-12-29**：完成 **M4-04**（`FileSaveStorage` GZip 压缩与透明混合读档、`MacroWorldBenchmarkService` 与 `--macro-benchmark` CLI），实测 20 年历史 + 10 年实况（11,151 忍者规模）总耗时 `2.86 s`、GZip 节省 `95.3%` 体积、105/105 测试全通且零完整性错误，**M4 全部收官**。
- **2026-12-29**：完成 **M5-01**（`EntityKind.Organization`、`RogueOrganizationRecord`、`RogueAndRealmSystem` 叛逃/组织/悬赏/秘境探索、`RogueCommands`、`events.json` 秘境事件链、`WorldQueryService` 组织与悬赏榜 DTO 及存档往返），**111/111** 测试全通（`6451 ms`），零完整性错误与 360 日 smoke 哈希 100% 一致。
- **2026-12-29**：完成 **M5-02**（`skills_base.json` 扩至 25 项含 5 个 A 级/2 个 S 级/4 个血继秘术/通灵术、`bloodlines.json` 扩至 8 种、`summons.json` 5 属性通灵契约、`SignSummonContract`/`LearnNinjaSkill` 命令、纯 C# `BattleEngine` 通灵召唤与退场接口及存档/查询集成），**117/117** 测试全通（`6536 ms`），零完整性错误与 360 日 smoke 哈希 100% 一致。
- **2026-12-29**：完成 **M5-03**（`ModConfigProvider` 多 Mod 确定性覆盖/Upsert 加载器与 `SaveMigrationV1ToV2` 内置存档迁移器，`CurrentSchemaVersion` 升至 `2` 并透明兼容明文与 GZip 旧档），**123/123** 测试全通（`6670 ms`），零完整性错误与 360 日 smoke 哈希 100% 一致。
- **2026-12-29**：完成 **M5-04**（纯 C# `PortraitDescriptorBuilder`、`BattlePresentationBridge`、`GameHudPresenter` 表现层契约与 Unity 薄桥接模板、零美术调试视图及 `Documentation/ReleaseChecklist.md`），**129/129** 测试全通，**M0–M5 全里程碑模拟内核圆满收官**。
- **2026-12-29**：完成 **团结引擎（Tuanjie 2022.3 LTS）灰盒可玩工作台**（`NindoryuGreyboxLauncher`、`UnityWorldMapGreyboxController`、`UnityBattleBoardGreyboxController`、`GreyboxGuiStyles`），清理 `VillageDashboardDto` 冗余字段并修复 `UnityHudViewBridge` 结构体判空与 `ClanName`，通过本机 **Tuanjie 2022.3.62t16** 全 5 层 DLL 实机零警告零错误编译校验。
- **2026-12-30**：完成 **和风暗墨朱金（Wafu Ink & Vermilion）UGUI 主界面升级**：新增纯代码 9-slice 视觉工厂（`WafuUiFactory`）、程序化纸娃娃立绘渲染器（`ProceduralPortraitRenderer` `256×320`）、Voronoi 五国疆域大地图视图（`ProceduralWorldMapView` `1024×640` + Dijkstra 金色路线 + 点击交互）、复用格 SRPG 战棋视图（`WafuBattleBoardView` + CT 行动条 + 技能卡片）及 `NindoryuWafuShell` 主壳，自动引导切换为默认拉起正式 UGUI 界面。
- **2026-12-30**：完成 **东方暗黑幻想商业级 UI 全面视觉升级**：扩展只读 DTO 暴露真实 6 维成长潜力与忍术战术参数；建立 `WafuDesignSystem`（`#0B1018`–`#202E40` 暗墨阶梯 + 鎏金/朱砂/翡翠/灵紫语义色 + 24 枚程序化矢量图标库）与 `WafuMotion`（悬停微缩、页面淡入、通知呼吸微光与全局悬浮提示）；立绘升至 `384×512` 含底部无缝渐隐；新增 `WafuSkillCodexView`（分类筛选/排序/搜索/详情面板）；主壳重构为零空白人物中枢（含实时倍速、属性 `+N` 成长反馈、底部编年史坞与独立 `历史档案` 页签）。
- **2026-12-30**：完成 **商业视觉第一波实装（真实美术资产 + 雷达图 + 全中文化）**：引入真实绘制的隐村暗景底图 `bg_main_sanctuary.jpg` 与高精度雷遁半身立绘 `portrait_thunder_prodigy.jpg`（`WafuArtLoader` 零配置自动加载并支持后续立绘自动扩充）；立绘舞台改用 `FitInParent` 零裁切头顶 + `WafuPortraitBreath` 呼吸微动 + 鎏金角饰 + 宣纸肌理 + `WafuAmbientMotes` 漂浮微尘；新增矢量六维雷达图 `WafuRadarChartGraphic` 实现六维一屏全显零截断；底部编年史收拢为 `40px` 播报条消灭大片空黑框；新增 `WafuDisplayLocalization` 彻底消除英文枚举裸露。
