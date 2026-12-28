# 《忍道流》项目开发规范（AGENTS.md）

本文件用于约束所有人类与 AI 开发者在本仓库中的协作流程与架构底线。

## 1. 铁律（Architecture Invariants）

1. **绝不破坏分层隔离**：
   - `Nindoryu.Core`、`Nindoryu.Domain`、`Nindoryu.Application`、`Nindoryu.Infrastructure` 严禁引入 `UnityEngine` 或 `UnityEditor` 引用。
   - `Nindoryu.Presentation` 严禁直接修改 `Domain` 内部状态；所有状态变更必须通过 `Application.CommandDispatcher` 提交命令。
2. **绝不破坏确定性**：
   - 模拟逻辑内禁止调用 `System.Random`、`DateTime.Now`、`Guid.NewGuid()`。
   - 禁止直接遍历未排序的 `Dictionary` / `HashSet` 来执行会产生副作用或消耗随机数的模拟步骤，必须按 `EntityId` 升序遍历。
3. **单一事实来源**：
   - 严禁在持久化实体中重复保存双向关系列表；反向查询统一走 `WorldIndex`。
4. **严禁硬编码平衡常数**：
   - 战斗、修炼、经济、成长公式系数必须读取 `GlobalBalanceConfig`（JSON 配置）。
5. **严禁伪造数据或跳过测试**：
   - 每次修改核心逻辑必须运行 `./scripts/test.ps1` 确保全部编译与自动化测试通过，并同步更新 `Documentation/Roadmap.md`。

## 2. C# 编码兼容规范

- 统一使用 **C# 9.0** 语法子集（兼容 Unity 2022.3 LTS / Unity 6 LTS / 团结引擎与离线 `.NET Framework 4.7.1` MSBuild）。
- 避免使用 `.NET 6+` 专属 API（如 `System.Text.Json`、`Random.Shared`、file-scoped namespace `namespace Foo;` 属于 C# 10 语法需避免，统一使用传统块级命名空间 `namespace Foo { ... }`）。
- 所有公共类与关键域接口必须具备清晰的 XML 文档注释。

## 3. 单任务标准交付流

1. 先核对 `Documentation/Architecture.md` 与 `DataDictionary.md`。
2. 先实现纯 C# 领域/应用逻辑并补充对应单元测试用例。
3. 运行 `./scripts/test.ps1` 验证编译、功能与确定性回归通过。
4. 对接 Unity 表现层（如涉及）并同步更新 `Documentation/Roadmap.md`。
