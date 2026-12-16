# 一二和布布 · Mac 0.0.8

支持 macOS 13 及以上的 Apple 芯片和 Intel 电脑。[下载 Mac 版](https://github.com/sduwcdd/YierPet-Windows/releases/tag/macos-v0.0.8)。先退出旧版，再将解压得到的 YierPet.app 拖到“应用程序”并打开。应用使用本地临时签名，未经 Apple 公证，系统可能拦截打开。请勿关闭系统安全防护。

## 使用

- 菜单栏的“一二 ♡ 布布”可以打开陪伴中心、召回角色和退出。双人桌宠、键鼠陪伴分别开关。登录启动需在陪伴中心手动开启，系统提示时请在“系统设置 → 通用 → 登录项”中确认。
- 单击打招呼，慢拖停在松手处，快速拖动松手可以抛出角色。布布能在一二首次落地之前接住她。拖到一起可以抱抱，需要开启自动情侣互动并等待上次互动冷却结束。同框时按所在半边拖出角色。
- 自主活动、自动情侣互动、角色显示和布布跟随可分别控制。分屏时各自在当前屏幕活动，回到同屏后恢复联动。右键选择快捷动作、双人互动或测试健康提醒。
- 在“表情与互动”里悬停预览，点卡片播放。点“上传表情”填写资料后选择 GIF 或 PNG。最大 50 MB、2048 × 2048、500 帧，累计不超过 1.6 亿像素。角色保存后固定。点击“编辑 / 下载”修改资料、设置搭配和右键菜单。停用后可在“已停用”恢复。
- “导出筛选”打包筛选结果的原文件与包内关联，下载前校验文件。ZIP 用于保存和分享，重新上传需逐张选择。个人表情保存在 `~/Library/Application Support/YierPet/Stickers`，设置与关联保存在本机应用偏好中，两端不自动同步。
- 键鼠角色可拖动，右键换班或点播互动。开启鼠标穿透后从菜单栏恢复。响应全局键鼠每次启动默认关闭，需在本机允许输入监控。只使用物理键位、按钮和位移驱动画面，不保存或上传内容。按键投影默认关闭。视频停留提醒使用当前前台应用名称判断，不读取窗口标题。
- 此版没有语音工坊、语音播报、录音或语音模型。

## 构建

从仓库根目录在 Windows 上使用 .NET 8、Node.js 和 npm 准备离线帧与键鼠场景。素材处理复用 Windows 的去底色和行走稳定逻辑。

```powershell
dotnet run --project macos/Prepare -c Release -- macos/build/Resources
```

在 Mac 安装 Xcode 命令行工具和 Node.js，将准备好的 Resources 复制到同一版本仓库的 macos/build/ 下，也可以传入现有应用的 Resources 绝对路径。在仓库根目录运行下列命令之一。

```bash
bash macos/build.sh
bash macos/build.sh /Applications/YierPet.app/Contents/Resources
```

脚本从仓库校验并复制内置原文件，提取表情资料和文字提醒，编译双架构应用，运行行为测试并签名。输出为 macos/build/YierPet.app 和 macos/build/YierPet-universal.zip。使用应用无需安装构建工具。

测试覆盖图片、互动、抛接、站位、分屏模拟、编辑、停用和键鼠场景接口。实机多屏、登录启动、输入权限与首次打开需在目标系统验证。键鼠场景沿用 windows/DeskScene，许可见资源目录 YIERBUBU-LICENSE.txt。
