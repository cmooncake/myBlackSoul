# BlackSoul 项目说明与新人上手指南

BlackSoul 是一个基于 Unity 的第三人称角色控制原型。当前核心功能包括：

- WASD 控制角色移动；
- 鼠标或手柄右摇杆控制第三人称相机；
- 角色根据相机朝向移动并平滑转身；
- Animator 在待机与行走状态间切换；
- 相机平滑跟随角色，并用 SphereCast 避让墙体；
- 将 miHoYo / AssetStudio 导出的 JSON 材质转换为 Unity Standard 材质；
- 附带 360 Camera 与 Theta 全景显示示例和编辑器生成工具。

若准备按类魂方向长期开发，请配合阅读 [类魂项目架构与 12 周每日推进计划](Docs/SOULSLIKE_DEVELOPMENT_PLAN.md)。该计划将现有教程内容重新组织为可维护的模块、垂直切片和逐日验收任务。

> 本文按当前工作区（Unity `2022.3.54f1c1`）整理。项目仍是原型阶段：没有正式游戏循环、UI、存档、战斗、测试和已配置的构建场景。

## 1. 开发环境与启动方式

### 必需环境

- Unity Editor：`2022.3.54f1c1`（Unity 2022.3 LTS 中国版版本号）
- 推荐 IDE：Visual Studio、Rider 或 VS Code
- 输入后端：Input System Package（Player Settings 中 `Active Input Handling = Input System Package (New)`）
- 渲染管线：内置渲染管线（Built-in Render Pipeline），材质转换器依赖 `Standard` Shader

尽量使用项目记录的同一 Unity 版本。用更新版本首次打开时，Unity 可能升级场景、材质或 Package；提交前应仔细检查自动产生的差异。

### 第一次打开

1. 在 Unity Hub 中选择 **Add project from disk**，选择本仓库根目录。
2. 等待 Unity 完成 Package 恢复和资源导入。角色 FBX、PNG 与材质较多，第一次导入会比较慢。
3. 打开 `Assets/Scenes/SampleScene.unity`。
4. 点击 Play。
5. 使用 WASD 移动，使用鼠标移动视角；若连接手柄，可用右摇杆控制视角。

### 构建前必须处理

当前 `ProjectSettings/EditorBuildSettings.asset` 中的 `m_Scenes` 为空，即 **Build Settings 没有场景**。构建前打开：

`File > Build Settings > Add Open Scenes`

至少加入 `Assets/Scenes/SampleScene.unity`，再选择目标平台并构建。

## 2. 目录结构

```text
BlackSoul/
├─ Assets/
│  ├─ Scripts/
│  │  ├─ Player/                 # 输入、移动、动画桥接与自动生成输入代码
│  │  └─ Camera/                 # 第三人称相机
│  ├─ Scenes/SampleScene.unity   # 当前主要可玩场景
│  ├─ Game/
│  │  ├─ Animations/Player/      # Animator Controller 和动画资源
│  │  └─ Models/Charactors/      # 角色 FBX、贴图、JSON 与生成的材质
│  ├─ Editor/                    # 仅编辑器运行的材质转换工具
│  ├─ 360Camera/                 # 六面相机、RenderTexture、Shader、Prefab
│  ├─ ThetaRealtimeEquirectanguler/ # Theta 双鱼眼展开显示工具
│  ├─ ThetaRealtimeSkybox/       # Theta 全景天空盒 Shader/资源
│  ├─ Sample/                    # 全景工具的演示场景，不是主游戏场景
│  └─ Blink/                     # 角色眨眼/相关动画资源
├─ Packages/
│  ├─ manifest.json             # 项目直接声明的 Unity Package
│  └─ packages-lock.json         # 锁定的直接与传递依赖版本
├─ ProjectSettings/             # Unity 项目、输入、物理、标签、构建等设置
└─ README.md                    # 本文档
```

`Library/`、`Logs/`、`obj/`、`.vs/` 和生成的 `.csproj/.sln` 都是本地或自动生成内容，不应当被当成业务源码修改。Unity 中移动资源时应在 Project 窗口内操作，或同时保留对应 `.meta` 文件，否则 GUID 变化会造成场景、Prefab、材质引用丢失。

## 3. 核心运行时代码

运行时代码位于 `Assets/Scripts`，主要类型都在 `BS` 命名空间中；例外是 Input System 自动生成的 `PlayerController`。

### 3.1 每帧的数据流

```text
键盘 / 鼠标 / 手柄
        │
        ▼
PlayerController.inputactions
        │  Input System 回调
        ▼
InputHandler
  ├─ Update 时由 PlayerLocomotion 读取移动量
  └─ FixedUpdate 时驱动 CameraHandler
        │
        ├──────────────► CameraHandler：跟随、旋转、墙体避让
        ▼
PlayerLocomotion：计算相机相对移动、写 Rigidbody.velocity
        │
        ▼
AnimatorHandler：设置 walking，允许/禁止转向
        │
        ▼
PlayerAnim.controller：Idle / Walking 状态切换
```

### 3.2 `InputHandler.cs`：输入适配层

职责是把 Unity Input System 的事件结果保存成其他脚本容易读取的字段：

- `movementInput` 接收 `Movement` 的 `Vector2`；
- `cameraInput` 接收 `Camera` 的 `Vector2`；
- `horizontal`、`vertical` 是移动的 X/Y 分量；
- `mouseAmount` 是 `abs(horizontal) + abs(vertical)` 后限制到 0～1，用于判断是否移动；
- `mouseX`、`mouseY` 是视角输入。

生命周期：

- `OnEnable()` 首次创建自动生成的 `PlayerController`，订阅输入事件，并启用 Action Asset；
- `OnDisable()` 禁用 Action Asset，避免对象停用后仍接收输入；
- `TickInput()` 由 `PlayerLocomotion.Update()` 主动调用，将缓存的 `Vector2` 展开成公开字段；
- `FixedUpdate()` 调用相机的跟随和旋转逻辑。

当前输入表只有以下绑定：

| Action | 类型 | 绑定 | 用途 |
|---|---|---|---|
| `PlayerMovement/Movement` | `Vector2`, PassThrough | WASD | 角色平面移动 |
| `PlayerMovement/Camera` | `Vector2`, PassThrough | Mouse Delta；Gamepad Right Stick | 相机水平/垂直旋转 |

注意：Camera 的 `canceled` 没有显式把 `cameraInput` 清零。鼠标 delta 通常会自行回零，但对某些设备或后续改绑定时，最好像 Movement 一样处理 `canceled`。

### 3.3 `PlayerController.inputactions` 与 `PlayerController.cs`

`PlayerController.inputactions` 是输入配置的源文件；`PlayerController.cs` 是 Input System 1.11.2 根据它自动生成的 C# 包装器。

修改输入时应该双击 `.inputactions`，在 Input Actions 编辑器中修改并重新生成 C# 类。**不要直接编辑 `PlayerController.cs`**，否则下一次生成会覆盖手工改动。

当前没有 Control Scheme，也没有把键盘鼠标和手柄分组。原型可以正常工作；若要做正式的设备切换、按键提示或重绑定 UI，应增加 Keyboard & Mouse / Gamepad Control Scheme。

### 3.4 `PlayerLocomotion.cs`：角色移动协调器

`Start()` 自动取得同一 GameObject 上的 `Rigidbody`、`InputHandler`，取得子节点上的 `AnimatorHandler`，并通过 `Camera.main` 找主相机。

`Update()` 的处理顺序是：

1. 调用 `inputHandler.TickInput()` 更新公开输入值；
2. 根据 `mouseAmount` 设置 Animator 的 `walking` Bool；
3. 用 `Camera.main.forward/right` 和输入组合移动方向，因此 WASD 是“相对于相机”的；
4. 归一化方向，乘以 `movementSpeed`（当前为 5）；
5. 保留 Rigidbody 当前 Y 速度，让重力继续生效；
6. 将速度投影到 `normalVector` 所表示的平面，再写入 `rigidbody.velocity`；
7. 当 `AnimatorHandler.canRotate` 为 true 时，以 `rotationSpeed`（当前为 10）朝移动方向平滑旋转。

场景中的 Rigidbody 开启重力，并冻结 X/Z 旋转（约束值 112），CapsuleCollider 负责角色碰撞。

当前细节与限制：

- `normalVector` 从未根据地面碰撞赋值，默认是零向量；当前 `ProjectOnPlane(..., Vector3.zero)` 实际不会提供可靠的斜坡贴地效果。
- 物理速度在 `Update()` 而不是 `FixedUpdate()` 中写入，帧率变化时可能出现物理抖动；更稳妥的结构是 Update 采集输入、FixedUpdate 写 Rigidbody。
- 没有落地检测、跳跃、加速、台阶处理和最大下落速度。
- `Camera.main` 依赖场景中相机具有 `MainCamera` Tag；缺失时会在 `Start()` 空引用。
- `normalCamera` 字段当前没有被使用。

### 3.5 `AnimatorHandler.cs`：代码与 Animator 的桥梁

该脚本封装 Animator 参数操作：

- `Initialize()` 缓存 Animator，并计算 `Vertical`、`Horizontal` 参数 Hash；
- `UpdateAnimatorValues()` 把连续输入量化为 `-1/-0.5/0/0.5/1` 后设置 Blend Tree 参数；
- `isWalking()` / `isNotWalking()` 设置 `walking` Bool；
- `CanRotate()` / `StopRotation()` 供 Animation Event 调用，控制角色何时允许转身。

当前 `PlayerAnim.controller` 实际只声明并使用了 `walking` Bool，在 Idle/Walking 之间切换。`Vertical`、`Horizontal` 更新函数目前没有被 `PlayerLocomotion` 调用，因此相关代码更像为后续 Blend Tree 预留。

### 3.6 `CameraHandler.cs`：第三人称相机

场景层级的设计意图是：

```text
Camera Holder（脚本所在对象，水平旋转并跟随角色）
└─ Camera Pivot（局部 X 轴俯仰）
   └─ Main Camera（局部 Z 轴决定与角色距离）
```

关键流程：

- `Awake()` 注册静态 `singleton`，记录相机默认局部 Z 距离，并创建忽略 Layer 8、9、10 的碰撞遮罩；
- `FollowTarget()` 用 `Vector3.SmoothDamp` 平滑追踪 `targetTransform`；
- `HandleCameraRotation()` 累计水平角和俯仰角，俯仰限制为 -35°～35°；
- `HandleCameraCollisions()` 从 Pivot 沿相机方向做 SphereCast，撞到墙时缩短相机局部 Z，离开障碍后平滑恢复默认距离。

当前可调参数：`lookSpeed`、`followSpeed`、`pivotSpeed`、俯仰上下限、`cameraSphereRadius`、`cameraCollisionOffset`、`minimumCollisionOffset`。

需要留意：

- 忽略层通过数字 8/9/10 硬编码；项目中 Layer 名称或编号变化时必须同步修改。建议后续改为 Inspector 可配置 `LayerMask`。
- `InputHandler.Awake()` 读取 `CameraHandler.singleton`，而不同 GameObject 的 Awake 顺序没有保证。若 InputHandler 先执行，会永久缓存 null，相机不会工作。可设置 Script Execution Order、在 Start 获取，或直接用序列化引用。
- 旋转计算使用“输入除以 delta”，对鼠标 delta 可能造成帧率相关的灵敏度。正式调手感前应分别处理 Mouse Delta 和 Stick 输入。
- `followSpeed` 被用作 SmoothDamp 的平滑时间分母，设为 0 会除零；Inspector 中应保持正数。

## 4. 场景如何把脚本组装起来

主场景是 `Assets/Scenes/SampleScene.unity`。核心绑定如下：

- 角色模型 Prefab 实例上添加 `CapsuleCollider`、`Rigidbody`、`PlayerLocomotion`、`InputHandler`、`AnimatorHandler` 和 `Animator`；
- Animator 使用 `Assets/Game/Animations/Player/PlayerAnim.controller`；
- Camera Holder 挂载 `CameraHandler`；
- `targetTransform` 指向角色 Transform；
- `cameraPivotTransform` 指向 Camera Pivot；
- `cameraTransform` 指向 Main Camera；
- Main Camera 必须保持 `MainCamera` Tag；
- Camera Holder 当前在 Layer 10，而相机碰撞遮罩会忽略 Layer 8、9、10。

若复制一套角色/相机，静态 `CameraHandler.singleton` 只会保留最后执行 Awake 的实例，因此当前结构只适合单角色、单主相机。

## 5. 编辑器工具与资源管线

### 5.1 `MiHoYoMaterialConverter.cs`

这是 `Assets/Editor` 下的编辑器脚本，不会进入最终玩家构建。它处理的典型目录是：

```text
ModelRoot/
├─ Character.fbx
├─ *.png
└─ Materials/
   └─ MaterialName.json
```

可从 Unity 菜单使用：

- `BlackSoul > Convert JSON Materials (Selected Folder or FBX)`：转换当前选择；
- `BlackSoul > Convert JSON Materials (All Models)`：扫描整个 Assets；
- `BlackSoul > Diagnose Selected Model`：统计 FBX、JSON、贴图、MAT 和材质映射；
- Project 窗口右键 `Assets > Convert MiHoYo JSON Materials`。

转换过程：

1. 用正则从 JSON 提取原 Shader 名和纹理槽；
2. 按文件名建立 Texture2D 查找表；
3. 为每份 JSON 创建或更新同名 `.mat`；
4. 将 `_MainTex` / `_EyeColorMap` 映射为 Standard `_MainTex`；
5. 将 `_N` 法线贴图映射到 `_BumpMap`；
6. 对需要透明裁剪的材质，把独立 `_A` Alpha 贴图合并到漫反射 Alpha；
7. 根据 Shader/材质名选择 Opaque、Cutout、Fade 或 Shadow 渲染模式；
8. 故意不把 miHoYo `_M` 当成 Standard metallic-smoothness，避免角色变成白色/镜面金属；
9. 用 `ModelImporter.AddRemap` 将 FBX 内部材质槽重映射到生成的 `.mat`；
10. 尝试更新当前已打开场景中的 Renderer；
11. `AssetPostprocessor` 在检测到新导入的 `Materials/*.json` 后延迟自动转换。

该工具以文件名匹配资源，重名贴图会被后扫描者覆盖；JSON 格式变化也可能让正则失效。转换前最好保留原始资源包，转换后检查头发、眼睛、翅膀等透明材质。

### 5.2 360 Camera

`Assets/360Camera` 通过 Front/Back/Left/Right/Up/Down 六台 90° 相机分别渲染到六张 1024×1024 RenderTexture，再由 `360Camera/RealtimeEquirectangular` Shader 合成为等距柱状全景图。

编辑器菜单：

- `Assets > Create > 360 Camera > 360 Camera`
- `Assets > Create > 360 Camera > 360 Camera Realtime Equirectanguler`

工具会排除名为 `UI` 的 Layer，避免把显示全景结果的平面再次拍入，形成递归画面。代码来自 2015 年并使用旧式 `PrefabUtility.CreatePrefab` API；在 Unity 2022 中若出现 API 兼容问题，应迁移为 `PrefabUtility.SaveAsPrefabAsset`。

### 5.3 Theta 工具

`ThetaRealtimeEquirectanguler` 和 `ThetaRealtimeSkybox` 用 Shader 把 Ricoh Theta 一类设备的双鱼眼画面展开为等距柱状画面，可选择同时显示、只显示前半球或后半球。`Assets/Sample` 下五个场景是这些工具的演示，不属于主玩法。

## 6. Unity Packages

以下是 `Packages/manifest.json` 中与开发最相关的直接依赖：

| Package | 版本 | 当前项目中的作用 |
|---|---:|---|
| `com.unity.inputsystem` | 1.11.2 | WASD、鼠标、手柄输入；也是自动生成 `PlayerController.cs` 的来源 |
| `com.unity.textmeshpro` | 3.0.7 | 高质量文字；当前核心玩法代码尚未使用 |
| `com.unity.timeline` | 1.7.6 | 时间轴/过场能力；当前核心玩法代码尚未使用 |
| `com.unity.ugui` | 1.0.0 | Canvas UI；当前核心玩法代码尚未使用 |
| `com.unity.visualscripting` | 1.9.4 | 可视化脚本；当前核心逻辑仍是 C# |
| `com.unity.collab-proxy` | 2.12.4 | Unity Version Control/协作入口 |
| `com.unity.feature.development` | 1.0.1 | 开发工具集合，带入 IDE、测试、覆盖率、性能分析工具 |

`feature.development` 进一步锁定的常用传递依赖包括：Visual Studio Editor 2.0.22、Rider Editor 3.0.34、VS Code Editor 1.2.5、Performance Profile Analyzer 1.2.2、Test Framework 1.1.33、Code Coverage 1.2.6 和 Editor Coroutines 1.0.0。

此外 manifest 显式列出了 Unity 内置模块，例如 Animation、Physics/Physics2D、Audio、Particles、Terrain、Tilemap、Video、VR/XR、UnityWebRequest 等，版本均随编辑器为 1.0.0。当前核心代码直接依赖的主要是：

- `com.unity.modules.physics`：Rigidbody、Collider、Physics.SphereCast；
- `com.unity.modules.animation`：Animator 与动画状态机；
- `com.unity.modules.ui` / `ugui`：全景示例使用 UI Layer 概念，但主玩法暂无 UI 代码；
- Input System：新输入动作与自动生成包装器。

“已安装”不代表“已实际使用”。若后续精简项目，可先通过 Package Manager 和全项目引用搜索确认，再移除 Timeline、Visual Scripting 等未使用包；不要直接删 lock 文件中的传递依赖。

## 7. 新人修改指南

### 增加一个输入动作

1. 双击 `PlayerController.inputactions`；
2. 在 `PlayerMovement` Action Map 下新建 Action，例如 `Jump`；
3. 设置 Action Type、Control Type 和 Binding；
4. 保存并让 Unity 重新生成 `PlayerController.cs`；
5. 在 `InputHandler.OnEnable()` 中订阅回调；
6. 在 `PlayerLocomotion` 或新的专用组件中消费输入。

### 调整移动手感

- 移速：角色的 `PlayerLocomotion > Movement Speed`；
- 转向：`Rotation Speed`；
- 相机：Camera Holder 上 `CameraHandler` 的 Look/Follow/Pivot Speed；
- Animator：`PlayerAnim.controller` 的状态和过渡；
- 碰撞体：角色 CapsuleCollider 的 Radius、Height、Center。

调参优先在 Inspector 做，确认稳定后再修改脚本默认值。场景序列化值会覆盖脚本字段的默认值。

### 导入新角色

1. 保持 FBX、所有 PNG、`Materials/*.json` 在同一个模型根目录结构下；
2. 在 Project 窗口选择模型目录或 FBX；
3. 先执行 Diagnose，确认资源数量；
4. 执行 Convert；
5. 检查生成的 `.mat` 和 FBX Material Remap；
6. 将模型拖入场景，设置 Avatar/Animator Controller；
7. 添加或确认碰撞、Rigidbody 和三个玩家脚本；
8. 将 CameraHandler 的 Target 指向新角色。

## 8. 已知风险与建议优先级

建议按以下顺序继续完善：

1. **配置 Build Settings**：加入主场景，否则无法正常构建。
2. **消除初始化顺序风险**：不要让 `InputHandler` 在 Awake 依赖静态相机单例。
3. **规范物理更新**：输入放 Update，Rigidbody 写入放 FixedUpdate，并启用合适的插值。
4. **实现地面检测**：正确维护地面法线、斜坡、落地和跳跃状态。
5. **整理相机输入**：区分鼠标 delta 与手柄摇杆，不用同一套除 delta 公式。
6. **用 LayerMask 替代硬编码层号**。
7. **增加 asmdef 和测试**：当前所有普通 C# 都进入默认 `Assembly-CSharp`，模块边界和编译速度都不理想。
8. **清理或隔离示例资源**：主游戏、第三方全景工具和演示场景目前混在同一 Assets 树中。
9. **补齐产品设置**：Company Name 仍为 `DefaultCompany`，也尚未看到正式发布所需的图标、版本与场景清单。

## 9. 排错速查

### 按 WASD 没反应

- 确认场景中的角色同时具有 `InputHandler`、`PlayerLocomotion` 和 Rigidbody；
- 确认 Player Settings 使用 New Input System；
- 查看 Console 是否有 `PlayerController` 或 Input System 编译错误。

### 相机不动或报空引用

- Main Camera 是否带 `MainCamera` Tag；
- Camera Holder 是否挂 `CameraHandler`；
- Target、Camera Transform、Camera Pivot Transform 是否全部绑定；
- 检查是否触发了 `InputHandler.Awake()` 早于 `CameraHandler.Awake()` 的顺序问题。

### 角色是白模

- 不要只导入 FBX，还需要 PNG 与 `Materials/*.json`；
- 选中模型运行 `BlackSoul > Diagnose Selected Model`；
- 再运行 Convert；
- 如果场景仍引用旧材质，删除旧实例并从 Project 重新拖入 FBX。

### Build 后没有内容

打开 Build Settings，把 `Assets/Scenes/SampleScene.unity` 加入 Scenes In Build。

### 不要提交哪些内容

通常不要提交 `Library/`、`Logs/`、`obj/`、`.vs/`、自动生成的解决方案文件和个人 `UserSettings/`。应提交 `Assets/`（含 `.meta`）、`Packages/` 与 `ProjectSettings/` 中有意修改的文件。
