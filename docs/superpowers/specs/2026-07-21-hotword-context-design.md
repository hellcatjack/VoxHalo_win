# Windows 客户端热词 Context 设计

日期：2026-07-21

## 目标

为 Windows WPF 客户端增加与 VoxBridge Web 版一致的热词（专业术语 Context）能力，提高生僻人名、地名和专业术语的识别准确度。热词由操作员在会话开始前输入，自动保存在本机，并在首次启动及断线重连后的新 ASR state 中继续生效。

本功能只修改 Windows 客户端。服务端实现与协议以 `/data/Qwen3-ASR/VoxBridge` 当前源码为参考，不修改该远端工作树。

## 服务端契约

客户端在 WebSocket `start` 消息中发送：

```json
{
  "type": "start",
  "language": "English",
  "translation_direction": "en2zh",
  "asr_context_terms": ["Elisha", "Jordan"]
}
```

字段语义：

- 非空数组覆盖当前 WebSocket 会话的服务端 context schedule；
- 空数组显式禁用该会话的 context；
- 省略字段才保留服务端 schedule，Windows 客户端不会省略该字段；
- 默认最多 24 个术语；以空格连接后的总长度最多 160 个字符；
- 每项必须是非空字符串，不允许内部空白或句子标点；
- 服务端忽略大小写重复项，并让热词继承到 VAD/hard-cut 轮转产生的新 ASR state；
- `started` 返回 `asr_context_active`、`asr_context_term_count` 和 `asr_context_chars`，但不回显热词正文。

## 方案选择

采用单个多行文本框。用户可用逗号、中文逗号、空格或换行分隔术语。该方案与 Web 版一致、占用界面空间少，也符合服务端较小的 24 项/160 字符限制。

不采用逐项增删列表，因为会显著增加 WPF 交互和自动化测试复杂度；不采用文件导入，因为服务端限制不适合大型词表。

## 界面与持久化

在 `MainWindow` 的 Session 面板中新增 `Hotwords` 行，放在 Direction 与 Backend URL 之间。使用高度约 64 px 的多行 `TextBox`，支持换行、自动换行和垂直滚动，并通过 Tooltip 说明分隔符与限制。

输入框绑定 `OperatorViewModel.HotwordsText`：

- 运行期间和停止收尾期间禁用；
- 输入变化使用短延迟更新 ViewModel，避免每次按键立即写盘；
- ViewModel 更新时通过现有 `SettingsStore` 原子保存；
- `AppSettings` 新增 `AsrContextTermsText`，默认空字符串；
- 读取旧设置时缺少该字段则使用空字符串；
- 清空输入会保存空字符串，下次启动仍为空。

热词可能包含个人姓名、机构或项目名称，因此设置文件文档必须明确它属于可能具有识别性的本地数据。诊断日志不得记录原文。

## 解析与校验

新增独立、无 UI 依赖的热词解析器，输入原始文本，输出不可变字符串列表。规则与 Web/服务端保持一致：

1. 按任意空白、英文逗号或中文逗号分隔；
2. 去除空项；
3. 按大小写不敏感方式去重，保留第一次出现的拼写和顺序；
4. 拒绝句子标点；普通术语末尾的句点会被拒绝，但 `U.S.` 这类大写点号缩写允许；
5. 最多 24 项；用单个空格连接后最多 160 字符；
6. 不静默截断。失败时保留原始输入，阻止启动并向操作员显示可修正的错误。

解析只在会话启动前产生协议列表。原始格式仍按用户输入保存，以便保留换行布局。

## 协议与会话数据流

`VoxBridgeStartMessage` 增加 `asr_context_terms` 数组。`IVoxBridgeClient.StartAsync`、`VoxBridgeClient.StartAsync` 和 `SubtitleSessionCoordinator.StartAsync` 增加热词参数。

数据流：

```text
MainWindow Hotwords TextBox
  -> OperatorViewModel.HotwordsText
  -> AsrContextTermsParser
  -> SubtitleSessionCoordinator (保存当前会话列表)
  -> VoxBridgeClient.StartAsync
  -> WebSocket start.asr_context_terms
  -> server started metadata
  -> VoxBridgeEventParser / SubtitleSessionCoordinator status
```

协调器保存本次会话的不可变热词快照。自动重连时使用该快照重新发送 `start`，确保重建的 ASR state 继续使用相同热词，而不是读取运行期间可能变化的 UI。

`VoxBridgeEvent` 与解析器增加可空的 context 状态字段。收到支持该协议的 `started` 后，状态显示 `Running · Hotwords: N`；空数组显示普通 `Running`。若用户发送了非空热词但旧服务端未返回 context 元数据，连接仍保持兼容，但状态提示热词未获服务端确认。

## 错误处理与隐私

- 本地格式或限制错误：不建立新会话，状态栏显示具体原因；
- 服务端拒绝 `start`：沿用现有 `error` 事件处理，不记录服务端可能返回的热词正文；
- 自动重连：始终重发启动时的热词快照；
- 设置写入失败：沿用现有设置存储异常行为，不吞掉错误；
- 诊断事件只允许记录 `active`、`term_count` 和 `chars`，不记录原始文本、逐项值或可逆编码；
- `settings.json` 会明文保存热词，安全文档需提醒不要把真实设置文件提交或共享。

## 测试策略

自动化测试覆盖：

- 解析分隔符、顺序、大小写去重、空输入、24 项和 160 字符边界；
- 句子标点拒绝与 `U.S.` 缩写兼容；
- Start JSON 对非空和空数组的精确序列化；
- 协调器首次启动与重连发送相同快照；
- `started` context 元数据解析和状态更新；
- ViewModel 加载、自动保存、有效启动、无效输入阻止启动；
- SettingsStore 对新字段的保存、加载与旧设置默认值；
- MainWindow 存在多行热词输入且运行期间禁用；
- 诊断与文档不承诺或记录热词正文。

完成后运行目标测试、完整解决方案构建、完整测试集和 `git diff --check`。

## 不在范围内

- 修改远端 VoxBridge 服务端；
- 大型词表文件导入、云端同步或多词表管理；
- 运行中动态修改热词；
- 自动从字幕正文提取热词；
- 加密保存热词或引入 Windows Credential Manager。
