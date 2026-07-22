# TranslatePCCS

TranslatePCCS 是一个 Windows 实时双语字幕客户端。它从麦克风、线路输入或系统回放设备采集音频，通过 VoxBridge WebSocket 后端完成识别与翻译，并在透明置顶叠加层中显示目标语言和参考字幕。

## 主要功能

- 中文到英文、英文到中文翻译方向；
- NAudio 麦克风、线路输入和系统回放采集；
- 16 kHz、16-bit、单声道 PCM 实时传输；
- 透明、置顶、鼠标穿透的字幕叠加层；
- 会话热词（Hotwords），用于加强生僻人名、术语和缩写的识别；
- 断线及长静音后的会话重连；
- 可选的认证登录和隐私保护诊断日志。

## 系统要求

- Windows 10/11；
- 开发和源码运行需要 .NET SDK 8.0.422（`global.json`）；
- `publish-portable.bat` 生成自包含的 Windows x64 目录，目标计算机无需另装 .NET Runtime。

## 快速开始

```powershell
dotnet restore .\TranslatePccs.sln
dotnet build .\TranslatePccs.sln
dotnet run --project .\src\TranslatePccs.App\TranslatePccs.App.csproj
```

仓库已配置本地 SDK 时，也可把 `dotnet` 替换为 `.\.dotnet\dotnet.exe`。`start-translatepccs.bat` 会优先启动 `dist` 中的发布版本，否则使用本地 SDK 构建并启动 Debug 版本；`start-translatepccs.vbs` 仅启动已有 EXE，不会自动构建。

## 认证与隐私

认证密码不写入 `%APPDATA%\TranslatePccs\settings.json`。优先在界面中输入；也可通过 `VOXBRIDGE_AUTH_PASSWORD` 提供，但该值在清除前会同时存在于启动应用的 shell 环境和应用进程中。不要提交 `artifacts/`、浏览器 profile、日志、转录、媒体或本地环境文件。

热词会自动以原始文本保存在本机 `settings.json`，并在每次启动或重建后端会话时发送给所选 VoxBridge 后端。热词可能包含姓名或内部术语，分享设置文件前应先检查；客户端不会把热词配置数组写入诊断日志，只记录数量、字符数和启用状态。若显式启用字幕正文诊断，识别正文仍可能自然包含同样的词。

诊断日志默认关闭；即使启用，字幕正文也默认脱敏。`TRANSLATEPCCS_DIAGNOSTIC_TRANSCRIPTS=1` 会允许日志记录识别和翻译正文，只应在受控环境中短期开启。

## 文档

- [用户指南](docs/user-guide.md)
- [配置说明](docs/configuration.md)
- [开发与发布](docs/development.md)
- [架构说明](docs/architecture.md)
- [安全与隐私](docs/security-and-privacy.md)
- [人工测试清单](docs/manual-test-checklist.md)

## 测试与发布

```powershell
dotnet test .\TranslatePccs.sln
.\publish-portable.bat
```

发布输出位于 `dist\TranslatePccs-win-x64-portable\`。这是自包含的多文件 Windows x64 发布目录，不是跨平台包或单文件程序。

## 仓库结构

```text
src/                         WPF 应用源码
tests/                       xUnit 自动化测试
docs/                        用户、开发、安全及历史设计文档
dist/                        本地发布输出，不纳入 Git
artifacts/                   本地诊断和端到端产物，不纳入 Git
```
