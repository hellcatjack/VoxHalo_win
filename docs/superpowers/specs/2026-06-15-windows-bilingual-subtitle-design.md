# Windows Bilingual Worship Subtitle Design

## Summary

Build a Windows native bilingual subtitle application for church worship. The first version is a .NET 8 WPF desktop application with an operator control window and a separate subtitle display window. It connects to the existing VoxBridge/Qwen3-ASR WebSocket backend at `wss://ushome.amycat.com:18024/ws`.

The application must not modify the backend source code under `hellcat@192.168.1.31:/data/Qwen3-ASR` without explicit user approval. The client treats that backend as an externally managed service for the first version.

## Confirmed Decisions

- Windows native implementation: .NET 8 WPF for the first usable version.
- App shape: operator control window plus separate subtitle window.
- Translation directions: choose exactly one at startup, either `Chinese -> English` or `English -> Chinese`.
- Audio input: support multiple Windows audio sources, defaulting to mixer or USB audio interface line input when available.
- Backend management: connect to an already running backend; do not start, restart, or modify it in version one.
- Subtitle layout: target language is the large primary subtitle; source language is a smaller reference line.
- Subtitle update policy: stable translated text drives the primary subtitle; the source reference line may show more real-time partial text.
- Display modes: default to exclusive full-screen subtitle display on a selected monitor; add transparent topmost overlay as a supported mode after the full-screen mode is working.

## Goals

- Provide a reliable bilingual subtitle display for live worship services.
- Keep operator controls off the projection screen.
- Preserve stable, readable text for the congregation.
- Minimize latency without letting the main subtitle visibly rewrite itself.
- Reuse the existing VoxBridge backend protocol and translation pipeline.
- Keep the Windows client independent from backend source changes.

## Non-Goals

- No backend source modification in version one.
- No SSH-based backend service management in version one.
- No built-in ASR model hosting on Windows in version one.
- No PowerPoint plugin in version one.
- No sermon archive, cloud sync, or user account system in version one.

## Architecture

The WPF application has these primary modules:

- `AppShell`: application startup, dependency wiring, shutdown coordination.
- `OperatorWindow`: direction selection, backend address, audio source selection, monitor selection, start/stop controls, status, and logs.
- `SubtitleWindow`: display-only window for congregation-facing subtitles.
- `AudioCaptureService`: captures Windows audio from selected input devices or system audio capture and produces 16 kHz mono PCM16 frames.
- `VoxBridgeClient`: owns the WebSocket connection, protocol messages, reconnection state, and backend event parsing.
- `SubtitleStateStore`: merges backend events by `sentence_id` into the current display model.
- `SettingsStore`: persists non-sensitive local preferences such as backend URL, preferred audio device, preferred monitor, and display mode.
- `DiagnosticsLogger`: writes local client logs for troubleshooting.

The data flow is:

1. Operator selects translation direction, audio source, monitor, and display mode.
2. Client connects to `wss://ushome.amycat.com:18024/ws`.
3. Client waits for backend `ready`.
4. Client sends a `start` JSON message with ASR language and translation direction.
5. `AudioCaptureService` streams PCM16 frames as WebSocket binary messages.
6. `VoxBridgeClient` receives subtitle events.
7. `SubtitleStateStore` merges stable source sentences and translations.
8. `SubtitleWindow` renders the current target-language primary line and source-language reference line.

## Direction Mapping

For `Chinese -> English`:

```json
{"type":"start","language":"Chinese","translation_direction":"zh2en"}
```

The main subtitle is English. The small reference line is Chinese.

For `English -> Chinese`:

```json
{"type":"start","language":"English","translation_direction":"en2zh"}
```

The main subtitle is Chinese. The small reference line is English.

Direction is locked while a session is running. To change direction, the operator stops the session and starts a new one.

## Backend Protocol

The first version targets the existing VoxBridge WebSocket endpoint:

```text
wss://ushome.amycat.com:18024/ws
```

Expected startup behavior:

- Server sends `ready` with sample rate and translation metadata.
- Client sends `start`.
- Client streams audio as binary PCM frames.
- Client sends `finish` on stop.

Client must handle these server event types:

- `ready`: backend is ready for `start`.
- `started`: session accepted.
- `partial`: real-time ASR text, including `text`, `tentative_text`, `committed_text`, and `translation` when present.
- `sentence_committed`: stable source sentence with `sentence_id`, `text`, `language`, and `seq`.
- `sentence_updated`: replacement for a previously committed source sentence.
- `sentence_translation`: translated text for a `sentence_id`.
- `sentence_reset`: clear current sentence state and rebuild from following events.
- `processing`: backend is doing final processing.
- `final`: final ASR and translation payload.
- `error`: backend error message.
- `pong`: keepalive response.

Unknown event types are logged and ignored unless they contain an explicit error.

## Subtitle State

`SubtitleStateStore` keeps an ordered collection of subtitle rows keyed by `sentence_id`.

Each row stores:

- `sentence_id`
- source text
- translated text
- sequence number
- timestamps where available
- update status

Display selection rules:

- Primary subtitle uses the latest stable translated text from the most recent translated row.
- If a translation has not arrived yet, the primary subtitle keeps the previous stable translated line instead of showing unstable raw machine text.
- Source reference may show the latest committed source sentence plus current partial or tentative source text.
- `sentence_updated` clears the row translation until a new `sentence_translation` arrives.
- `sentence_reset` clears all rows for the active stream.
- `final` reconciles any remaining stable text but does not cause rapid visible rewrites after stop.

## Audio Capture

Audio capture requirements:

- Enumerate Windows capture devices.
- Prefer mixer or USB audio interface line input when a likely device is available.
- Allow manual selection of microphone, line input, or system audio capture.
- Convert captured audio to 16 kHz mono PCM16 before sending to the backend.
- Send small frames appropriate for low-latency streaming.
- Stop streaming immediately when the operator stops the session or the backend connection fails.

The implementation should use established Windows audio APIs from .NET, such as NAudio, unless the codebase later adopts a different local standard.

## Windows UI

### Operator Window

The operator window includes:

- Direction selector with `Chinese -> English` and `English -> Chinese`.
- Backend URL textbox defaulting to `wss://ushome.amycat.com:18024/ws`.
- Audio source selector.
- Monitor selector with screen names and bounds.
- Display mode selector: full screen first, overlay when available.
- Start and stop controls.
- Connection, backend, audio, and subtitle status indicators.
- Compact event log for recent errors and state changes.

The controls required to keep a live session consistent are locked while running.

### Subtitle Window

The subtitle window is display-only:

- Opens on the selected monitor.
- Defaults to borderless full-screen.
- Uses black or near-black background for maximum projection contrast.
- Shows target language as large centered text near the bottom.
- Shows source language as smaller reference text below the main target-language subtitle by default.
- Avoids layout shifts when text updates.
- Keeps the last stable primary subtitle visible during transient backend or translation delays.

Overlay mode is a later mode in the same window class:

- Transparent background.
- Topmost behavior.
- Optional click-through behavior if needed.
- Same subtitle typography and state model.

## Error Handling

Connection errors:

- Show disconnected status in the operator window.
- Keep the subtitle window on the last stable primary subtitle.
- Allow manual reconnect by pressing Start again.

Backend `error` events:

- Log the backend message.
- Show concise operator-facing status.
- Do not expose long stack traces on the subtitle window.

Audio errors:

- Stop streaming.
- Show device failure in the operator window.
- Prompt the operator to choose another input device.

Protocol errors:

- Ignore unknown non-error events.
- Log malformed JSON or missing required fields.
- Keep the application responsive.

## Logging and Privacy

The client writes local diagnostic logs with connection state, selected device identifiers, event types, and error messages. Logs should avoid storing full sermon, worship, or meeting subtitle text by default. A future explicit debug mode may allow richer traces for short controlled tests.

No API tokens or backend secrets are stored by the Windows client in version one.

## Testing and Verification

Unit tests:

- Direction mapping: `zh2en` and `en2zh` payload generation.
- Protocol event parsing.
- Subtitle state merging for commit, update, translation, reset, partial, and final events.
- Settings persistence.

Manual verification:

- Connect to an already running backend at `wss://ushome.amycat.com:18024/ws`.
- Start `Chinese -> English`; verify `language` is `Chinese` and `translation_direction` is `zh2en`.
- Start `English -> Chinese`; verify `language` is `English` and `translation_direction` is `en2zh`.
- Select a USB or line-input audio device and confirm frames are sent.
- Open subtitle window on a second monitor and confirm full-screen display.
- Confirm primary subtitle remains stable while source reference can update in near real time.
- Stop session and confirm `finish` is sent and UI unlocks.

Backend verification is limited to read-only interaction with the existing service unless the user explicitly approves backend changes.

## Implementation Sequence

1. Create WPF solution and project structure.
2. Implement protocol models and `SubtitleStateStore` with tests.
3. Implement `VoxBridgeClient` connection, start, audio frame send, and event receive loop.
4. Implement audio device enumeration and PCM conversion.
5. Build operator window.
6. Build full-screen subtitle window.
7. Wire session lifecycle from UI to audio and WebSocket.
8. Add settings persistence and diagnostics logging.
9. Add overlay mode after full-screen mode works.
10. Run unit and manual verification.
