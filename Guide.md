# **《忍道流》完整游戏设计与开发方案**

NINJA WORLD SIMULATOR · Game Design Document · 2026.12

核心设计方向已确定

本版本将正式确定游戏的整体产品定位、世界模拟规则、角色养成机制、忍族与忍村经营、SRPG战斗、数据结构、技术架构和开发路线。

这份文档不是单纯的玩法创意集合，而是后续可以交给 Antigravity 执行的开发依据。

## **一、项目最终定位**

[The Shadow Ninja | Story.com](https://images.openai.com/static-rsc-4/c9NKu5OrseuueNIWKB1hUuHKDWiCFxAkHNGTKDQNWpIJ6A9tJAMt-ShmWYcy1vsY23AEtHQSTlWy0u3F5NY_tE6UPwWwGFeuhv99SV5izVnNhnapj9UvxK1qPdJ8AACIAJcPOYJDMNWkFCCZUap4fqqgBVQVXtlweYggQJAk1eQ?purpose=inline)

[NO characters — Wyldwood](https://images.openai.com/static-rsc-4/9vszds92j8yCvgXhBDpDLpoOme3XtNKrIkqZp4onTUyZoy3JV-moY0sPCF1AzGlTkNFpSlOq39lEATY3Q8K3G-cXRIhy9-pVWV1xWXfyAqn3ABab1eZi4QSM_5MNad6B45gOdz-8rbqwF1XbDczNhqp3GBTicS-6uE923jJmQt4?purpose=inline)

[Ninja Elemental Saga - Adventure RPG by Jabali AI](https://images.openai.com/static-rsc-4/80OZgHZaJ2e7eI0bBC0vs3S3mi5XbCy8cb9KomMcCBNHpLr1N0fFWKEtHWVJ-eLY5FpLAJRqeIhAQKCcpj1T_H7eEXuSy0RHqW_hBCnBOtgROEnC77RaF-ybGsRFebvCZ5DYck3Bo4oUAP_ssllZmHzpsaWpRFwtREPpbz00CWc?purpose=inline)

[忍者村は伊賀と甲賀どっちがいい？5つの違いを徹底比較！](https://images.openai.com/static-rsc-4/u-1HS6NtKQKUwO3IXC5-HAIhfVj-u7UO1RexFhJ-uyal1akADjWP0rqBxTA2HSGvyjthqKutc36bvzBmD-Zaa8Jf02OqVnmkE_InYxgC-iL60pRSKySZ1ZuAuXYBrfP1mts9EfjQW7NLbOSigeFMI8O72Aop9T_LgyBD5pzJPXU?purpose=inline)

12

### **1.1 产品定义**

**游戏名称：** 忍道流

**游戏类型：**

- 沙盒模拟经营。
- 深度角色养成。
- 忍族与忍村管理。
- 回合制战棋 SRPG。
- 动态世界模拟。
- 人物关系与世代传承。

**核心理念：**

玩家生活在一个独立运转的忍者世界中，可以选择以个人忍者、忍族族长、忍村管理者等不同身份参与世界发展。

玩家不是世界的中心。其他角色、忍族、忍村和国家都会自主行动，拥有各自的目标、利益、历史与命运。

### **1.2 四大设计支柱**

| 设计支柱 | 核心要求                           |
| -------- | ---------------------------------- |
| 生命模拟 | 每个忍者都有完整的人生             |
| 深度养成 | 天赋、修炼、忍术、血统共同影响实力 |
| 组织经营 | 忍族、忍村有独立经济和管理体系     |
| 动态世界 | 势力自主发展，世界持续演变         |

### **1.3 核心体验目标**

玩家应该能够体验以下故事：

- 一个普通忍者经过多年修炼，成为忍界顶尖强者。
- 一个弱小忍族逐渐发展，最终成为忍界大族。
- 一个忍村从贫困走向繁荣，成为区域霸主。
- 一个天才忍者因为错误选择成为叛忍。
- 两个原本友好的忍村因为利益冲突爆发战争。
- 一个强盛的忍族因为继承问题逐渐衰落。
- 玩家培养的下一代超越上一代，建立新的历史。

这些故事应由系统自然产生，而不是全部依靠预设剧情。

## **二、世界观与世界生成系统**

### **2.1 世界结构**

采用原创架空忍界，不直接使用火影忍者的原著国家、人物、组织、标志或专有术式。

世界采用分层结构：

**忍界**

整个世界与地理环境

**国家与地区**

政治、领土、资源、文化

**忍村与地方政权**

军事、经济、行政、外交

**忍族与组织**

血统、人才、家族关系、派系

**个人角色**

成长、修炼、关系、人生

### **2.2 世界生成**

每次新游戏生成独立世界。

建议世界生成器具备以下参数：

| 参数         | 默认设计         |
| ------------ | ---------------- |
| 世界规模     | 中型             |
| 国家数量     | 5个              |
| 忍村数量     | 8—12个           |
| 忍族数量     | 30—50个          |
| 初始忍者人口 | 3000—5000人      |
| 独立组织     | 10—20个          |
| 地图区域     | 80—150个         |
| 世界历史     | 自动生成20年背景 |

这些数字属于初始配置建议，实际数量由性能测试决定。

### **2.3 地理系统**

世界地图由区域构成，每个区域具有：

- 地形类型。
- 气候。
- 资源分布。
- 人口。
- 所属势力。
- 战略价值。
- 交通条件。
- 治安程度。

地形类型：

森林、平原、山脉、河流、湖泊、沙漠、雪原、沼泽、海岸、城镇。

地形不仅用于地图展示，还会影响：

1. 资源生产。
2. 人口迁移。
3. 贸易路线。
4. 军事移动。
5. 战斗地形。
6. 藏匿和侦察。
7. 气候与疾病。

### **2.4 世界自主运行**

世界需要一个统一的模拟时间系统。

建议分为四个时间粒度：

| 粒度 | 主要计算                   |
| ---- | -------------------------- |
| 小时 | 角色修炼、治疗、任务进度   |
| 每日 | 人物状态、经济、任务、事件 |
| 每月 | 人口、势力关系、组织发展   |
| 每年 | 出生、成长、老化、重大历史 |

不是每个系统都必须每小时计算。

例如，角色的基础属性不需要每小时更新，忍村的人口也不需要每帧重新计算。

采用事件驱动与定时 Tick 相结合的架构。

### **2.5 世界历史生成**

开局自动生成：

- 各国历史。
- 忍村建立时间。
- 忍族起源。
- 历史战争。
- 著名人物。
- 重要外交关系。
- 重要忍术发明。
- 已灭亡的势力。

每个重大历史事件必须记录参与者、时间、地点、原因和结果，保证历史可追溯。

## **三、角色生命模拟与深度养成系统**

核心系统 P0

角色系统必须成为游戏最基础的数据中心。忍者、族长、村长、商人、叛忍和普通居民，都应该使用统一的人物基础模型。

### **3.1 人物身份体系**

每个角色拥有三个不同的身份维度：

| 维度     | 示例                               |
| -------- | ---------------------------------- |
| 社会身份 | 普通居民、忍者、商人、贵族         |
| 组织身份 | 忍族成员、忍村成员、组织成员       |
| 职位身份 | 下忍、中忍、上忍、族长、长老、村长 |

一个角色可以同时拥有多个身份。

例如：

- 社会身份：忍者。
- 组织身份：青木忍族、苍云忍村。
- 职位身份：上忍、忍族长老。
- 战斗定位：忍术型、辅助型。

不要将这些身份直接写死在角色职业枚举中。

### **3.2 人物基础数据**

每个角色至少包含以下数据：

| 数据类别 | 具体内容                         |
| -------- | -------------------------------- |
| 身份     | ID、姓名、性别、出生日期         |
| 外貌     | 脸型、发型、眼睛、服装、身体特征 |
| 基础属性 | 生命、力量、速度、精神等         |
| 天赋     | 忍术、体术、查克拉资质           |
| 血统     | 家族、遗传特征、特殊能力         |
| 技能     | 已掌握的忍术、体术、幻术         |
| 装备     | 武器、防具、忍具                 |
| 状态     | 健康、伤病、疲劳、心理状态       |
| 性格     | 性格特征、价值观、野心           |
| 关系     | 亲属、朋友、师徒、仇敌           |
| 经历     | 学习、训练、战斗、任务           |
| 目标     | 人生目标、当前目标               |
| 成长     | 潜力、经验、修炼进度             |

### **3.3 属性系统设计**

建议采用四层属性模型：

**第一层：基础属性**

直接影响人物的基础能力

力量

体质

速度

精神

感知

意志

控制力

灵巧

耐力

**第二层：战斗属性**

由基础属性、装备、技能等共同计算

生命上限

查克拉上限

物理攻击

忍术攻击

物理防御

忍术防御

命中

闪避

暴击

**第三层：成长属性**

身体潜力

查克拉潜力

忍术学习能力

体术学习能力

幻术学习能力

战斗成长能力

**第四层：隐藏属性**

幸运

悟性

意志稳定性

血统觉醒潜力

心理承受能力

特殊机缘倾向

设计要求：

- 基础属性可以通过修炼改变。
- 战斗属性由公式实时计算或缓存。
- 成长属性决定长期成长速度与上限。
- 隐藏属性不直接展示，但影响随机事件和人物发展。
- 所有属性必须有统一的数值范围和计算规则。

初期可以使用 0—100 作为基础属性区间，特殊成长允许突破常规范围，但不应让属性无上限膨胀。

### **3.4 天赋评级**

采用十级天赋评价体系：

| 等级 | 评级     | 设计定位     |
| ---- | -------- | ------------ |
| 1    | 资质低劣 | 学习困难     |
| 2    | 天赋平庸 | 成长缓慢     |
| 3    | 略有资质 | 普通忍者水平 |
| 4    | 尚有潜力 | 稳定成长     |
| 5    | 资质优秀 | 优秀忍者     |
| 6    | 天赋出众 | 精英潜质     |
| 7    | 天赋卓绝 | 天才忍者     |
| 8    | 万中无一 | 顶尖人才     |
| 9    | 旷世奇才 | 极其罕见     |
| 10   | 绝世天骄 | 时代级天才   |

评级只是便于玩家理解的显示方式，底层应保存具体数值，而不是仅存一个等级。

### **3.5 修炼机制**

修炼系统采用任务队列机制。

角色可以同时进行有限数量的训练项目：

| 修炼项目   | 影响属性         |
| ---------- | ---------------- |
| 体能训练   | 力量、体质、耐力 |
| 速度训练   | 速度、灵巧       |
| 查克拉提炼 | 查克拉容量       |
| 查克拉控制 | 控制力、精度     |
| 忍术训练   | 忍术熟练度       |
| 体术训练   | 体术熟练度       |
| 幻术训练   | 精神与幻术能力   |
| 实战训练   | 战斗经验         |
| 特殊训练   | 特定能力与天赋   |

修炼收益由以下因素决定：

\[ G = T \times Q \times P \times E \]

- \(T\)：训练时间。
- \(Q\)：训练质量。
- \(P\)：角色相关潜力。
- \(E\)：环境与指导加成。

实际实现需要加入递减收益、疲劳和伤病风险。

### **3.6 人生模拟**

建议将角色生命划分为：

1. 幼年期。
2. 学习期。
3. 成长期。
4. 巅峰期。
5. 衰退期。
6. 老年期。

年龄阶段不应该强制锁定角色行为，而应该通过身体状态、学习能力和社会责任影响角色。

特别需要实现：

- 出生与家族遗传。
- 师徒传承。
- 结婚与生育。
- 人物死亡。
- 伤残与疾病。
- 忍者退役。
- 叛逃与归顺。
- 角色继承与传记。

### **3.7 性格和 AI 决策**

角色不能仅仅按照玩家指令行动。

每个角色应该有自己的行为倾向。

例如：

| 性格     | 行为倾向             |
| -------- | -------------------- |
| 勇敢     | 更愿意接受高风险任务 |
| 谨慎     | 优先考虑生存         |
| 野心勃勃 | 追求职位和权力       |
| 忠诚     | 更愿意维护组织利益   |
| 自私     | 优先考虑自身收益     |
| 好胜     | 更积极参与竞争       |
| 温和     | 更倾向于避免冲突     |
| 复仇心强 | 更容易追查仇敌       |

采用效用评分系统决定 NPC 行为。

\[ U(a)=\sum_{i=1}^{n}w_i \cdot score_i(a) \]

例如，一个忍者在选择任务时，分别评估收益、风险、荣誉、忠诚和个人目标，然后选择综合效用最高的行为。

这比为每种性格编写大量独立行为代码更容易扩展。

## **四、忍术、查克拉与血统系统**

核心系统 P0 / P2

### **4.1 查克拉系统**

查克拉采用独立资源模型：

- 查克拉总量。
- 当前查克拉。
- 查克拉恢复速度。
- 查克拉控制能力。
- 查克拉属性亲和度。
- 查克拉消耗效率。

查克拉总量与控制力必须区分。

一个角色可能查克拉容量很大，但控制能力较差；另一个角色容量一般，却可以精准使用高难度忍术。

### **4.2 属性体系**

原创五种基础查克拉属性：

| 属性 | 设计特色                 |
| ---- | ------------------------ |
| 炎   | 高爆发、持续灼烧         |
| 岚   | 高速、穿透、位移         |
| 霆   | 速度、麻痹、爆发         |
| 岩   | 防御、控制、地形改变     |
| 潮   | 持续伤害、恢复、区域控制 |

这里刻意采用原创名称，避免直接复制已有作品的完整术式体系。

建议采用基础属性之间的相生、相克和环境加成，而不是绝对的单向克制。

### **4.3 血统系统**

血统分为四个层次：

| 类型     | 说明                       |
| -------- | -------------------------- |
| 普通血统 | 不具有特殊遗传能力         |
| 优秀血统 | 有较好的基础成长倾向       |
| 特殊血统 | 具备独特的遗传特征         |
| 传承血统 | 能够遗传特殊能力或潜在觉醒 |

血统能力需要区分：

- 遗传概率。
- 表现概率。
- 觉醒条件。
- 能力强度。
- 隔代遗传。
- 血统衰退。
- 混合遗传。

不要让父母双方的所有能力直接叠加给孩子。

### **4.4 忍术数据结构**

每种忍术应采用统一的数据模型：

| 字段          | 说明               |
| ------------- | ------------------ |
| SkillId       | 唯一技能ID         |
| Name          | 技能名称           |
| SkillType     | 忍术、体术、幻术等 |
| Attribute     | 查克拉属性         |
| Rank          | 技能等级           |
| ChakraCost    | 查克拉消耗         |
| Range         | 技能范围           |
| AreaShape     | 作用区域           |
| DamageType    | 伤害类型           |
| EffectList    | 附加效果           |
| Cooldown      | 冷却时间           |
| CastCondition | 释放条件           |
| AnimationId   | 动画资源ID         |

技能配置和战斗执行逻辑必须分离。

这样未来添加1000种忍术，也不需要为每个技能写一套独立的战斗逻辑。

## **五、忍族与忍村经营系统**

### **5.1 忍族系统**

忍族是具有独立利益、血统和社会关系的组织。

每个忍族应该拥有：

- 忍族名称。
- 创立时间。
- 族长。
- 家族成员。
- 家族资产。
- 家族血统。
- 家族秘术。
- 家族声望。
- 家族领地。
- 家族外交关系。
- 家族派系。
- 继承人。

### **5.2 忍族内部管理**

设计四个核心模块：

**人才管理**

- 族人招募。
- 天才培养。
- 忍者分配。
- 家族职位任命。
- 族人忠诚度。

**血统管理**

- 家族遗传档案。
- 血统传承。
- 特殊能力觉醒。
- 联姻。
- 血统研究。

**权力管理**

- 族长继承。
- 长老会议。
- 派系竞争。
- 内部叛乱。
- 家族决策。

**资源管理**

- 家族产业。
- 经济收入。
- 忍者薪资。
- 训练费用。
- 秘术研究费用。

### **5.3 忍村管理**

忍村建议划分成五个管理部门：

| 部门     | 职责                 |
| -------- | -------------------- |
| 行政部门 | 人事、人口、村庄政务 |
| 军事部门 | 忍者部队、任务、战争 |
| 经济部门 | 生产、贸易、财政     |
| 研究部门 | 忍术、忍具、技术     |
| 情报部门 | 侦察、间谍、情报分析 |

玩家可以直接管理，也可以任命 NPC 负责。

任命之后，NPC 根据性格、能力、忠诚和利益自主执行职责。

### **5.4 自由切换身份**

这是本项目的重要特色，必须在架构设计阶段解决。

玩家拥有一个统一的 PlayerProfile，但可以持有多个控制权限。

例如：

**当前玩家**

# **青木·凛**

个人身份：上忍 · 青木忍族

**个人视角**

当前视角

管理个人修炼、任务、关系、装备与人生。

**忍族管理权限**

族长：青木·凛。管理成员、血统、资源与家族事务。

**忍村管理权限**

村务委员：管理部分行政、军事和资源事务。

同一角色可以拥有多重管理身份。切换视角不改变世界时间，也不重置其他角色的自主行为。

权限设计必须遵循：

1. 角色身份和管理权限分离。
2. 管理权限可以授予、撤销和继承。
3. 不具备权限时仍可以查看公开信息。
4. 切换视角不改变底层模拟结果。
5. 玩家可以将部分职责委托给 NPC。

如果玩家死亡，游戏可以选择继承人继续游戏，而不是强制结束整个世界。

## **六、完整 SRPG 战斗系统**

核心系统 P0

这是第二个必须优先完成的核心系统。

### **6.1 战斗基础规格**

| 项目         | 初期目标               |
| ------------ | ---------------------- |
| 战斗类型     | 回合制战棋             |
| 地图         | 方格网格               |
| 初始地图     | 10×10                  |
| 最大测试地图 | 20×20                  |
| 玩家初始队伍 | 4人                    |
| 常规队伍上限 | 6人                    |
| 普通敌人数量 | 4—8人                  |
| 行动模式     | 速度影响行动顺序       |
| 移动         | 自由网格移动           |
| 技能         | 范围、距离、方向判定   |
| 胜利条件     | 可配置目标             |
| 战斗结算     | 伤病、经验、资源、关系 |

### **6.2 战斗流程**

1

**战斗初始化**

地图、地形、单位、胜利条件

2

**行动顺序计算**

速度、状态、特殊效果

3

**玩家选择行动单位**

选择移动、攻击、技能或待机

4

**行动执行**

检查范围、消耗、命中和效果

5

**效果结算**

伤害、异常、连携、反击

6

**敌方 AI 行动**

根据战术和目标自主决策

7

**回合结束**

持续状态、查克拉恢复、胜负判断

### **6.3 行动机制**

建议每个单位每回合拥有：

- 一次移动机会。
- 一次主要行动机会。
- 若干被动触发机会。

主要行动包括：

- 普通攻击。
- 释放忍术。
- 使用忍具。
- 防御。
- 使用特殊能力。

移动与主要行动分开处理，但需要考虑技能是否允许移动后施放、施放后移动。

### **6.4 网格与寻路**

必须实现：

- 网格坐标系统。
- A*寻路。
- 移动范围计算。
- 技能射程计算。
- 技能范围预览。
- 地形移动成本。
- 单位阻挡。
- 高度差。
- 视线遮挡。
- 区域效果。
- 地形破坏与改变。

战斗逻辑不能直接依赖 Unity 场景中的 GameObject 位置。

应当使用独立的战斗数据模型，Unity 只负责显示和输入。

### **6.5 地形影响**

| 地形 | 移动影响       | 战斗影响       |
| ---- | -------------- | -------------- |
| 平地 | 正常           | 无特殊加成     |
| 森林 | 正常或略高消耗 | 隐蔽加成       |
| 山地 | 移动成本增加   | 高地优势       |
| 水域 | 移动受限       | 水属性技能增强 |
| 沼泽 | 移动成本增加   | 可能限制行动   |
| 岩壁 | 不可通行       | 阻挡视线       |
| 建筑 | 视情况通行     | 掩体与防御     |
| 焦土 | 正常           | 灼烧风险       |

### **6.6 战斗 AI**

敌方 AI 分成三个层次：

**战术层：**

判断本方整体策略，例如进攻、撤退、保护目标。

**单位层：**

决定每个忍者的目标、站位、技能和行动顺序。

**执行层：**

执行寻路、攻击、技能范围和效果判定。

AI 目标评分建议考虑：

- 击杀机会。
- 目标威胁。
- 自身生存。
- 队友保护。
- 技能组合。
- 任务目标。
- 查克拉消耗。

避免敌人只会寻找最近的单位进行攻击。

### **6.7 战斗表现**

需要将战斗数据与表现动画分离。

例如：

- 技能释放动作。
- 查克拉聚集。
- 投射物。
- 元素特效。
- 命中特效。
- 受击动作。
- 击退。
- 地形变化。
- 连携动画。
- 战斗镜头。

先确保伤害计算与战斗规则正确，再逐步提升动画和特效质量。

## **七、任务、探索与世界事件**

### **7.1 任务系统**

每个任务应该有统一的生命周期：

```
待发布 → 可接受 → 已分配 → 执行中 → 待结算 → 已完成 / 已失败
```

任务需要支持：

- 固定模板任务。
- 动态生成任务。
- 主线性质的世界事件。
- 玩家主动发起的行动。
- NPC 自主执行任务。

任务配置字段：

| 字段              | 说明     |
| ----------------- | -------- |
| MissionId         | 任务 ID  |
| MissionType       | 任务类型 |
| Rank              | 任务等级 |
| IssuerId          | 发布者   |
| TargetId          | 目标     |
| LocationId        | 地点     |
| AssignedUnits     | 执行人员 |
| Duration          | 预计时间 |
| Risk              | 风险值   |
| Rewards           | 奖励     |
| FailureConditions | 失败条件 |

### **7.2 探索系统**

地图探索应当产生：

- 资源发现。
- 隐藏遗迹。
- 特殊忍术卷轴。
- 稀有材料。
- 敌方据点。
- 失落忍族。
- 特殊人物。
- 随机遭遇。

探索可以分为自动探索与进入战棋场景两种。

### **7.3 随机事件系统**

所有随机事件都采用统一事件结构。

事件可以有：

- 触发条件。
- 发生概率。
- 参与角色。
- 影响势力。
- 玩家选项。
- 后续事件。
- 历史记录。

例如：

**事件：边境商队遇袭**

触发条件：边境地区安全度较低，且存在敌对势力活动。

玩家选项：

1. 派遣忍者追查。
2. 增加边境巡逻。
3. 与邻近忍村交涉。
4. 暂时不处理。

事件选择必须真正改变世界状态，而不只是显示一段文字。

## **八、经济、科技与外交系统**

### **8.1 经济系统**

采用独立经济实体：

- 个人资产。
- 忍族资产。
- 忍村财政。
- 国家财政。
- 商业组织资产。

每个实体都具有收入、支出、储备和债务。

禁止直接混用个人金钱与村庄财政。

### **8.2 科技研究**

研究方向：

| 科技树     | 研究内容           |
| ---------- | ------------------ |
| 忍术理论   | 忍术效率、技能开发 |
| 查克拉研究 | 容量、控制、恢复   |
| 医疗技术   | 治疗、恢复、疾病   |
| 忍具技术   | 装备与特殊工具     |
| 情报技术   | 侦察、反侦察       |
| 建筑技术   | 建筑效率、防御     |
| 战术理论   | 队伍指挥、战斗协同 |

### **8.3 外交系统**

势力关系采用数值和关系状态相结合。

关系数值建议范围：-100 至 +100。

- -100 至 -60：敌对。
- -59 至 -20：紧张。
- -19 至 +19：中立。
- +20 至 +59：友好。
- +60 至 +100：盟友。

外交行为包括：

- 结盟。
- 贸易。
- 联姻。
- 谈判。
- 威慑。
- 领土争端。
- 情报合作。
- 宣战。
- 停战。
- 和平协议。

关系变化必须有事件原因，不能每个月毫无依据地随机跳动。

## **九、UI与交互系统设计**

建议统一采用深色策略游戏风格，兼顾信息密度和视觉质感。

主要导航：

## **忍界模拟器**

主导航信息架构

#### **01**

**世界总览**

世界地图、国家、势力、重大事件

#### **02**

**个人角色**

属性、修炼、技能、装备、人生

#### **03**

**忍族管理**

成员、血统、家族关系、权力

#### **04**

**忍村管理**

建筑、财政、军事、行政

#### **05**

**任务中心**

任务发布、队伍配置、探索

#### **06**

**忍术研究**

忍术、科技、血统研究

#### **07**

**外交与战争**

势力关系、军事行动、战争

#### **08**

**历史档案**

人物传记、组织历史、战役

### **9.1 角色详情页**

采用多标签设计：

- 基本信息。
- 属性天赋。
- 修炼成长。
- 忍术技能。
- 装备忍具。
- 人际关系。
- 人生经历。
- 家族传承。

### **9.2 战斗 UI**

需要同时展示：

- 战场网格。
- 当前行动单位。
- 行动顺序。
- 生命与查克拉。
- 移动范围。
- 技能范围。
- 战斗日志。
- 目标与胜利条件。

### **9.3 时间控制**

全局时间控制栏固定在主界面：

- 暂停。
- 1倍。
- 2倍。
- 4倍。
- 8倍（可选）。

进入重要战斗、重大事件或需要玩家决策的情景时，可以暂停世界模拟。

# **十、技术架构与数据结构设计**

正式开发架构

考虑到项目使用 Unity，并且需要长期扩展大量角色、忍术、组织和动态事件，建议采用：

**Unity + C# + 模块化架构 + 数据驱动配置 + 确定性模拟。**

不要将世界模拟、角色成长、战斗逻辑和 UI 混在一起。

## **10.1 技术选型**

| 技术                  | 用途                   | 选择               |
| --------------------- | ---------------------- | ------------------ |
| Unity                 | 游戏引擎               | 保留               |
| C#                    | 游戏逻辑               | 必须               |
| ScriptableObject      | 静态配置               | 使用               |
| JSON                  | 存档和数据交换         | 使用               |
| SQLite                | 可选的历史和索引数据库 | 后期评估           |
| Tilemap / 自定义 Grid | SRPG 地图              | 使用               |
| UGUI / UI Toolkit     | 游戏 UI                | 统一选择一种主方案 |
| Unity Test Framework  | 自动化测试             | 必须               |
| Addressables          | 资源管理               | 后期引入           |

我建议首版不要过早引入 ECS、复杂分布式架构或外部数据库。

这个项目真正需要的是稳定、可测试、可扩展的模拟系统。

## **10.2 总体架构**

**Presentation Layer**

UI、地图渲染、动画、音效、交互

**Application Layer**

命令处理、权限验证、流程控制、状态协调

**Domain Layer**

角色、养成、忍术、忍族、忍村、战斗、世界规则

**Infrastructure Layer**

存档、配置加载、日志、随机数、资源管理

### **架构原则**

1. Domain 层不依赖 Unity 的 MonoBehaviour。
2. 战斗逻辑不直接修改 UI。
3. UI 通过命令请求改变游戏状态。
4. 所有重要状态变化都通过统一入口。
5. 系统间使用事件或接口通信。
6. 静态配置与动态存档数据分离。
7. 随机数使用可保存的 Seed 和随机状态。
8. 所有关键模拟结果都可以复现和测试。

## **10.3 推荐项目目录**

```
Assets/
└── Game/
    ├── Core/
    │   ├── Bootstrap/
    │   ├── GameTime/
    │   ├── EventBus/
    │   ├── Random/
    │   ├── Simulation/
    │   └── Common/
    │
    ├── Domain/
    │   ├── Characters/
    │   │   ├── Models/
    │   │   ├── Attributes/
    │   │   ├── Talents/
    │   │   ├── Growth/
    │   │   ├── Relationships/
    │   │   └── Lifecycle/
    │   │
    │   ├── NinjaArts/
    │   │   ├── Chakra/
    │   │   ├── Skills/
    │   │   ├── Bloodlines/
    │   │   └── Research/
    │   │
    │   ├── Battle/
    │   │   ├── Grid/
    │   │   ├── Units/
    │   │   ├── Turn/
    │   │   ├── Actions/
    │   │   ├── Skills/
    │   │   ├── Effects/
    │   │   ├── Pathfinding/
    │   │   └── AI/
    │   │
    │   ├── Clans/
    │   ├── Villages/
    │   ├── Factions/
    │   ├── Economy/
    │   ├── Missions/
    │   ├── Diplomacy/
    │   └── World/
    │
    ├── Application/
    │   ├── Commands/
    │   ├── Queries/
    │   ├── Permissions/
    │   ├── Services/
    │   └── Coordinators/
    │
    ├── Infrastructure/
    │   ├── Persistence/
    │   ├── Config/
    │   ├── Logging/
    │   └── Serialization/
    │
    ├── Presentation/
    │   ├── UI/
    │   ├── WorldMap/
    │   ├── BattleView/
    │   ├── CharacterView/
    │   ├── Animations/
    │   └── Effects/
    │
    ├── Content/
    │   ├── Characters/
    │   ├── Skills/
    │   ├── Talents/
    │   ├── Events/
    │   ├── Buildings/
    │   └── Maps/
    │
    ├── Tests/
    │   ├── EditMode/
    │   ├── PlayMode/
    │   ├── Simulation/
    │   └── Performance/
    │
    └── Documentation/
```

## **10.4 核心数据模型**

下面给出第一版必须建立的数据模型。

### **A. CharacterData**

角色核心数据。

```
[Serializable]
public class CharacterData
{
    public string Id;
    public string Name;

    public int BirthYear;
    public int Age;

    public CharacterAttributes Attributes;
    public CharacterTalents Talents;
    public CharacterGrowth Growth;

    public List<string> SkillIds;
    public List<string> EquipmentIds;

    public string ClanId;
    public string VillageId;

    public CharacterStatus Status;
    public PersonalityData Personality;

    public List<string> RelationshipIds;
    public List<string> HistoryIds;
}
```

注意：角色不能直接保存其他角色的完整对象，关系通过 ID 关联，避免循环引用和存档膨胀。

### **B. CharacterAttributes**

```
[Serializable]
public class CharacterAttributes
{
    public float Strength;
    public float Constitution;
    public float Speed;
    public float Intelligence;
    public float Perception;
    public float Willpower;
    public float Control;
    public float Dexterity;
    public float Endurance;
}
```

### **C. CharacterTalents**

```
[Serializable]
public class CharacterTalents
{
    public float NinjutsuPotential;
    public float TaijutsuPotential;
    public float GenjutsuPotential;

    public float ChakraPotential;
    public float LearningPotential;
    public float CombatPotential;

    public List<string> SpecialTalentIds;
}
```

### **D. SkillDefinition**

静态技能配置：

```
[CreateAssetMenu(menuName = "Ninja/Skill")]
public class SkillDefinition : ScriptableObject
{
    public string SkillId;
    public string SkillName;

    public SkillType Type;
    public ElementType Element;

    public int Rank;
    public int ChakraCost;
    public int Cooldown;

    public int MinRange;
    public int MaxRange;

    public AreaShape AreaShape;
    public List<SkillEffectData> Effects;
}
```

注意：运行时技能等级、熟练度、解锁状态需要保存在角色的动态数据中，不应该修改共享的 ScriptableObject。

### **E. ClanData**

```
[Serializable]
public class ClanData
{
    public string Id;
    public string Name;

    public string LeaderId;
    public string HeirId;

    public List<string> MemberIds;
    public List<string> ElderIds;

    public List<string> BloodlineIds;
    public List<string> SecretSkillIds;

    public int Wealth;
    public int Reputation;

    public List<string> FactionIds;
}
```

### **F. VillageData**

```
[Serializable]
public class VillageData
{
    public string Id;
    public string Name;

    public string CountryId;
    public string LeaderId;

    public List<string> ResidentIds;
    public List<string> ClanIds;
    public List<string> BuildingIds;

    public VillageEconomy Economy;
    public VillageMilitary Military;
    public VillageSecurity Security;
}
```

### **G. WorldData**

```
[Serializable]
public class WorldData
{
    public string WorldId;
    public int Seed;

    public long CurrentGameHour;
    public int WorldYear;

    public List<string> CountryIds;
    public List<string> VillageIds;
    public List<string> ClanIds;
    public List<string> FactionIds;

    public List<string> ActiveEventIds;
    public List<string> HistoryIds;
}
```

### **H. BattleState**

```
[Serializable]
public class BattleState
{
    public string BattleId;
    public string MapId;

    public int CurrentRound;
    public int CurrentTurnIndex;

    public List<BattleUnitData> Units;
    public List<BattleGridCellData> GridCells;

    public BattlePhase Phase;
    public BattleResult Result;
}
```

### **I. PlayerProfile**

这是自由切换身份的核心：

```
[Serializable]
public class PlayerProfile
{
    public string ControlledCharacterId;

    public List<string> ControlledClanIds;
    public List<string> ControlledVillageIds;

    public PlayerViewMode CurrentViewMode;

    public List<ManagementPermission> Permissions;
    public string SelectedEntityId;
}
```

不要将玩家视角和世界真实状态混为一谈。

玩家只是获得了对特定实体的管理权限，底层角色和组织仍然由同一套世界模拟系统运行。

## **10.5 数据库关系设计**

建议将世界核心数据抽象为以下关系：

\#chatgpt-mermaid-_r_520_{font-family:-apple-system-body,ui-sans-serif,-apple-system,system-ui,"Segoe UI",Helvetica,"Apple Color Emoji",Arial,sans-serif,"Segoe UI Emoji","Segoe UI Symbol";font-size:16px;fill:rgb(237, 237, 237);}@keyframes edge-animation-frame{from{stroke-dashoffset:0;}}@keyframes dash{to{stroke-dashoffset:0;}}#chatgpt-mermaid-_r_520_ .edge-animation-slow{stroke-dasharray:9,5!important;stroke-dashoffset:900;animation:dash 50s linear infinite;stroke-linecap:round;}#chatgpt-mermaid-_r_520_ .edge-animation-fast{stroke-dasharray:9,5!important;stroke-dashoffset:900;animation:dash 20s linear infinite;stroke-linecap:round;}#chatgpt-mermaid-_r_520_ .error-icon{fill:rgb(48, 48, 48);}#chatgpt-mermaid-_r_520_ .error-text{fill:rgb(237, 237, 237);stroke:rgb(237, 237, 237);}#chatgpt-mermaid-_r_520_ .edge-thickness-normal{stroke-width:1px;}#chatgpt-mermaid-_r_520_ .edge-thickness-thick{stroke-width:3.5px;}#chatgpt-mermaid-_r_520_ .edge-pattern-solid{stroke-dasharray:0;}#chatgpt-mermaid-_r_520_ .edge-thickness-invisible{stroke-width:0;fill:none;}#chatgpt-mermaid-_r_520_ .edge-pattern-dashed{stroke-dasharray:3;}#chatgpt-mermaid-_r_520_ .edge-pattern-dotted{stroke-dasharray:2;}#chatgpt-mermaid-_r_520_ .marker{fill:rgb(175, 175, 175);stroke:rgb(175, 175, 175);}#chatgpt-mermaid-_r_520_ .marker.cross{stroke:rgb(175, 175, 175);}#chatgpt-mermaid-_r_520_ svg{font-family:-apple-system-body,ui-sans-serif,-apple-system,system-ui,"Segoe UI",Helvetica,"Apple Color Emoji",Arial,sans-serif,"Segoe UI Emoji","Segoe UI Symbol";font-size:16px;}#chatgpt-mermaid-_r_520_ p{margin:0;}#chatgpt-mermaid-_r_520_ .entityBox{fill:rgb(9, 23, 44);stroke:rgb(31, 78, 148);}#chatgpt-mermaid-_r_520_ .relationshipLabelBox{fill:rgb(48, 48, 48);opacity:0.7;background-color:rgb(48, 48, 48);}#chatgpt-mermaid-_r_520_ .relationshipLabelBox rect{opacity:0.5;}#chatgpt-mermaid-_r_520_ .labelBkg{background-color:rgba(48, 48, 48, 0.5);}#chatgpt-mermaid-_r_520_ .edgeLabel{background-color:rgb(0, 0, 0);}#chatgpt-mermaid-_r_520_ .edgeLabel .label rect{fill:rgb(0, 0, 0);}#chatgpt-mermaid-_r_520_ .edgeLabel .label text{fill:rgb(237, 237, 237);}#chatgpt-mermaid-_r_520_ .edgeLabel .label{fill:rgb(31, 78, 148);font-size:14px;}#chatgpt-mermaid-_r_520_ .label{font-family:-apple-system-body,ui-sans-serif,-apple-system,system-ui,"Segoe UI",Helvetica,"Apple Color Emoji",Arial,sans-serif,"Segoe UI Emoji","Segoe UI Symbol";color:rgb(237, 237, 237);}#chatgpt-mermaid-_r_520_ .edge-pattern-dashed{stroke-dasharray:8,8;}#chatgpt-mermaid-_r_520_ .node rect,#chatgpt-mermaid-_r_520_ .node circle,#chatgpt-mermaid-_r_520_ .node ellipse,#chatgpt-mermaid-_r_520_ .node polygon{fill:rgb(9, 23, 44);stroke:rgb(31, 78, 148);stroke-width:1px;}#chatgpt-mermaid-_r_520_ .relationshipLine{stroke:rgb(175, 175, 175);stroke-width:1px;fill:none;}#chatgpt-mermaid-_r_520_ .marker{fill:none!important;stroke:rgb(175, 175, 175)!important;stroke-width:1;}#chatgpt-mermaid-_r_520_ [data-look=neo].labelBkg{background-color:rgba(48, 48, 48, 0.5);}#chatgpt-mermaid-_r_520_ .node .neo-node{stroke:rgb(31, 78, 148);}#chatgpt-mermaid-_r_520_ [data-look="neo"].node rect,#chatgpt-mermaid-_r_520_ [data-look="neo"].cluster rect,#chatgpt-mermaid-_r_520_ [data-look="neo"].node polygon{stroke:url(#chatgpt-mermaid-_r_520_-gradient);filter:drop-shadow( 1px 2px 2px rgba(185,185,185,1));}#chatgpt-mermaid-_r_520_ [data-look="neo"].swimlane.cluster rect{filter:none;}#chatgpt-mermaid-_r_520_ [data-look="neo"].node path{stroke:url(#chatgpt-mermaid-_r_520_-gradient);stroke-width:1px;}#chatgpt-mermaid-_r_520_ [data-look="neo"].node .outer-path{filter:drop-shadow( 1px 2px 2px rgba(185,185,185,1));}#chatgpt-mermaid-_r_520_ [data-look="neo"].node .neo-line path{stroke:rgb(31, 78, 148);filter:none;}#chatgpt-mermaid-_r_520_ [data-look="neo"].node circle{stroke:url(#chatgpt-mermaid-_r_520_-gradient);filter:drop-shadow( 1px 2px 2px rgba(185,185,185,1));}#chatgpt-mermaid-_r_520_ [data-look="neo"].node circle .state-start{fill:#000000;}#chatgpt-mermaid-_r_520_ [data-look="neo"].icon-shape .icon{fill:url(#chatgpt-mermaid-_r_520_-gradient);filter:drop-shadow( 1px 2px 2px rgba(185,185,185,1));}#chatgpt-mermaid-_r_520_ [data-look="neo"].icon-shape .icon-neo path{stroke:url(#chatgpt-mermaid-_r_520_-gradient);filter:drop-shadow( 1px 2px 2px rgba(185,185,185,1));}#chatgpt-mermaid-_r_520_ :root{--mermaid-font-family:-apple-system-body,ui-sans-serif,-apple-system,system-ui,"Segoe UI",Helvetica,"Apple Color Emoji",Arial,sans-serif,"Segoe UI Emoji","Segoe UI Symbol";}WORLDCOUNTRYVILLAGECLANCHARACTERCHARACTER_SKILLSKILLRELATIONSHIPHISTORY_EVENTBUILDINGWORLD_EVENTBATTLEBATTLE_UNITcontainsgovernshostscontainslearnsassignedparticipatesinvolvedownsgeneratescontainsparticipates

实际存档可以采用 JSON 分文件存储，关系通过唯一 ID 关联。

### **10.6 存档系统**

建议使用分层存档：

```
Saves/
└── World_001/
    ├── world.json
    ├── player.json
    ├── countries.json
    ├── villages.json
    ├── clans.json
    ├── characters/
    │   ├── 000001.json
    │   ├── 000002.json
    │   └── ...
    ├── battles/
    ├── history/
    └── metadata.json
```

必须支持：

- 自动存档。
- 手动存档。
- 多个存档槽。
- 存档版本号。
- 数据版本迁移。
- 加载完整性检查。
- 异常恢复。
- 随机数状态保存。
- 当前模拟任务保存。

重要：不能每小时重新序列化所有角色。

应该使用增量更新、脏数据标记和合理的自动存档周期。

## **10.7 世界模拟性能架构**

预计后期可能出现数千名角色、数十个组织和大量历史事件。

建议采用以下机制：

| 机制         | 解决的问题             |
| ------------ | ---------------------- |
| Tick 分级    | 避免所有系统频繁更新   |
| 增量模拟     | 只计算发生变化的实体   |
| 事件队列     | 避免重复检查无关事件   |
| 区域模拟     | 降低远距离地区的计算量 |
| 数据缓存     | 减少重复属性计算       |
| 对象 ID 索引 | 加快实体查找           |
| 历史归档     | 避免历史数据无限膨胀   |
| 后台批处理   | 分散大量 NPC 计算      |

**一个特别重要的设计：世界模拟必须可以脱离画面运行。**

即使玩家当前没有打开角色界面、地图界面或战斗界面，世界仍然应该按照规则持续演化。

# **十一、核心游戏规则与平衡设计**

游戏系统很多，如果没有统一的规则，很容易出现属性膨胀、经济崩溃和 NPC 行为异常。

因此必须先建立全局规则。

## **11.1 实力评价体系**

建议建立忍者综合实力评级：

| 评级 | 实力定位   |
| ---- | ---------- |
| F    | 普通学员   |
| E    | 初级忍者   |
| D    | 合格忍者   |
| C    | 优秀忍者   |
| B    | 精英忍者   |
| A    | 顶尖忍者   |
| S    | 超规格强者 |
| SS   | 时代级强者 |
| SSS  | 传说级强者 |

实力评价不能只看等级。

应该综合：

- 基础属性。
- 忍术质量。
- 技能熟练度。
- 战斗经验。
- 装备。
- 战术意识。
- 团队配合。

并且实力评级只用于辅助展示，实际战斗必须使用详细数值。

## **11.2 战斗伤害公式**

第一版可以采用可调参数的基础公式：

\[ D = \max(D_{\min}, A \times M - R \times K) \]

其中：

- \(A\)：攻击属性。
- \(M\)：技能倍率。
- \(R\)：对应防御属性。
- \(K\)：防御系数。

最终伤害还需要考虑：

- 属性加成。
- 暴击。
- 地形。
- 异常状态。
- 技能熟练度。
- 护盾。
- 随机浮动。

所有参数集中在 BattleBalanceConfig，不要分散写死在技能脚本中。

## **11.3 经济平衡**

需要防止：

- 玩家无限囤积资源。
- 忍村收入远超支出。
- 建筑升级没有成本。
- 高级忍者工资无法维持。
- 战争没有经济代价。
- 贸易完全没有风险。

建立每月财政报表，展示收入、支出和净资产变化。

## **11.4 NPC 数量与性能平衡**

建议分三档测试：

| 测试规模 | 角色数量 | 目标     |
| -------- | -------- | -------- |
| 基础     | 500      | 开发调试 |
| 标准     | 3000     | 正常游玩 |
| 压力     | 10000    | 性能边界 |

以上是目标测试规模，不代表目前已经验证可以达到。

# **十二、开发任务拆解与执行路线**

最重要的实施部分

我建议采用 8 个开发阶段。

原则是：每个阶段都必须形成一个可运行、可测试、可验收的版本。

不要让 Antigravity 一次性生成所有系统。

## **阶段总览**

| 阶段 | 内容               | 优先级 |
| ---- | ------------------ | ------ |
| P0   | 项目基础设施       | 必须   |
| P1   | 角色生成与养成     | 必须   |
| P2   | 忍术与查克拉       | 必须   |
| P3   | SRPG战斗           | 必须   |
| P4   | 任务与世界时间     | 必须   |
| P5   | 忍族与忍村经营     | 高     |
| P6   | 动态忍界与外交战争 | 高     |
| P7   | 内容扩展与品质打磨 | 后期   |

## **P0：项目基础设施**

第一开发阶段

任务清单：

- 检查现有 Unity 项目结构。
- 建立模块化代码目录。
- 建立基础 ID 系统。
- 建立配置加载系统。
- 建立统一事件系统。
- 建立游戏时间系统。
- 建立随机数管理系统。
- 建立存档框架。
- 建立日志系统。
- 建立 EditMode 测试框架。
- 建立 PlayMode 测试框架。
- 建立项目开发文档。

验收：

能够启动游戏、生成一个测试世界、推进游戏时间、保存和加载世界，并确保 Seed 可以复现相同的初始生成结果。

## **P1：角色生成与养成**

任务清单：

- 角色基础数据。
- 属性系统。
- 十级天赋系统。
- 性格系统。
- 血统基础系统。
- 角色随机生成器。
- 人物年龄与生命周期。
- 修炼队列。
- 修炼收益计算。
- 角色状态系统。
- 人际关系系统。
- 人物传记系统。
- 角色管理 UI。

验收：

可以随机生成100名具有不同属性、天赋、性格和背景的忍者，并且让他们进行长期修炼，产生不同成长结果。

## **P2：忍术与查克拉**

任务清单：

- 查克拉资源系统。
- 五种属性系统。
- 忍术定义。
- 技能解锁机制。
- 忍术学习。
- 熟练度成长。
- 忍术效果系统。
- 异常状态系统。
- 忍术研究。
- 血统与特殊能力接口。

验收：

可以创建、学习、升级和释放不同忍术，并且忍术效果真正受到角色能力影响。

## **P3：SRPG 战斗**

任务清单：

- 网格地图。
- 网格寻路。
- 单位占位。
- 移动范围计算。
- 行动顺序。
- 普通攻击。
- 忍术施放。
- 技能范围判定。
- 伤害计算。
- 异常状态。
- 地形效果。
- 敌方战斗 AI。
- 战斗结算。
- 战斗 UI。
- 战斗动画与特效。

验收：

能够完成完整的 4v4 战斗，支持移动、攻击、技能、地形、状态效果和胜负结算。

## **P4：任务与时间**

任务清单：

- 任务模板。
- 动态任务生成。
- 人员分配。
- 任务进度。
- 风险判定。
- 任务奖励。
- 世界时间推进。
- 定时事件。
- NPC 自主行动。
- 任务历史记录。

验收：

玩家可以派遣忍者执行任务，其他 NPC 也会自主接受任务，世界可以在没有玩家直接操作时持续运行。

## **P5：忍族与忍村经营**

任务清单：

- 忍族数据。
- 忍族成员关系。
- 家族继承。
- 家族血统。
- 家族派系。
- 忍村数据。
- 建筑建设。
- 资源生产。
- 财政管理。
- 人才分配。
- 部门管理。
- NPC 管理者 AI。
- 玩家身份切换。
- 权限管理 UI。

验收：

可以创建和经营忍族、忍村，并且可以在个人、族长、村庄管理视角之间切换。

## **P6：动态忍界**

任务清单：

- 世界地图。
- 国家系统。
- 势力系统。
- 外交关系。
- 贸易系统。
- 领土争夺。
- 战争模拟。
- 多方势力 AI。
- 世界事件。
- 人口迁移。
- 人物世代传承。
- 世界历史。
- 历史档案 UI。

验收：

创建一个世界后，让其自主运行数年，能够产生势力变化、战争、人物成长、忍族兴衰和历史事件。

## **P7：完整内容与品质打磨**

任务清单：

- 丰富忍术库。
- 特殊血统。
- 特殊修炼。
- 通灵兽。
- 特殊组织。
- 叛忍体系。
- 高级战斗特效。
- 战场环境效果。
- 角色头像与立绘。
- 动态地图表现。
- 音效与音乐。
- 存档兼容性。
- 性能优化。
- 完整游戏测试。

验收：

形成可持续游玩、可存档继承、具有长期发展空间的完整游戏版本。

# **十三、Antigravity 开发执行规范**

## **13.1 模型分工**

| 工作         | 使用模型       |
| ------------ | -------------- |
| 系统架构设计 | 强推理模型     |
| 数据结构设计 | 强推理模型     |
| 系统依赖分析 | 强推理模型     |
| 复杂问题诊断 | 强推理模型     |
| C# 代码实现  | 高效率执行模型 |
| UI 页面实现  | 高效率执行模型 |
| 批量配置生成 | 高效率执行模型 |
| 单元测试编写 | 高效率执行模型 |
| 最终代码审查 | 强推理模型     |

建议保持你此前采用的规划模型与执行模型分工：规划模型负责方案与审查，执行模型负责具体实现。

## **13.2 必须建立的项目文档**

在 Unity 项目根目录创建：

```
Documentation/
├── GDD/
│   ├── GameDesignDocument.md
│   ├── WorldDesign.md
│   ├── CharacterSystem.md
│   ├── NinjaArtsSystem.md
│   ├── BattleSystem.md
│   ├── ClanSystem.md
│   ├── VillageSystem.md
│   └── WorldSimulation.md
│
├── Architecture/
│   ├── ArchitectureOverview.md
│   ├── DataModel.md
│   ├── EventDefinitions.md
│   ├── SaveSystem.md
│   └── CodingStandards.md
│
├── Development/
│   ├── DevelopmentRoadmap.md
│   ├── TaskBoard.md
│   ├── CompletedTasks.md
│   └── KnownIssues.md
│
└── Changelog.md
```

这些文档应该成为 Antigravity 每次开发前的项目知识来源。

每次完成一个系统，都必须同步更新对应文档。

## **13.3 项目开发总提示词**

下面这份提示词建议作为 Antigravity 的项目级初始指令。

# 《忍界模拟器》项目总开发指令

你现在是本项目的首席游戏架构师、Unity技术负责人和高级游戏系统开发工程师。

## 一、项目定位

项目名称：忍界模拟器。

游戏类型：

- 沙盒模拟经营
- 深度角色养成
- 忍族与忍村管理
- 回合制战棋SRPG
- 动态世界模拟
- 人物关系与世代传承

世界观：原创忍界，借鉴忍者文化、查克拉、忍术、忍族和忍村等题材设计，但不直接复制现有作品受保护的角色、组织、专有术式和视觉资产。

玩家可以自由切换：

1. 个人忍者视角
2. 忍族族长视角
3. 忍村管理视角

战斗采用完整网格战棋SRPG，支持自由移动、地形、技能范围、属性效果、状态效果和敌方战术AI。

## 二、技术要求

使用Unity与C#。

采用模块化、数据驱动、可测试的架构。

要求：

- Domain与Unity表现层分离。
- ScriptableObject管理静态配置。
- JSON管理动态存档。
- 统一实体ID。
- 统一事件系统。
- 统一游戏时间系统。
- 统一随机数管理。
- 统一存档版本管理。
- 独立的战斗计算模块。
- 独立的世界模拟模块。
- 自动化测试覆盖核心规则。

## 三、最高开发原则

1. 首先检查现有项目，禁止未经分析直接重构。
2. 不得随意删除、覆盖或破坏已有功能。
3. 不得重复创建已经存在的系统。
4. 不得使用临时假数据冒充完整功能。
5. 不得只实现UI而没有真实数据逻辑。
6. 不得把所有逻辑写入一个Manager。
7. 不得让UI直接修改底层游戏数据。
8. 所有重要系统必须具有测试。
9. 所有重要数据结构必须具有明确的职责。
10. 所有阶段完成后必须运行测试并输出结果。

## 四、开发流程

每项开发任务必须经过以下步骤：

第一步：阅读项目文档和相关源代码。

第二步：分析现有系统与依赖关系。

第三步：制定实施方案，明确：

- 修改哪些文件
- 新增哪些文件
- 影响哪些系统
- 数据如何流动
- 如何兼容现有功能
- 如何测试

第四步：等待任务计划确认后开始执行复杂架构变更。

第五步：分模块实施，不要一次性大规模修改。

第六步：运行编译检查和自动化测试。

第七步：检查是否存在功能回归。

第八步：更新开发文档、任务状态和变更记录。

## 五、质量要求

代码必须：

- 结构清晰
- 命名规范
- 低耦合
- 高内聚
- 可扩展
- 可测试
- 有必要的注释
- 不存在明显重复逻辑
- 不存在无意义的硬编码

所有功能必须具有真实、完整的运行逻辑。

## 六、任务执行规则

一次只实施一个明确的开发阶段或子模块。

不得为了追求开发速度牺牲架构质量。

当发现需求冲突、数据模型冲突或架构问题时，必须先报告问题及解决方案。

每次任务完成后输出：

1. 完成内容
2. 修改文件
3. 新增文件
4. 核心实现说明
5. 测试结果
6. 遗留问题
7. 下一步任务建议

## 七、项目长期目标

最终形成一个完整的原创忍界模拟世界：

数千名角色能够独立生活、成长、修炼、建立关系、组成忍族、加入忍村、执行任务、参与战斗、经历战争、繁衍传承。

所有忍村和势力能够自主发展。

玩家能够以不同身份参与世界，并通过自己的选择影响忍界历史。

不要把游戏开发成只有界面和数值的展示型项目。

最终目标是真正可运行、可模拟、可持续扩展的沙盒游戏。