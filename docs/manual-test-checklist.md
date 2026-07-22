# Manual Test Checklist

## Backend

- Confirm VoxBridge is reachable through `wss://ushome.amycat.com:18024/ws`.
- Do not modify `/data/Qwen3-ASR` during this client test.

## Client Startup

- Start the WPF application.
- Confirm the backend URL defaults to `wss://ushome.amycat.com:18024/ws`.
- Confirm `ChineseToEnglish` and `EnglishToChinese` are available.
- Confirm at least one audio input appears.
- Confirm at least one monitor appears.

## Hotwords

- Enter `Elisha, Qwen3-ASR elisha，U.S.` and confirm the raw text remains after restarting the client.
- Press Start and confirm the backend receives `asr_context_terms` in the order `Elisha`, `Qwen3-ASR`, `U.S.`.
- Confirm status becomes `Running · Hotwords: 3` when the current backend acknowledges the terms.
- Disconnect the backend or trigger the existing long-idle reconnect path; confirm the reconnect sends the same three-term snapshot.
- Stop, enter a term ending in sentence punctuation, and confirm startup is blocked without clearing the editor.
- Verify 24 terms and 160 joined characters are accepted at the boundary; verify larger values are rejected without truncation.
- Clear the editor and confirm the next start sends `asr_context_terms: []` and shows plain `Running`.
- Against an older compatible backend that omits hotword metadata from `started`, confirm a non-empty request shows `Running · Hotwords not confirmed` without breaking audio/subtitles.

## Chinese -> English

- Select `ChineseToEnglish`.
- Select the line input or USB audio interface when present.
- Press Start.
- Confirm status changes to Running.
- Speak Chinese into the selected input.
- Confirm the source reference line can update before the main subtitle.
- Confirm the main subtitle only shows stable English translation.
- Press Stop.
- Confirm controls unlock.

## English -> Chinese

- Select `EnglishToChinese`.
- Press Start.
- Speak English into the selected input.
- Confirm the main subtitle shows stable Chinese translation.
- Press Stop.

## Display

- Move the subtitle window to a non-primary monitor.
- Confirm the overlay stays borderless, transparent, topmost, and mouse-click-through on the selected monitor.
- Confirm the main target-language line is larger than the reference line.

### Streaming Target Subtitle Check

Automated verification:

- Run `.\.dotnet\dotnet.exe test .\TranslatePccs.sln`.
- Expected: all tests pass, including `SubtitleStateStoreTests` and `SubtitleWindowTests`.
- Run `.\.dotnet\dotnet.exe build .\TranslatePccs.sln`.
- Expected: `Build succeeded.`, `0 Warning(s)`, `0 Error(s)`.

Manual foreground verification:

- Start the app with `start-translatepccs.bat`.
- Use the public backend URL `wss://ushome.amycat.com:18024/ws`.
- Play speech that produces at least three translated sentences.
- Confirm the upper target-language subtitle is left-aligned.
- Confirm the upper target-language subtitle uses a fixed four-line area and appears as one continuous appended stream, without sentence-forced line breaks.
- Confirm new translated text appears at the end of the target stream and does not move the lower source/reference line.
- Confirm the lower source/reference line shows only the latest recognized sentence, replacing older recognized text instead of appending it.
- Confirm the overlay remains transparent and click-through on bright and dark backgrounds.
- Confirm source/reference text can update without moving completed target translation.

## Credentials and Diagnostics

- Prefer the isolated automated checks: run `dotnet test .\tests\TranslatePccs.Tests\TranslatePccs.Tests.csproj --filter "FullyQualifiedName~SettingsStoreTests|FullyQualifiedName~OperatorViewModelTests|FullyQualifiedName~DiagnosticsLoggerTests"`.
- For any manual migration check, first close the application and back up `%APPDATA%\TranslatePccs\settings.json` outside the repository. Use only synthetic values, restore the backup afterward, and never point the public backend at synthetic credentials to infer authentication behavior.
- Enter a synthetic password, then change a layout setting to trigger persistence. Confirm `%APPDATA%\TranslatePccs\settings.json` contains neither the password value nor any case variant of an `AuthPassword` property.
- After making the backup, temporarily replace the settings file with a synthetic copy containing `AuthPassword` and `authPassword`; confirm both fields are removed while backend, direction, device, display, layout, and unknown future fields remain intact.
- Enter a synthetic backend URL containing userinfo, fragment credentials, `access_token`, and `client_secret`; change a layout setting to trigger persistence. Confirm credential components are absent, non-sensitive query parameters remain, and invalid or non-`ws`/`wss` URLs fall back to the public default.
- With diagnostics enabled and transcript diagnostics disabled, confirm transcript fields are `<redacted>`.
- With diagnostics enabled, confirm authentication username, audio device name, audio device ID, passwords, cookies, and Authorization values remain `<redacted>`.
- With transcript diagnostics explicitly enabled, confirm only transcript fields become visible; authentication and operator/device metadata remain `<redacted>`.
- With either transcript setting, confirm the configured hotword array and backend error-message text never appear as diagnostic fields; only count, character length, active state, acknowledged count, and error-message length may appear. With transcript diagnostics enabled, recognized/translated text may naturally contain the same words.
- Before sharing `%APPDATA%\TranslatePccs\settings.json`, confirm `AsrContextTermsText` contains no identifying names or internal terminology.
- Delete privacy-test logs and copied settings files after verification.
