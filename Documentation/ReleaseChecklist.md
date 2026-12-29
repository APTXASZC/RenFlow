# 《忍道流》发布前自检清单（Release Checklist）

> 本清单覆盖纯 C# 内核、确定性、存档迁移、性能预算、Mod 安全与 Unity 接入打包六大维度。

## 1. 架构与分层隔离
- [x] `Nindoryu.Core` / `Domain` / `Application` / `Infrastructure` / `TestSpecs` 零 `UnityEngine` / `UnityEditor` 引用。
- [x] `Nindoryu.Presentation` 严禁直接修改 `Domain` 内部状态；所有状态变更均经 `CommandDispatcher` / `GameHudPresenter` 提交并校验权限。
- [x] 所有持久化集合遵循单一事实来源，反向关系查询统一走 `WorldIndex`。
- [x] 代码遵循 C# 9.0 / `.NET Framework 4.7.1` 兼容子集，`<TreatWarningsAsErrors>true</TreatWarningsAsErrors>` 零警告通过。

## 2. 确定性与自动化回归
- [x] 模拟核心无 `System.Random` / `DateTime.Now` / `Guid.NewGuid()` / `string.GetHashCode()`。
- [x] 全部模拟遍历均按 `EntityId` 或 `PairKey` 升序执行。
- [x] 运行 `./scripts/test.ps1`，确认 M0–M5 全量 **129/129** 测试通过，且 360 天 smoke 存读档复现哈希 `100% IDENTICAL`。
- [x] SRPG 战棋千场 4v4 压测收敛（胜率均衡、低平局率、平均 ~10 回合）。

## 3. 存档兼容性与完整性
- [x] `SaveMigrationPipeline.CurrentSchemaVersion == 2`，内置 `SaveMigrationV1ToV2` 自动迁移器。
- [x] 明文 JSON 与 GZip 紧凑压缩存档均可透明读取、完整性校验与 SHA-256 篡改拦截。
- [x] 原子写入采用 staging + backup 交换策略，无残留临时目录。

## 4. 宏观大世界性能预算
- [x] 5 国 / 100 区域 / 10 忍村 / 40 忍族 / 11,151 忍者规模：创世 + 20 年史前 `< 500 ms`（实测 `~260 ms`）。
- [x] 10 年实况推进 `< 500 ms / 年`（实测 `~260 ms / 年` ≈ `0.72 ms / 日`）。
- [x] GZip 存档压缩率 `> 85%`（实测 `95.3%`，`4342 KB → 206 KB`）。

## 5. 内容与 Mod 安全
- [x] 全静态配置版本校验与不变量校验通过：`skills_base.json`(25)、`bloodlines.json`(8)、`summons.json`(5)、`missions.json`(8)、`events.json`(6)、`terrains.json`(10)。
- [x] `ModConfigProvider` 强制检查唯一 `modId`、`minGameSchemaVersion` 并复用父类 `Validate()` 拦截非法删除或负倍率。

## 6. Unity 工程接入与打包前人工核查
- [ ] 在 Unity 2022.3 LTS / Unity 6 LTS 打开仓库，确认 5 层 `.asmdef` 编译无误且 EditMode 测试全绿。
- [ ] 创建主场景挂载 `GameBootstrap` + `UnityHudViewBridge`，确认运行后可正常推进天数、切换视角与快速存档。
- [ ] 将 `UnityPortraitBridge.AppearanceApplied` 对接正式纸娃娃美术图集 / Addressables 资源解析器。
- [ ] 将 `UnityBattlePresentationBridge.CuePlayed` 对接战棋角色移动插值、技能特效、伤害飘字与音效。
- [ ] 验证 Windows / macOS 构建包中 `StreamingAssets` / `Configs` 路径与 `persistentDataPath/Mods` 目录可读。
