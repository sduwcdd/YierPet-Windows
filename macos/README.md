# 一二和布布 · Mac 预览版

适用于 macOS 13 及以上。通用应用包含 Apple 芯片和 Intel 两种架构。解压后将 YierPet.app 拖到“应用程序”并打开。菜单栏会出现“一二 ♡ 布布”，不显示常驻程序坞图标。

## 使用

- 默认开启双人桌宠。可分别拖动两只角色，也可以拖动同框的两人。右键或菜单栏打开“表情与互动”，可在新表情、双人互动、一二、布布、全部中搜索并播放。
- “自主活动与互动”控制自主行走、单人动作和随机互动。关闭后仍可从表情库手动播放。两只角色分屏时各自在当前屏幕活动，同框和联动只在同屏时触发。菜单中的“召回到鼠标所在屏幕”可让它们集合。
- “键鼠陪伴”可与双人桌宠分别开关。可拖动、换班、吃泡面。全局键鼠响应每次启动默认关闭，需在菜单中单独开启并允许输入监控。只检查物理按键状态、鼠标移动和按钮变化，不保存或上传输入内容。快速轻点可能因采样间隔而漏掉。
- 未移植 Windows 版的个人表情上传和编辑、语音、抛接与开机启动。两端不自动同步个人设置。

本地预览包使用临时签名，未做 Apple 开发者签名或公证。系统可能拦截打开。请勿关闭系统安全防护。下方提供本机重建方式。

## 从源码构建

Windows 上在仓库根目录运行以下命令，需要 .NET 8、Node.js 和 npm。素材准备工具只读取仓库内置内容。它复用 Windows 版的透明背景和行走处理，导出逐帧图片和时间表，最长边限制为 360 像素。

```powershell
dotnet run --project macos/Prepare -c Release -- macos/build/Resources
node macos/test.mjs macos/build/Resources
```

将 macos 目录连同生成的 build/Resources 一起复制到 Mac，在 macos 目录内运行以下命令。需要 Xcode 命令行工具。已有预览包时也可以直接复用包内的离线素材目录，传入绝对路径。

```bash
bash build.sh
# 或者
bash build.sh /Applications/YierPet.app/Contents/Resources
```

输出为 build/YierPet.app 和 build/YierPet-universal.zip。应用运行无需安装 .NET、Node.js 或 Xcode。

## 验证范围

测试脚本检查所有内置表情的帧文件、互动的开始与结束、左右站位、分屏隔离、拖动与移除显示器后的坐标，以及键鼠场景的消息传递。发布前还应在 Mac 上检查首次启动、菜单栏、透明窗口、跨屏拖动、输入权限被拒绝和允许的情况。模拟测试不能确认这些系统行为。

键鼠场景沿用 windows/DeskScene，许可见资源目录 YIERBUBU-LICENSE.txt。原素材来源和校验值见资源包内的 catalog 文件。
