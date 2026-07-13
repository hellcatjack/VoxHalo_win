# 配置说明

## 后端与认证

默认 WebSocket 后端为 `wss://ushome.amycat.com:18024/ws`。使用认证时，客户端会把 WebSocket 地址转换为同一主机的 HTTP(S) `/login` 地址，提交用户名和密码并使用返回的 Cookie 建立 WebSocket。

IP 地址和域名属于连接配置，不按隐私字段脱敏。

设置文件只保留有效的 `ws`/`wss` 后端 URL；无法解析、缺少主机或使用其他协议的值会回退到默认公共地址。保存前还会移除 URI userinfo、fragment，以及名称为 `token`、`access_token`、`refresh_token`、`id_token`、`session_token`、`api_key`、`apikey`、`password`、`passwd`、`secret`、`client_secret` 或 `authorization` 的查询参数。其他查询参数、IP 地址和域名保持不变。仍不要把凭据或 Token 嵌入 URL；认证信息应通过界面或 `VOXBRIDGE_AUTH_*` 环境变量提供。

## 环境变量

| 变量 | 作用 | 默认行为 |
| --- | --- | --- |
| `VOXBRIDGE_AUTH_USERNAME` | 覆盖认证用户名 | 未设置时使用设置中的用户名，默认为 `admin` |
| `VOXBRIDGE_AUTH_PASSWORD` | 向应用子进程提供认证密码 | 未设置时密码为空；永不写入设置文件；启动应用的 shell 必须在退出后清除该变量 |
| `TRANSLATEPCCS_DIAGNOSTICS` | 值为 `1` 时启用诊断日志 | 默认关闭 |
| `TRANSLATEPCCS_DIAGNOSTIC_TRANSCRIPTS` | 值为 `1` 时允许记录字幕正文 | 默认脱敏正文；认证和操作员/设备字段仍始终脱敏 |

## 设置文件

默认路径：`%APPDATA%\TranslatePccs\settings.json`。

设置文件保存后端地址、翻译方向、音频设备、显示器、叠加模式布局、颜色和认证用户名。它不保存认证密码，也不包含 `AuthPassword` 属性。加载旧版本设置时，客户端会移除旧的 `AuthPassword` 属性并保留其他有效设置。

不要把真实设置文件复制到仓库、问题报告或公共附件中；设备名称和用户名可能具有识别性。

## 诊断日志

默认路径：`%LOCALAPPDATA%\TranslatePccs\client.log`。

诊断日志只有在 `TRANSLATEPCCS_DIAGNOSTICS=1` 时创建。密码、Cookie、Authorization、认证用户名、音频设备名称和设备 ID 始终写为 `<redacted>`。字幕正文默认也写为 `<redacted>`。

开启 `TRANSLATEPCCS_DIAGNOSTIC_TRANSCRIPTS=1` 后，识别和翻译正文可能包含会议、讲道或对话中的私人信息。仅在受控测试中短期开启，完成诊断后安全删除日志。

## 示例

优先在应用界面中输入密码。必须使用环境变量时，可在当前 PowerShell 中遮罩输入，并确保应用退出后清除变量：

```powershell
$env:VOXBRIDGE_AUTH_USERNAME = "operator"
$securePassword = Read-Host "VoxBridge password" -AsSecureString
try {
    $env:VOXBRIDGE_AUTH_PASSWORD = [System.Net.NetworkCredential]::new("", $securePassword).Password
    dotnet run --project .\src\TranslatePccs.App\TranslatePccs.App.csproj
}
finally {
    Remove-Item Env:VOXBRIDGE_AUTH_PASSWORD -ErrorAction SilentlyContinue
    Remove-Item Env:VOXBRIDGE_AUTH_USERNAME -ErrorAction SilentlyContinue
}
```

环境变量在清除前可被同一用户上下文中的进程或诊断工具读取。不要把真实密码写入脚本、`.env` 文件、命令历史或文档。
