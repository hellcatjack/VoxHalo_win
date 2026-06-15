using TranslatePccs.App.Core;

namespace TranslatePccs.App.Settings;

public sealed record AppSettings(
    string BackendUrl,
    TranslationDirection Direction,
    string? PreferredAudioDeviceId,
    string? PreferredMonitorDeviceName,
    DisplayMode DisplayMode)
{
    public static AppSettings Defaults { get; } = new(
        "ws://192.168.1.31:8024/ws",
        TranslationDirection.ChineseToEnglish,
        null,
        null,
        DisplayMode.FullScreen);
}
