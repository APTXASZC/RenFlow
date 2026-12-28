# 《忍道流》开发路线图与任务看板（Roadmap）

> 遵循“纯 C# 无头模拟内核先行 → 垂直切片尽早可玩 → 横向扩展动态忍界”的迭代原则。

## 里程碑总览

| 里程碑 | 名称 | 核心目标 | 状态 |
| ------ | ---- | -------- | ---- |
| **M0** | 工程地基与纯 C# 无头模拟框架 | 5 层 `.asmdef` + MSBuild 离线双轨构建、确定性核心、JSON 配置、原子存档、状态哈希复现 | ✅ 已完成 |
| **M1** | 角色养成底层、查克拉忍术与 SRPG 核心 | 6 维属性、模块化忍术、10×10~20×20 纯逻辑战棋、三层战术 AI、千场压测收敛 | ✅ 已完成 |
| **M2** | 最小可玩垂直切片（一族一村 MVP） | 修炼队列、任务双模式（手动 SRPG/自动推演）、1 村 3 族、基础关系/传记、策略主界面骨架 | ⏳ 下一阶段 |
| **M3** | 忍族忍村深度经营与多视角权责 | 血统遗传与传代、派系继承、忍村五部门与经济报表、个人/族长/村务无缝切换与 NPC 委任 | ⏳ 待启动 |
| **M4** | 动态忍界、LOD 分级模拟与外交战争 | 20 年真实历史推演、80~150 区域大地图、三级 LOD 模拟、外交战争、SQLite/性能压测 | ⏳ 待启动 |
| **M5** | 内容生态扩展与商业化品质打磨 | 忍术/血统/叛忍/通灵内容池、纸娃娃立绘与战斗演出、新手剧本、Mod 与跨版本存档测试 | ⏳ 待启动 |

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

## 变更日志摘要
- **2026-12-28**：完成 `Guide.md` 深度评审并确立 M0–M5 开发路线；完成 **M0 工程地基与纯 C# 无头模拟框架** 全部实现与 11 项自动化验收测试。
- **2026-12-28**：初始化 Git 仓库（`main` 分支）并提交 M0 基线；完成 **M1-01**（天赋体系、派生战斗属性、综合实力评级与平滑减伤比率伤害计算器）。
- **2026-12-29**：关联并同步 GitHub 远端 `APTXASZC/RenFlow.git`；完成 **M1-02**（五属性查克拉亲和与场地联动、13 项基础忍术 JSON 目录、技能学习熟练度与模块化效果执行管线）。
- **2026-12-29**：完成 **M1-03**（纯 C# SRPG 战棋引擎：10 种地形配置、网格高差 LOS、A* 寻路、AOE、CT 行动条、击退碰撞、地形改造与确定性 4v4 战斗回放）。
- **2026-12-29**：完成 **M1-04**（三层战斗 AI 与千场 4v4 基准压测），根据实测数据完成 TTK 与五属性数值收敛，**M1 全部收官**。
