# Manual Test Checklist

## Backend

- Confirm VoxBridge is already running on `192.168.1.31:8024`.
- Do not modify `/data/Qwen3-ASR` during this client test.

## Client Startup

- Start the WPF application.
- Confirm the backend URL defaults to `ws://192.168.1.31:8024/ws`.
- Confirm `ChineseToEnglish` and `EnglishToChinese` are available.
- Confirm at least one audio input appears.
- Confirm at least one monitor appears.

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
- Confirm it is borderless full-screen in FullScreen mode.
- Confirm the main target-language line is larger than the reference line.
