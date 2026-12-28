# 《忍道流》技术架构契约（Architecture Contract）

> 本文档为项目最高技术规范。所有代码提交必须遵守本架构边界。

## 1. 核心设计原则

1. **纯 C# 模拟内核（Zero UnityEngine in Core/Domain/Application）**
   - 游戏世界模拟、角色成长、忍术规则、SRPG 战斗引擎与多视角权限校验全部位于纯 C# 程序集，严禁引用 `UnityEngine` 或 `UnityEditor`。
   - 任何核心系统必须支持无头（Headless）独立编译与自动化回归测试。
2. **单一事实来源（Single Source of Truth）+ 运行时内存索引**
   - 持久化状态只保留归属方单向 ID（例如 `CharacterRecord.ClanId`），禁止在持久化数据中冗余维护反向成员列表导致不同步。
   - 运行时由 `WorldIndex` 在内存中实时维护反向索引（如 `ClanId -> CharacterId 集合`），读档时自动重建并做引用完整性校验。
3. **命令入口与读写分离（CQRS-lite）**
   - 表现层（UI / 场景）只能通过 `Application` 层的只读查询（Queries）读取快照/视图模型，修改世界状态必须经由 `CommandDispatcher` 并通过 `PlayerPermissionGuard` 权限校验。
4. **严格确定性模拟（Determinism）**
   - 给定相同的 `WorldSeed`、静态配置与玩家命令序列，模拟结果必须 100% 可复现。
   - 严禁在模拟层使用 `System.Random`、`UnityEngine.Random`、`DateTime.Now`、`Guid.NewGuid()` 或未排序字典遍历来驱动状态变化。
   - 随机数统一通过确定性子流生成器（`DeterministicRng`）派生，并按实体 ID 确定性排序提交状态。
5. **配置与状态彻底分离**
   - 静态配置统一采用 JSON（纯 C# 只读 DTO）加载，绝不在运行时修改静态配置对象。
   - 运行时动态状态（如技能熟练度、血量、冷却、组织资产）独立存放于世界存档状态中。

## 2. 五层程序集依赖拓扑

通过 Unity `.asmdef` 与独立 `.csproj` 双轨强约束，禁止任何逆向依赖或跨层违规引用：

```mermaid
flowchart BT
    Core["Nindoryu.Core (纯 C# · 无外部依赖)"]
    Domain["Nindoryu.Domain (纯 C# · 依赖 Core)"]
    App["Nindoryu.Application (纯 C# · 依赖 Core, Domain)"]
    Infra["Nindoryu.Infrastructure (纯 C# · 依赖 Core, Domain, Application)"]
    Pres["Nindoryu.Presentation (Unity · 依赖上述全部)"]

    Domain --> Core
    App --> Domain
    App --> Core
    Infra --> App
    Infra --> Domain
    Infra --> Core
    Pres --> Infra
    Pres --> App
    Pres --> Domain
    Pres --> Core
```

| 程序集 | 路径 | 允许依赖 | 核心职责 |
| ------ | ---- | -------- | -------- |
| `Nindoryu.Core` | `Assets/Game/Core` | 无 | 强类型 `EntityId`、历法时间 `GameDate`、分层 Tick、确定性 RNG、强类型 `EventBus`、确定性哈希 |
| `Nindoryu.Domain` | `Assets/Game/Domain` | `Core` | 世界模型、`WorldIndex`、角色/养成/血统、忍术/查克拉、SRPG 战斗、忍族/忍村/外交、LOD 分级规则 |
| `Nindoryu.Application` | `Assets/Game/Application` | `Core`, `Domain` | 命令处理、多视角权限守卫、模拟协调器、存档协调器、只读查询服务 |
| `Nindoryu.Infrastructure` | `Assets/Game/Infrastructure` | `Core`, `Domain`, `Application` | 零依赖确定性 JSON 解析与写入、静态配置加载与校验、原子分域存档（预留 SQLite 适配口）、日志 |
| `Nindoryu.Presentation` | `Assets/Game/Presentation` | 全部 + `UnityEngine` | Unity 启动引导、UI Toolkit 策略面板、2D 战棋与大地图渲染、动画特效、输入与镜头 |

## 3. 时间与模拟粒度

- **标准历法**：1 月 = 30 日，1 年 = 12 月 = 360 日（第 1 年 1 月 1 日对应 `TotalDays = 0`）。
- **分级 Tick 调度**：
  - `DailyTick`（每日）：Tier 1 角色修炼/伤病/任务进度、紧急事件判定。
  - `MonthlyTick`（每月）：财政收支、人口统计、Tier 2 角色抽象推演、外交与组织月度结算。
  - `YearlyTick`（每年）：生命周期跨龄检查、家族世代事件、冷数据归档。
- **战斗独立循环**：进入手动 SRPG 时暂停世界时间，战棋按 CT/速度行动顺序独立运行，结算结果通过命令写回世界状态。

## 4. LOD 三级人物模拟架构（M4 全面启用，M0 预留枚举与索引）

| 层级 | 说明 | 模拟频率 | 存档策略 |
| ---- | ---- | -------- | -------- |
| `Tier1Full` | 玩家、关系网、族长/长老/高层、S级强者、同队忍者 | 每日完整模拟 | 活跃存档全量字段 |
| `Tier2Light` | 其余在编忍者（遇玩家或重大交互时无缝升格为 Tier 1） | 每月统计推演 | 轻量压缩记录 |
| `Tier3Population` | 普通平民与未入学适龄人口 | 区域人口池数值 | 隶属区域/忍村统计字段 |

## 5. 存档架构与一致性保证

- 存档目录采用**分域打包 + 临时文件原子替换（Atomic Write + Rename）**，避免数千零碎小文件引发的 NTFS I/O 灾难和半写损坏：
  ```text
  Saves/<SlotName>/
  ├── manifest.json     # 存档版本号、种子、时间戳、状态校验哈希、分域清单
  ├── world.json        # 世界元数据、历法、RNG 状态、活跃标记
  ├── entities.json     # 角色、忍族、忍村、区域等活跃实体
  ├── player.json       # PlayerProfile、多视角权限与当前视角
  └── history.json      # 结构化历史与传记记录（M4 可按需切换 SQLite）
  ```
- 所有读写经 `ISaveStorage` 接口抽象；读档时执行 `SchemaVersion` 迁移链、实体引用完整性校验与状态哈希核对。

## 6. 技术栈基准

- **目标引擎**：Unity 2022.3 LTS / Unity 6 LTS / 团结引擎（URP 2D，UI Toolkit 优先，2D 俯视网格战棋）。
- **C# 语言基准**：C# 9.0 / `.NET Framework 4.7.1` & `.NET Standard 2.1` 兼容子集。
- **双轨验证**：
  - 本地独立构建与测试：`Tools/Nindoryu.sln`（经典 MSBuild，零 NuGet 依赖，秒级执行 `./scripts/test.ps1`）。
  - Unity 编辑器测试：`Assets/Game/Tests/EditMode` 与 `PlayMode` 复用同一套纯 C# 测试用例集。
