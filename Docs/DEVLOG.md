# BlackSoul每日执行记录

## Day1

**完成项：**
1. 创建分支feature/day1-baseline。
2. Unity版本2022.3.54f1c1，主要package有Input System 1.11.2，console无异常。
3. Assets/Scenes/SampleScene.unity 已加入 Build Settings。
4. Windows Development Build完成，启动执行无异常。
5. 已创建Docs/DEVLOG.md。

## Day 2–3

**完成项：**

1. 创建 BlackSoul 模块目录。
2. 创建 Domain、Gameplay、Presentation、Infrastructure、Bootstrap 程序集。
3. 建立 PlayerInputFrame 和 IPlayerInputSource。
4. 实现 UnityPlayerInputSource。
5. 在 SampleScene 创建 InputRoot 并绑定 Input Actions。
6. 验证 performed/canceled、重复启用和输入清零。

**验收结果：**

- Console：无 Error/Exception。
- SampleScene：InputRoot 输入值正常，旧角色控制正常。
- Development Build：构建并启动通过。
- 遇到的问题：中文源文件编码和大小写命名不统一。
- 解决方法：统一 UTF-8，并规范程序集及目录名称。

## Day 4–5

**完成项：**

1. 创建 CharacterMotor。
2. 将物理移动迁移到 FixedUpdate。
3. 创建 PlayerMovementCoordinator。
4. 创建 CharacterAnimationPresenter。
5. 创建 GroundProbe。
6. 配置 Controller Layer 和 GroundMask。
7. 开启 Rigidbody Interpolation。
8. 禁用旧 PlayerLocomotion。

**验收结果：**

- Console：无 Error/Exception。
- 编译：BlackSoul.Gameplay 编译通过。
- 平地：Grounded 正常，SlopeAngle 约为 0。
- 15°坡：
- 30°坡：
- 55°坡：
- 边缘离地：
- 30 FPS 移动时间：
- 60 FPS 移动时间：
- 144 FPS 移动时间：
- Development Build：
- 遇到的问题：
- 解决方法：
