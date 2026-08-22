# BlackSoul 类魂项目架构与 12 周每日推进计划

## 0. 这份计划解决什么问题

参考教程：

- Bilibili 合集：[使用 Unity 复刻黑暗之魂 DarkSouls 教程](https://www.bilibili.com/video/BV1Fu411r7W7)
- 可公开检索到的原作者课程索引：[Create “Dark Souls” In Unity](https://sebastiangravescom.wordpress.com/create-dark-souls-in-unity/)

合集覆盖移动、相机、翻滚、冲刺、武器、连招、伤害、体力、物品、背包、锁定、AI、法术、背刺、弹反、Boss、装备、异常状态、弓箭、升级、UI、篝火和高级 AI，适合作为功能参考清单。但“跟着视频逐集堆功能”不等于工程架构：教程为了即时演示，往往允许组件直接互相查找、数据写在 MonoBehaviour、动画事件直接触发业务、UI 读取角色内部字段。小项目能跑，功能增多后会很难改。

本计划采用两条并行主线：

1. **学习线**：每天只引入少量概念，新人能看到明确结果。
2. **产品线**：从第一周就建立边界、测试、数据和版本管理，避免后期整体重写。

计划目标不是完整复制《黑暗之魂》，而是在 12 周内完成一个可玩的 15～25 分钟垂直切片：一名玩家、三种近战武器、三类普通敌人、一名 Boss、一处篝火、一小段连通关卡、基础装备/消耗品/升级/存档，以及可稳定构建的 Windows Demo。

## 1. 教程内容应该怎样重新分组

教程按“新功能出现的顺序”展开；工程应按“职责和变化原因”分组。

| 教程功能簇 | 长期模块 | 不应该放在哪里 |
|---|---|---|
| 移动、冲刺、翻滚、跳跃、下落 | `Character` | 不放进 InputHandler 或 AnimatorHandler |
| 相机、碰撞、锁定、目标切换 | `Camera` + `Targeting` | 不让相机直接决定角色伤害逻辑 |
| 轻/重攻击、连招、双持、蓄力、跑攻 | `Combat` + `Actions` | 不把连招规则硬编码在动画事件中 |
| 血量、体力、专注、韧性、毒 | `Stats` + `StatusEffects` | 不由 UI 保存真实数值 |
| 武器、护甲、道具、快捷栏 | `Items` + `Inventory` + `Equipment` | 不让 ScriptableObject 保存运行时数量 |
| 敌人感知、寻路、攻击、伏击 | `AI` | 不用一个超大 EnemyManager 包办所有状态 |
| 背刺、弹反、处决、格挡破防 | `Combat/Reactions` | 不依赖字符串查找对象 |
| Boss 血条、雾门、阶段 | `Encounters` | 不让 Boss UI 控制 Boss 生命周期 |
| 篝火、灵魂、升级、死亡 | `Progression` + `Save` | 不把持久状态留在场景对象中 |
| HUD、背包、装备、弹窗 | `Presentation/UI` | UI 不直接修改 Domain 数据 |
| 音效、血迹、武器拖尾 | `Presentation/VFX` | 视觉效果不决定命中结果 |

## 2. 建议的工程架构

### 2.1 依赖方向

```text
Bootstrap / Composition Root
              │ 创建并连接
              ▼
Gameplay Facades / Application Services
       │          │          │
       ▼          ▼          ▼
 Character      Combat      Inventory      AI
       └──────────┬────────────┘            │
                  ▼                         │
          Domain：Stats / Items / Rules ◄───┘
                  ▲
                  │ 只通过接口、事件、只读模型
 Presentation：Animator / UI / Audio / VFX / Camera
                  │
 Infrastructure：Unity Input / Physics / NavMesh / Save IO
```

最重要的规则：

- Domain 不引用场景、Animator、Input System 或 UI。
- 输入发出“意图”，例如 `MoveIntent`、`DodgeRequested`，不直接播放动画。
- 战斗系统产生 `DamageResult`，表现层根据结果播放受击、音效和血迹。
- ScriptableObject 保存设计数据；普通 C# 对象保存运行时状态。
- 跨模块用小接口、命令或事件，不用 `FindObjectOfType` 和公共可写字段串联。
- 只有 Bootstrap/Installer 知道具体实现并负责组装引用。

### 2.2 推荐目录

```text
Assets/BlackSoul/
├─ Runtime/
│  ├─ Bootstrap/
│  ├─ Common/
│  ├─ Input/
│  ├─ Character/
│  │  ├─ Domain/
│  │  ├─ Application/
│  │  └─ Unity/
│  ├─ Combat/
│  ├─ Stats/
│  ├─ Items/
│  ├─ Inventory/
│  ├─ Equipment/
│  ├─ Targeting/
│  ├─ AI/
│  ├─ Encounters/
│  ├─ Progression/
│  ├─ Save/
│  └─ Presentation/
├─ Editor/
├─ Tests/
│  ├─ EditMode/
│  └─ PlayMode/
├─ Content/
│  ├─ Characters/
│  ├─ Items/
│  ├─ Enemies/
│  ├─ Levels/
│  ├─ UI/
│  └─ Audio/
└─ ThirdParty/
```

不要第一天就移动现有全部资源。先创建新根目录，新代码按新结构生长；旧代码放在 `Assets/Scripts`，通过适配器逐步替换。每次迁移一个可验证功能，避免一次性大爆炸重构。

### 2.3 Assembly Definition 边界

建议最终形成：

```text
BlackSoul.Domain             # 纯 C# 规则，尽量不依赖 UnityEngine
BlackSoul.Gameplay           # Character/Combat/AI 等运行时用例
BlackSoul.Presentation       # Animator、UI、Audio、VFX、Camera
BlackSoul.Infrastructure     # Input System、Physics、NavMesh、存档
BlackSoul.Bootstrap          # 组装上述模块
BlackSoul.Editor
BlackSoul.Tests.EditMode
BlackSoul.Tests.PlayMode
```

新人阶段不要拆成几十个 asmdef。上面 7 个已经足够表达依赖方向；模块成熟后再细分。

## 3. 核心数据与运行时模型

### 3.1 ScriptableObject 只保存定义

建议的数据资产：

- `WeaponDefinition`：ID、名称、图标、模型、动作集合、基础伤害、体力消耗、重量。
- `ArmorDefinition`：部位、防御、抗性、重量、Prefab。
- `ConsumableDefinition`：最大堆叠、使用动作、效果定义。
- `AttackDefinition`：伤害倍率、体力成本、命中阶段、冲量、攻击类型。
- `EnemyDefinition`：基础属性、感知距离、动作集合、掉落表。
- `StatusEffectDefinition`：累积阈值、持续时间、周期效果、互斥规则。
- `LevelProgressionTable`：等级成本和属性成长。

每个定义都需要稳定且不可随重命名变化的 `string Id`。保存文件只记录 ID 和运行时数值，不直接序列化场景引用。

错误示例：把“当前耐久、背包数量、当前血量”写回 WeaponDefinition。这样所有使用同一资产的实例会共享并污染状态。

### 3.2 运行时状态

建议使用普通 C# 类型：

```text
CharacterState
├─ StatsRuntime
├─ EquipmentRuntime
├─ InventoryRuntime
├─ ActionState
└─ StatusEffectRuntime[]
```

关键值只允许一个权威写入者。例如生命值只能由 `Health`/`StatsRuntime` 修改，UI 只能订阅读取。

### 3.3 行为状态与动作系统

不要用一堆互相冲突的 Bool：`isRolling`、`isAttacking`、`isUsingItem`、`isJumping`、`isDead`。

推荐两层状态：

- **生命/移动状态**：Grounded、Airborne、Staggered、Dead。
- **当前动作**：Idle、Dodge、Sprint、Attack、Block、UseItem、Interact。

动作接口至少包含：

```text
CanStart(context)
Start(context)
Tick(context, deltaTime)
Cancel(reason)
Complete()
```

动作通过统一的资源成本、互斥标签和取消窗口控制。动画事件只通知“攻击窗口开始/结束”“动作完成”，最终规则仍由动作系统决定。

### 3.4 战斗管线

```text
输入请求攻击
  → ActionScheduler 验证状态和体力
  → AttackAction 选择 AttackDefinition
  → Animator 播放表现
  → HitboxWindow 开启
  → HitResolver 去重并生成 HitRequest
  → DamageCalculator 计算结果
  → Health/Poise/Status 接收结果
  → CombatEvent 发布
  → Animator、UI、Audio、VFX 分别响应
```

`DamageResult` 应包含攻击者、受击者、原始值、最终值、伤害类型、是否格挡、是否招架、是否破防、冲击/韧性伤害和死亡结果。以后加暴击、抗性、友伤时不必重写整个接口。

## 4. 新人每日工作方式

每天建议投入 2～4 小时，固定节奏：

1. 15 分钟：拉取/检查 Git，读当天目标和相关代码。
2. 30～60 分钟：观看对应教程片段，只记录概念、资源和可见行为。
3. 60～120 分钟：按本项目架构实现，不逐字照抄。
4. 20～40 分钟：测试正常、边界和失败路径。
5. 15 分钟：更新 DevLog，提交一个可回退的 commit。

每日完成定义（Definition of Done）：

- Console 无新增 Error/Exception；
- 有一个可以在 Play Mode 复现的结果；
- 至少验证一个正常路径和一个边界条件；
- 新增配置有 Tooltip 或文档；
- 不留下无法解释的 public 字段和魔法字符串；
- 更新 `Docs/DEVLOG.md`；
- Commit 信息描述结果，而不是“update”。

## 5. 12 周、84 天推进计划

### 第 1 周：工程地基与现有原型稳定化

目标：任何新人都能打开、运行、构建，并能解释输入到移动的完整链路。

**Day 1 — 建立基线**

- 创建开发分支；记录当前 Unity 版本、Package、场景和 Console 状态。
- 把 `SampleScene` 加入 Build Settings，完成一次本地 Windows Development Build。
- 建立 `Docs/DEVLOG.md`、Bug 模板和每日验收格式。
- 验收：新 clone 按 README 能进入可玩场景。

**Day 2 — 目录与程序集**

- 创建 `Assets/BlackSoul` 新目录结构。
- 先建立 Domain、Gameplay、Presentation、Infrastructure、Bootstrap asmdef 空边界。
- 不迁移旧资源，只写依赖说明。
- 验收：程序集编译且没有循环引用。

**Day 3 — 输入意图层**

- 定义 `IPlayerInputSource` 与只读 `PlayerInputFrame`。
- 用 Input System Adapter 包装现有 inputactions。
- 加 `performed/canceled` 对称处理和设备无关命名。
- 验收：禁用/启用角色不会重复订阅或残留输入。

**Day 4 — 移动重构**

- 将输入采集留在 Update，将 Rigidbody 操作移到 FixedUpdate。
- 引入 `CharacterMotor`，集中处理速度和旋转。
- 开启并比较 Rigidbody Interpolation。
- 验收：30/60/144 FPS 下移动距离近似一致。

**Day 5 — 地面检测**

- 使用 CapsuleCast/SphereCast 建立 GroundProbe。
- 输出 Grounded、GroundNormal、SlopeAngle。
- 正确处理斜坡投影和离地状态。
- 验收：平地、斜坡、台阶边缘不产生明显漂浮。

**Day 6 — 相机稳定化**

- 去除单例 Awake 顺序依赖，改为序列化或 Bootstrap 注入。
- LayerMask 改为 Inspector 配置。
- 区分鼠标 Delta 和手柄 Stick 灵敏度。
- 验收：低帧率、遮挡、贴墙和快速转向均不抖动/穿墙。

**Day 7 — 周验收与重构**

- 写移动/地面纯逻辑 EditMode 测试。
- 清理命名、注释与未使用字段。
- 录制 1 分钟基线视频并打 `milestone/week-01` Tag。
- 验收：完成“走、转、相机避障、可构建”的最小切片。

### 第 2 周：角色动作、体力、冲刺与翻滚

目标：得到类魂操作的第一版手感闭环。

**Day 8**：建立 `ActionScheduler`、动作互斥和取消原因；Idle 作为默认动作。  
**Day 9**：实现 SprintAction，定义启动、持续、停止条件。  
**Day 10**：建立 `StatValue` 与 Stamina，支持消耗、锁定恢复、延迟恢复。  
**Day 11**：实现 DodgeAction 和方向选择，不先做无敌帧。  
**Day 12**：用动画事件/StateMachineBehaviour 发送 Dodge 完成信号，禁止业务写死动画时长。  
**Day 13**：增加无敌窗口 `InvulnerabilityWindow`，受击查询统一接口。  
**Day 14**：手感日：冲刺转向、翻滚距离、体力成本；补测试并制作调参表。

周验收：体力不足不能翻滚；翻滚期间的指定窗口免伤；所有动作能正常完成或取消，不会把角色卡死。

### 第 3 周：生命、武器数据与基础攻击

目标：玩家可以装备一把武器，对训练假人造成一次可靠伤害。

**Day 15**：实现 Health/Stamina/Poise 三个运行时属性和变化事件。  
**Day 16**：建立 WeaponDefinition、AttackDefinition 与稳定 ID 校验。  
**Day 17**：建立右手武器挂点和 EquipmentRuntime；装备/卸载由一个服务负责。  
**Day 18**：实现 LightAttackAction，动画和规则解耦。  
**Day 19**：实现 HitboxWindow 与每次挥击的命中去重集合。  
**Day 20**：实现 HitRequest、DamageCalculator、DamageResult。  
**Day 21**：制作训练假人、伤害日志和 EditMode 伤害计算测试。

周验收：一把剑可装备、攻击、命中；一次挥击不会对同一目标重复伤害；伤害计算可脱离场景测试。

### 第 4 周：连招、重击、受击与死亡

目标：完成玩家战斗最小闭环。

**Day 22**：实现输入缓冲 InputBuffer，保存带过期时间的动作请求。  
**Day 23**：为 AttackDefinition 增加 ComboNext 与接受输入窗口。  
**Day 24**：实现两到三段轻攻击连招。  
**Day 25**：实现 HeavyAttackAction 与不同体力/伤害倍率。  
**Day 26**：实现受击 ReactionResolver：普通硬直、重硬直、霸体。  
**Day 27**：实现死亡状态，关闭输入/碰撞/锁定并播放表现。  
**Day 28**：PlayMode 测试攻击取消、连按、体力耗尽、死亡中再次受击。

周验收：完整经历“输入攻击 → 命中 → 扣血 → 受击 → 死亡”，且每层职责可在代码中指出。

### 第 5 周：锁定、格挡、招架和处决

目标：建立类魂战斗的空间关系与防御选择。

**Day 29**：Targetable 接口和候选目标注册表。  
**Day 30**：按距离、屏幕夹角、遮挡评分选目标。  
**Day 31**：锁定相机、角色朝向和左右切换目标。  
**Day 32**：BlockAction、格挡角度和体力伤害。  
**Day 33**：GuardBreak 与破防反应。  
**Day 34**：ParryWindow、RiposteOpportunity 和一次性消费。  
**Day 35**：背刺/处决位置校验与双方同步，处理目标死亡和中途取消。

周验收：锁定不会穿墙选敌；格挡消耗体力；招架窗口外失败；处决不会复制伤害或留下双方卡死。

### 第 6 周：敌人 AI 状态机

目标：一个敌人可以感知、追击、攻击、失去目标并返回。

**Day 36**：建立 AI Brain 与显式 State 接口，禁止 switch 巨型脚本。  
**Day 37**：感知系统：视距、视角、遮挡、听觉事件。  
**Day 38**：NavMesh 移动适配器和停止距离。  
**Day 39**：Idle/Patrol/Investigate 状态。  
**Day 40**：Chase/ReturnHome 状态和脱战规则。  
**Day 41**：CombatDecision 根据距离、角度、冷却选择攻击。  
**Day 42**：AI Debug Overlay/Gizmo；测试目标消失、死亡、不可达路径。

周验收：敌人行为可以用状态图解释；没有每帧随机选动作；目标丢失后能稳定回家。

### 第 7 周：物品、背包、装备与快捷栏

目标：数据驱动地持有、装备和使用物品。

**Day 43**：ItemDefinition 基类/组合模型与 ItemDatabase ID 索引。  
**Day 44**：InventoryRuntime：堆叠、容量、添加/移除原子操作。  
**Day 45**：拾取物和交互接口；失败时不销毁世界物品。  
**Day 46**：左右手装备槽与武器模型切换。  
**Day 47**：护甲四部位和属性聚合，不先做复杂换装 UI。  
**Day 48**：快捷栏与 ConsumableAction；数量消耗在动作成功点发生。  
**Day 49**：测试重复 ID、满背包、最后一个消耗品、战斗中换装限制。

周验收：捡起武器、装备、攻击、使用治疗瓶的整个数据链无 UI 也能运行。

### 第 8 周：UI 与反馈

目标：UI 是状态的投影，而不是游戏规则的拥有者。

**Day 50**：HUD Presenter 订阅 Health/Stamina/Focus，不在 Update 轮询。  
**Day 51**：平滑血条、受伤延迟条和体力恢复反馈。  
**Day 52**：快捷栏、数量、当前武器图标。  
**Day 53**：背包列表虚拟化/复用，ViewModel 提供排序数据。  
**Day 54**：装备界面和变更前后属性预览。  
**Day 55**：交互提示、拾取弹窗、错误提示队列。  
**Day 56**：键鼠/手柄导航、焦点恢复、暂停时输入映射切换。

周验收：关闭 UI 后 Gameplay 仍完整；UI 打开时不会把攻击输入泄漏给角色；手柄可完成基本装备流程。

### 第 9 周：进度、灵魂、升级、篝火与存档

目标：建立可重复游玩的死亡—恢复循环。

**Day 57**：SoulCurrency 与敌人奖励，处理重复死亡事件。  
**Day 58**：LevelProgressionTable 和升级预览/确认事务。  
**Day 59**：Bonfire 交互、检查点和恢复规则。  
**Day 60**：玩家死亡、复活、敌人重置的流程协调器。  
**Day 61**：定义版本化 SaveData DTO，禁止直接 JsonUtility 序列化 MonoBehaviour。  
**Day 62**：原子写入：临时文件、替换、备份和损坏回退。  
**Day 63**：Round-trip 测试：装备、物品、属性、篝火、灵魂保存并恢复。

周验收：退出游戏再进入能恢复权威数据；存档损坏有清晰错误和备份；场景引用不进入存档。

### 第 10 周：关卡、遭遇与 Boss

目标：形成 15～25 分钟垂直切片关卡。

**Day 64**：灰盒关卡：起点、捷径、篝火、Boss 门和返回路线。  
**Day 65**：EncounterController 管理敌群激活/重置。  
**Day 66**：雾门只表达通行状态，不直接控制 Boss AI。  
**Day 67**：Boss 定义、阶段条件和攻击集合。  
**Day 68**：Boss Phase 1：三种清晰可读的攻击。  
**Day 69**：Phase 2：基于阈值切换，不在 Update 重复触发。  
**Day 70**：Boss 血条、入场/死亡事件、失败重试和奖励一次性发放。

周验收：从篝火进入 Boss、死亡复活、再次挑战、击杀获奖的完整循环可重复运行。

### 第 11 周：状态效果、远程、音频与 VFX

目标：增加内容宽度，但继续复用既有管线。

**Day 71**：StatusEffectRuntime 与 Build-up/Threshold 模型。  
**Day 72**：毒：累积、触发、周期伤害、解除和 UI。  
**Day 73**：投掷物公共接口；火焰壶复用 ItemAction 与 DamageResult。  
**Day 74**：弓箭瞄准、Projectile、表面命中，不另造一套伤害系统。  
**Day 75**：AudioEvent 数据、空间音效和并发限制。  
**Day 76**：VFX/Decal/WeaponTrail 对象池。  
**Day 77**：性能采样：GC Alloc、Physics、Animator、AI；建立基准表。

周验收：毒、火焰壶和弓箭全部通过同一伤害/状态事件；战斗中无明显每帧 GC 峰值。

### 第 12 周：质量、构建与交付

目标：把“能演示”变成“别人能稳定游玩和继续开发”。

**Day 78**：全流程 Bug Bash，按 Blocker/Critical/Major/Minor 分级。  
**Day 79**：修复状态卡死、重复奖励、存档损坏等 Critical 问题。  
**Day 80**：输入重绑定、音量、画面和辅助选项的最小设置页。  
**Day 81**：构建自动检查：场景清单、缺失引用、重复 ID、Addressable/资源规则（若使用）。  
**Day 82**：制作 Release Build，清洁机器烟雾测试。  
**Day 83**：完善 README、架构决策记录、模块图、扩展教程和已知问题。  
**Day 84**：发布候选版、回顾 12 周指标、冻结范围并规划下一版本。

最终验收：另一位没有参与开发的人，只阅读文档即可 clone、打开、构建、完成 Demo，并能按一个示例新增武器或敌人而不修改核心框架。

## 6. 每周交付物模板

每周五或 Day 7 输出：

```markdown
# Week NN Review

## 本周玩家可见成果
- ...

## 架构变化
- 新增模块/接口：...
- 依赖方向：...

## 验收结果
- [ ] Development Build
- [ ] Console 无 Error
- [ ] EditMode Tests
- [ ] PlayMode Smoke Test

## 指标
- 构建耗时：
- 首次进入耗时：
- 平均 FPS：
- GC Alloc/frame：
- 未解决 Blocker/Critical：

## 下周风险
- ...
```

## 7. Git 与变更管理

### 分支与提交

- 主分支始终保持可打开、可构建。
- 一个任务一个短分支，例如 `feature/stamina`、`fix/camera-init-order`。
- 每个提交只表达一个结果：`feat(combat): add per-swing hit deduplication`。
- 场景、Prefab 和 `.meta` 必须一起检查；不要同时让两个人编辑同一场景。

### 架构决策记录 ADR

以下决策应在 `Docs/Decisions` 各写一页：

- ADR-001：为什么区分定义数据和运行时状态。
- ADR-002：为什么使用动作调度器而不是多个 Bool。
- ADR-003：战斗结果如何跨 UI/VFX/AI 传播。
- ADR-004：存档 ID 与版本迁移策略。
- ADR-005：Animator 和 Gameplay 谁拥有时序权威。

ADR 只需写背景、选择、替代方案和后果，不写长论文。

## 8. 测试策略

### EditMode 优先覆盖

- 伤害、减伤、格挡和体力公式；
- 物品堆叠、容量和装备规则；
- 升级成本；
- 状态效果累积；
- 存档序列化 round-trip；
- 目标评分和 AI 决策的纯逻辑部分。

### PlayMode 只测 Unity 集成

- 输入启用/禁用与重复订阅；
- Rigidbody、GroundProbe 与碰撞；
- Animator 事件是否让动作完成；
- Hitbox 是否重复命中；
- 场景加载、复活和篝火重置；
- UI 打开时输入上下文是否正确切换。

### 每次发布的手工冒烟路径

```text
启动 → 移动/相机 → 锁定 → 攻击/翻滚/格挡
→ 击杀敌人 → 拾取 → 装备 → 使用药瓶
→ 篝火 → Boss → 玩家死亡复活 → 再挑战
→ 击杀 Boss → 保存 → 重启 → 读取
```

## 9. 常见架构陷阱

### “Manager” 无限膨胀

`PlayerManager`、`EnemyManager` 可以作为 Facade，但不能同时拥有输入、移动、动画、伤害、背包和 UI。一个类的修改理由超过一个时就拆分。

### 用 Animator Bool 当游戏真相

Animator 是表现层。角色能否攻击应由动作状态决定，而不是查询 Animator 当前 State 名。动画中断、过渡或替换 Controller 时，业务仍应成立。

### ScriptableObject 被当成运行时实例

定义资产是共享的。运行时数量、冷却、耐久、当前生命都必须复制到 Runtime 对象。

### 所有内容都靠继承

不要建立十层 `Item → Weapon → Sword → FireSword`。优先使用定义数据和小型能力组合，例如 `IDamageSource`、`IUsableItem`、`IEquipable`。

### 全局事件总线无约束

事件适合“一件事多个表现消费者”，不适合需要立即返回结果的查询。事件名称、载荷和生命周期必须清晰，订阅必须对称解除。

### 过早追求完整黑魂

先做一把剑、一个敌人、一小段关卡的垂直切片，再扩展武器、法术和 Boss。每增加一种内容都应验证“新增数据即可完成，还是必须修改核心代码”。

## 10. 当前仓库到新架构的第一步

现有代码与计划的映射：

| 当前代码 | 短期处理 | 最终归属 |
|---|---|---|
| `InputHandler` | 包装为 `IPlayerInputSource` Adapter | Infrastructure/Input |
| `PlayerController.inputactions` | 保留，增加 Action Map 和 Control Scheme | Infrastructure/Input |
| `PlayerLocomotion` | 拆输入读取与 CharacterMotor | Gameplay/Character |
| `AnimatorHandler` | 变成纯 Presentation Adapter | Presentation/Animation |
| `CameraHandler` | 去单例、配置 LayerMask、分设备灵敏度 | Presentation/Camera |
| `MiHoYoMaterialConverter` | 保留为独立 Editor 工具 | Editor/Importing |
| 360/Theta 工具 | 隔离为 ThirdParty 或 Samples | ThirdParty/Samples |

开始编码前，建议只启动第 1 周任务，不提前搭建 84 天的所有空类。架构应通过真实垂直切片验证，而不是通过文件夹数量证明。

## 11. 未来版本而非首个 12 周范围

以下内容有价值，但应放到垂直切片稳定之后：

- 多周目、世界倾向或复杂任务系统；
- 联机与权威同步；
- 大型开放世界流式加载；
- 复杂角色创建和捏脸；
- 数十种武器与完整锻造；
- 多语言、完整无障碍和主机认证；
- Addressables/CDN 热更新；
- 高级行为树/EQS；
- 完整摄影模式和全景输出整合。

如果首个切片的模块边界正确，这些功能会以新增模块或扩展数据的方式进入，而不是推倒玩家、战斗和存档核心。
