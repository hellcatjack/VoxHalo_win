using System.Text.Json.Serialization;
using TranslatePccs.App.Core;

namespace TranslatePccs.App.Settings;

public sealed record AppSettings(
    string BackendUrl,
    TranslationDirection Direction,
    string? PreferredAudioDeviceId,
    string? PreferredMonitorDeviceName,
    DisplayMode DisplayMode,
    double TopTranslationAreaHeight = 264,
    double TopTranslationFontSize = 36,
    double TopTranslationTopOffset = 0,
    string TopTranslationColor = "#FFFFFF",
    string AuthUsername = "admin",
    [property: JsonIgnore] string AuthPassword = "",
    double RecognitionSubtitleAreaHeight = 96,
    double RecognitionSubtitleFontSize = 24,
    double RecognitionSubtitleBottomOffset = 0,
    string RecognitionSubtitleColor = "#F4F4F4",
    string AsrContextTermsText = "")
{
    public const string PublicBackendUrl = "wss://ushome.amycat.com:18024/ws";
    public const string LegacyInternalBackendUrl = "ws://192.168.1.31:8024/ws";
    public const double DefaultTopTranslationAreaHeight = 264;
    public const double MinTopTranslationAreaHeight = 120;
    public const double MaxTopTranslationAreaHeight = 640;
    public const double DefaultTopTranslationFontSize = 36;
    public const double MinTopTranslationFontSize = 18;
    public const double MaxTopTranslationFontSize = 56;
    public const double DefaultTopTranslationTopOffset = 0;
    public const double MinTopTranslationTopOffset = 0;
    public const double MaxTopTranslationTopOffset = 900;
    public const string DefaultTopTranslationColor = "#FFFFFF";
    public const string DefaultAuthUsername = "admin";
    public const double DefaultRecognitionSubtitleAreaHeight = 96;
    public const double MinRecognitionSubtitleAreaHeight = 48;
    public const double MaxRecognitionSubtitleAreaHeight = 360;
    public const double DefaultRecognitionSubtitleFontSize = 24;
    public const double MinRecognitionSubtitleFontSize = 16;
    public const double MaxRecognitionSubtitleFontSize = 42;
    public const double DefaultRecognitionSubtitleBottomOffset = 0;
    public const double MinRecognitionSubtitleBottomOffset = 0;
    public const double MaxRecognitionSubtitleBottomOffset = 900;
    public const string DefaultRecognitionSubtitleColor = "#F4F4F4";

    public static AppSettings Defaults { get; } = new(
        PublicBackendUrl,
        TranslationDirection.ChineseToEnglish,
        null,
        null,
        DisplayMode.Overlay,
        DefaultTopTranslationAreaHeight,
        DefaultTopTranslationFontSize,
        DefaultTopTranslationTopOffset,
        DefaultTopTranslationColor,
        DefaultAuthUsername,
        "",
        DefaultRecognitionSubtitleAreaHeight,
        DefaultRecognitionSubtitleFontSize,
        DefaultRecognitionSubtitleBottomOffset,
        DefaultRecognitionSubtitleColor,
        "");

    public static double NormalizeTopTranslationAreaHeight(double value) =>
        NormalizeNumber(value, DefaultTopTranslationAreaHeight, MinTopTranslationAreaHeight, MaxTopTranslationAreaHeight);

    public static double NormalizeTopTranslationFontSize(double value) =>
        NormalizeNumber(value, DefaultTopTranslationFontSize, MinTopTranslationFontSize, MaxTopTranslationFontSize);

    public static double NormalizeTopTranslationTopOffset(double value) =>
        NormalizeNumber(value, DefaultTopTranslationTopOffset, MinTopTranslationTopOffset, MaxTopTranslationTopOffset);

    public static string NormalizeTopTranslationColor(string? value)
    {
        var normalized = value?.Trim() ?? "";
        if (normalized.Length != 7 || normalized[0] != '#')
        {
            return DefaultTopTranslationColor;
        }

        return normalized.Skip(1).All(Uri.IsHexDigit)
            ? normalized.ToUpperInvariant()
            : DefaultTopTranslationColor;
    }

    public static double NormalizeRecognitionSubtitleAreaHeight(double value) =>
        NormalizeNumber(value, DefaultRecognitionSubtitleAreaHeight, MinRecognitionSubtitleAreaHeight, MaxRecognitionSubtitleAreaHeight);

    public static double NormalizeRecognitionSubtitleFontSize(double value) =>
        NormalizeNumber(value, DefaultRecognitionSubtitleFontSize, MinRecognitionSubtitleFontSize, MaxRecognitionSubtitleFontSize);

    public static double NormalizeRecognitionSubtitleBottomOffset(double value) =>
        NormalizeNumber(value, DefaultRecognitionSubtitleBottomOffset, MinRecognitionSubtitleBottomOffset, MaxRecognitionSubtitleBottomOffset);

    public static string NormalizeRecognitionSubtitleColor(string? value) =>
        NormalizeColor(value, DefaultRecognitionSubtitleColor);

    public static string NormalizeAuthUsername(string? value) =>
        string.IsNullOrWhiteSpace(value) ? DefaultAuthUsername : value.Trim();

    public static string NormalizeAsrContextTermsText(string? value) => value ?? "";

    public static double CalculateTopTranslationLineHeight(double fontSize) =>
        Math.Round(NormalizeTopTranslationFontSize(fontSize) * 1.22);

    public static double CalculateRecognitionSubtitleLineHeight(double fontSize) =>
        Math.Round(NormalizeRecognitionSubtitleFontSize(fontSize) * 1.33);

    private static string NormalizeColor(string? value, string fallback)
    {
        var normalized = value?.Trim() ?? "";
        if (normalized.Length != 7 || normalized[0] != '#')
        {
            return fallback;
        }

        return normalized.Skip(1).All(Uri.IsHexDigit)
            ? normalized.ToUpperInvariant()
            : fallback;
    }

    private static double NormalizeNumber(double value, double fallback, double min, double max)
    {
        if (double.IsNaN(value) || double.IsInfinity(value) || value <= 0)
        {
            return fallback;
        }

        return Math.Clamp(value, min, max);
    }
}
