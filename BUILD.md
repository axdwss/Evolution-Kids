# 源码与构建

本仓库以文件覆盖方式发布改动。**classroom** 含所有新增及改动的完整文件。未修改的代码、第三方子模块和大型原版素材来自 [Thrive v2.0.0 固定版本](https://github.com/Revolutionary-Games/Thrive/tree/4595d2a18502f738761c55afd63233531030b8ca)。建议在空目录构建，保留原版许可。只玩游戏请下载发行页的 Windows 压缩包。

## Windows 开发环境

安装 Git、Git LFS、.NET 10 SDK、Godot 4.7.2 .NET x64。把 Godot 控制台程序加入 PATH，命令名为 godot。在仓库根目录用 PowerShell 执行以下命令。

```powershell
.\Prepare-source.ps1
Set-Location Thrive
dotnet build Thrive.sln
dotnet run --project Scripts -- native Fetch Install
godot --headless --path . --import --language zh_CN
Set-Location ..
.\Start.cmd
```

准备脚本会校验原版提交，下载子模块和 LFS 素材，随后覆盖课堂版改动。已有 Thrive 目录时会停止。另见[原版构建指南](https://github.com/Revolutionary-Games/Thrive/blob/v2.0.0/doc/setup_instructions.md)。

## 可选的本地讲解与问答

开发环境用 Python 3.13 创建 `.tools/voice` 虚拟环境，安装 requirements.txt。将 [Vosk 小型中文模型](https://alphacephei.com/vosk/models/vosk-model-small-cn-0.22.zip) 解压到 `.tools/voice/vosk-model-small-cn-0.22`。中文朗读使用 Windows 语音。默认离线，联网设置保存在当前 Windows 用户自己的配置目录，请勿提交任何个人配置。

## 制作 Windows 发行包

安装同版本的 .NET 导出模板，在 Windows Desktop 预设中关闭调试符号、资源修改，限制额外文件为游戏所需的 JSON、文本、许可。用 `godot --headless --path . --export-release "Windows Desktop" ../dist/Thrive/Thrive.exe` 导出。将 ThriveNative 发行版的两个 x64 DLL 放在 dist/Thrive/lib，检查 GDExtension 已导出。保留各依赖的许可与原作署名。

将 Start.cmd、AI-settings.cmd、mentor 放入 dist，保留 Thrive/locale 下的 zh_CN.po、classroom/zh_CN.po 以及 simulation_parameters/microbe_stage 下的 organelles、compounds、bio_processes、classroom_tissues 四个 JSON 文件。可将独立 Python 运行时放在 dist/.tools/voice/Scripts 下，依赖和模型也放在这个 Python 的前缀目录。请从干净的构建目录打包，排除用户数据。

## 短片

进入 trailer 目录，执行 `python -m http.server 8000 --bind 127.0.0.1`，在本机浏览器中打开 http://127.0.0.1:8000/ 即可预览 Three.js 画面。完整中文旁白和配乐见发行页的 life.mp4。游戏内的短片文件是 classroom/assets/videos/classroom-life.ogv。
