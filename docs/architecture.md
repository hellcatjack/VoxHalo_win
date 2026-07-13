# 架构说明

## 系统边界

TranslatePCCS 是 Windows WPF 客户端。它负责枚举设备、采集和转换音频、管理 VoxBridge 会话、解释后端事件并渲染字幕。语音识别和翻译由外部 VoxBridge 后端完成。

## 主要组件

| 目录或组件 | 职责 |
| --- | --- |
| `Audio/NAudioCaptureService` | 枚举麦克风和系统回放设备，输出 16 kHz、16-bit、单声道 PCM |
| `Protocol/VoxBridgeClient` | 可选登录、WebSocket 连接、控制消息、音频帧发送和事件接收 |
| `Protocol/VoxBridgeEventParser` | 把后端 JSON 映射为强类型事件 |
| `Session/SubtitleSessionCoordinator` | 协调连接、采音、停止、final 等待和重连 |
| `Core/SubtitleStateStore` | 合并 partial、sentence、final 等事件，维护目标字幕流和参考字幕 |
| `SubtitleUiUpdatePump` | 在 WPF Dispatcher 上节流并合并 UI 更新 |
| `ViewModels/OperatorViewModel` | 加载设置、枚举设备、处理 Start/Stop 和运行态密码 |
| `ViewModels/SubtitleViewModel` | 向字幕窗口提供显示状态 |
| `MainWindow` / `SubtitleWindow` | 操作界面和透明字幕叠加层 |
| `Settings/SettingsStore` | 持久化非敏感用户偏好并迁移旧设置 |
| `Diagnostics/DiagnosticsLogger` | 可选结构化日志和集中脱敏 |

## 数据流

```text
Windows audio device
  -> NAudioCaptureService
  -> 16 kHz PCM frames
  -> SubtitleSessionCoordinator
  -> VoxBridgeClient WebSocket
  -> VoxBridge backend
  -> VoxBridgeEventParser
  -> SubtitleStateStore
  -> SubtitleUiUpdatePump
  -> SubtitleViewModel
  -> SubtitleWindow overlay
```

`OperatorViewModel` 向协调器提供后端 URI、翻译方向、音频设备和运行态凭据。认证密码不会进入持久化设置。诊断事件从协调器等组件进入 `DiagnosticsLogger`，由日志边界统一脱敏。

## 会话生命周期

Start 依次连接后端、发送翻译方向和会话开始消息、启动音频采集。音频发送异常或连接断开会标记后端会话故障；下一帧在互斥重连门内重建连接。连续静音达到 8 分钟后，下一帧也触发重连。

Stop 先停止采音，再发送 `finish` 并等待后端 final，最长 120 秒，最后取消会话并释放连接。

## 状态与线程

音频回调和 WebSocket 接收在非 UI 路径运行。字幕状态由 `SubtitleStateStore` 聚合，`SubtitleUiUpdatePump` 默认以约 150 ms 节流把最新显示模型投递到 WPF Dispatcher，避免突发后端事件阻塞界面。

## 目录边界

- `src/`：产品源码；
- `tests/`：自动化测试；
- `docs/`：当前文档及历史设计记录；
- `dist/`：可再生成的本地发布输出；
- `artifacts/`：不受版本控制的诊断和端到端产物。
