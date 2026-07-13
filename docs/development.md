# 开发与发布

## 工具链

TranslatePCCS 仅支持 Windows，目标框架为 `net8.0-windows`。`global.json` 请求 .NET SDK 8.0.422，并允许滚动到最新 feature band。

使用系统 SDK：

```powershell
dotnet --info
dotnet restore .\TranslatePccs.sln
```

仓库已有本地 SDK 时，可把 `dotnet` 替换为 `.\.dotnet\dotnet.exe`。`.dotnet/` 和 `dotnet-install.ps1` 属于本机工具，不纳入 Git。

## 构建、测试与运行

```powershell
dotnet build .\TranslatePccs.sln --no-restore
dotnet test .\TranslatePccs.sln --no-restore
dotnet run --project .\src\TranslatePccs.App\TranslatePccs.App.csproj --no-restore
```

测试项目使用 xUnit 和 FluentAssertions。此前受管 Windows 环境曾在五个 `VoxBridgeClientTests` 的测试夹具调用 `HttpListener.Start()` 时返回 `The handle is invalid`；后续重试可完整通过。若该环境错误再次出现，应单独记录，不能把部分通过描述为完整测试通过，也不能据此断言 WebSocket 产品代码回归。

排除该环境边界的本地回归命令：

```powershell
dotnet test .\TranslatePccs.sln --no-restore --filter "FullyQualifiedName!~TranslatePccs.Tests.VoxBridgeClientTests"
```

## 启动脚本

- `start-translatepccs.bat`：优先启动发布 EXE；不存在时使用 `.dotnet\dotnet.exe` 构建并启动 Debug EXE。
- `start-translatepccs.vbs`：无控制台启动已有 EXE，不执行构建。
- 直接 `dotnet run`：适合开发调试。

## 发布

```powershell
.\publish-portable.bat
```

脚本使用 `src\TranslatePccs.App\Properties\PublishProfiles\PortableWinX64.pubxml`，生成 Release、`win-x64`、self-contained、多文件发布目录：

```text
dist\TranslatePccs-win-x64-portable\
```

`portable` 表示目标计算机无需安装 .NET Runtime，不表示单文件或跨平台。

## 本地产物

`artifacts/`、`.tools/`、`.tools8/`、`dist/`、`bin/` 和 `obj/` 不纳入 Git。本次整理只增加忽略规则，不删除现有文件。

`artifacts/` 可能包含浏览器 profile、Cookie、历史记录、媒体、转录、截图、日志和性能 trace。共享日志或测试报告前必须人工检查内容。若要保留其中的诊断工具源码，应在独立任务中审核后迁移到正式 `tools/` 目录。
