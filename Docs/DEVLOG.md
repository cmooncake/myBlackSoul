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