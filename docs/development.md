# 开发说明

## 环境与常用命令

Windows 10 1809 或更新版本，x64，.NET 8 SDK 和 Node.js 22（含 npm）。键鼠画面使用 WebView2。素材校验使用 Python，生成新台词另需独立的 GPT-SoVITS 环境。

```powershell
dotnet build windows/YierPet.Windows/YierPet.Windows.csproj -c Release
python -m pip install -r tools/requirements.txt
python tools/validate_content.py
.\windows\publish-release.ps1 -Version 0.0.7
```

`build-windows.ps1 -Run` 构建并运行；`-Publish` 调用完整 EXE 发布脚本。`install-windows.ps1` 为开发机安装框架依赖版本，需 .NET 8 Desktop Runtime，并创建桌面及开机启动快捷方式。

## 应用结构

| 文件 | 职责 |
| --- | --- |
| `App.xaml.cs` / `CompanionCenter.xaml(.cs)` | 单实例、托盘、两种陪伴的启停、设置与发布验证入口 |
| `DeskWindow.cs` / `Core/DeskInput.cs` | 透明键鼠窗口、按需注册的原始输入和消息转发 |
| `windows/DeskScene` | 上游画面、Windows 消息适配和嵌入式网页构建 |
| `MainWindow.xaml(.cs)` | 单只角色、鼠标操作、逐帧显示与右键菜单 |
| `PairWindow.cs` | 双人同框的完整原表情 |
| `Core/DuoCoordinator.cs` | 独立活动、靠近入场、左右站位、追逐和同步播放 |
| `Core/StickerLibrary.cs` | 内置清单、图集缓存、原图走路稳定 |
| `Core/UserStickerLibrary.cs` | 个人素材索引、资料覆盖、关联及菜单配置 |
| `Core/StickerExporter.cs` | 原文件下载、SHA256 校验、筛选 ZIP 导出 |
| `Core/StickerImporter.cs` | GIF disposal/帧偏移合成、PNG 及图集保存 |
| `StickerLibraryWindow.xaml(.cs)` | 搜索、预览、启停与编辑入口 |
| `StickerEditorWindow.cs` | 上传、资料及候选关联编辑 |
| `Core/AppSettings.cs` / `ReminderService.cs` | 用户开关与健康提醒 |
| `VoiceWindow.xaml(.cs)` / `Core/VoiceStore.cs` | 语音工坊、声音配置、模型归档和 WAV 保存 |
| `Core/VoiceRuntime.cs` / `tools/voice_runtime.py` | 按需启动 CPU 推理进程、取消及退出清理 |
| `Core/VoiceService.cs` / `VoiceAudioProcessor.cs` | 角色权重切换、合成接口及轻度清晰化 |
| `Core/ReminderVoice.cs` | 离线播放已生成的角色提醒 |
| `Core/StickerBackdrop.cs` | 只对指定内置编号逐帧去底色。新增规则时在浅色和深色背景上检查轮廓、白色毛发和道具 |
| `Core/ReleaseVerifier.cs` | 独立 EXE 验证内置素材、47 个表情共 748 帧的透明区域及主体、白色角色边缘和隔离数据读写 |

旧 macOS、Codex 原生宠物包、生成动画类及其图集已移除。角色枚举位于 `Core/PetCharacter.cs`。表情运行依赖 `content/wechat` 原图清单及基准图；提醒配音位于 `content/voice/reminders`。训练素材、权重和 Python 环境保持在忽略的 `voice-training/`，不提交到仓库。

## 素材开发

`catalog*.json` 记录稳定 ID、来源哈希、帧时长和图集；`interactions*.json` 记录状态映射、双人场景和单人联动；`semantics.tsv` 为人工说明源，生成后的 `semantics.json` 供界面使用。左右审阅见 `spatial-review.json` 和 `tools/sticker_spatial.py`。

`originals/` 保留原文件，并随完整 EXE 打包以支持离线下载；`compiled/`、`posters/`、`baseline/` 供运行时读取。`docs/art-direction/preview-v3.png` 仍被基准图裁切工具引用，因此保留；`getstickerpack-urls.json` 是补充包导入输入；逐项语义表也是工具输出，均不属于废弃草稿。

两个空的 `*.generated-motion.json` 是旧安装升级兼容清单：它们覆盖旧生成走路入口，不加载任何生成素材。不要在旧版覆盖升级中直接省略这两个文件。

正常构建无需下载素材。重新导入会覆盖生成清单，操作前应提交人工修改；顺序见 [素材说明](../content/wechat/README.md)。

`validate_content.py` 只读校验原文件哈希、图集完整性、帧时长、角色及互动引用、语义覆盖和左右规则，不判断人类动作语义。

## 完整 EXE 与发布验证

修改 `windows/DeskScene/src` 后，构建目标会通过 `npm ci`、类型检查和 Vite 生成内嵌网页。不要手改 `dist`。仅键鼠陪伴启用时创建 WebView2，关闭即释放。暂停响应时注销键鼠输入。网页拒绝外部导航。

需要检查实际窗口时，在项目根目录运行以下 PowerShell 命令。测试在新建的隔离目录记录结果与窗口截图。验证四种开关组合、旧设置、表情搜索、动画透明度、模拟键鼠、换班、点播及恢复。测试不改变登录启动设置。

```powershell
$out = Join-Path $PWD ('.tmp/modes-' + [guid]::NewGuid().ToString('N'))
$p = Start-Process .\windows\artifacts\release-0.0.7\YierPet-Windows-v0.0.7-win-x64.exe -ArgumentList @('--verify-modes', ('"' + $out + '"')) -WindowStyle Hidden -Wait -PassThru
Get-Content "$out/result.txt"
if ($p.ExitCode -ne 0) { throw "Mode verification failed" }
```

`publish-release.ps1` 使用 .NET 的 self-contained / single-file 发布，将运行时及 Content 一并打包。启用 `IncludeAllContentForSelfExtract`，启动前解包后通过 `AppContext.BaseDirectory` 读取素材；机制见 [微软单文件部署文档](https://learn.microsoft.com/en-us/dotnet/core/deploying/single-file/overview)。

脚本只将 EXE 复制到独立临时目录，调用 `--verify-release <报告路径>`。该入口不占用正常桌宠单实例、不读取用户上传目录，检查 533 项素材、235 条规则、所有首末帧、走路帧、默认菜单和隔离的用户数据保存/重载，并逐张核对导出原文件哈希、批量 ZIP 与旧上传兼容性。另校验 32 段角色提醒的原音和清晰化版本，共 64 个 WAV，以及语音教程、预设模板、按需启动脚本与默认开关。验证不会启动推理服务。临时测试文件退出后删除。

输出：

- `YierPet-Windows-v0.0.7-win-x64.exe`：供用户直接运行。
- `SHA256SUMS.txt`：下载文件哈希。
- `verification.json`：发布包验证结果；不等同于所有桌面交互的自动化测试。

连接扩展屏时，`--verify-modes` 还会在实际窗口中检查分屏隔离、当前屏召回、跟随、行走、抛掷落地、接住、追逐、同框和重新开启。单屏机器会记录跳过。手动拖拽、上传预览、多个候选及停用恢复仍需另测。

## GitHub Release

**双平台发布**。先推送 main，再以该提交的完整 SHA 创建 Release 草稿。上传已验证的 Windows EXE、[在 Mac 原生编译的通用 ZIP](../macos/README.md)、覆盖两个安装包的 `SHA256SUMS.txt` 和 Windows 的 `verification.json`。核对附件名称、大小和校验值后再发布草稿，由 GitHub 创建对应标签。请勿提前推送标签，以免触发仅含 Windows 的发布。

**仅发布 Windows** 时，提交并推送 main 后，创建并推送版本标签。

```powershell
git tag -a v0.0.7 -m "Release 0.0.7"
git push github v0.0.7
```

新克隆通常只有 `origin`，请将命令中的 `github` 换成自己的远程名。`.github/workflows/release.yml` 在 Windows 上重新构建和验证，成功后通过仓库内置 `GITHUB_TOKEN` 创建 Release 并上传 EXE、哈希和报告。已有同名 Release 会停止，避免覆盖已发布文件。权限依据见 [GitHub GITHUB_TOKEN 文档](https://docs.github.com/en/actions/tutorials/authenticate-with-github_token)。

发布说明存放在 `docs/releases/<版本>.md`。Windows 版支持 x64。Mac 预览版包含 arm64 和 x86_64 两种架构。
