namespace TranslatePccs.App.Core;

public enum TranslationDirection
{
    ChineseToEnglish,
    EnglishToChinese
}

public static class TranslationDirectionExtensions
{
    public static string BackendLanguage(this TranslationDirection direction) =>
        direction switch
        {
            TranslationDirection.ChineseToEnglish => "Chinese",
            TranslationDirection.EnglishToChinese => "English",
            _ => throw new ArgumentOutOfRangeException(nameof(direction), direction, null)
        };

    public static string BackendTranslationDirection(this TranslationDirection direction) =>
        direction switch
        {
            TranslationDirection.ChineseToEnglish => "zh2en",
            TranslationDirection.EnglishToChinese => "en2zh",
            _ => throw new ArgumentOutOfRangeException(nameof(direction), direction, null)
        };

    public static string TargetLanguageLabel(this TranslationDirection direction) =>
        direction switch
        {
            TranslationDirection.ChineseToEnglish => "English",
            TranslationDirection.EnglishToChinese => "Chinese",
            _ => throw new ArgumentOutOfRangeException(nameof(direction), direction, null)
        };

    public static string SourceLanguageLabel(this TranslationDirection direction) =>
        direction switch
        {
            TranslationDirection.ChineseToEnglish => "Chinese",
            TranslationDirection.EnglishToChinese => "English",
            _ => throw new ArgumentOutOfRangeException(nameof(direction), direction, null)
        };
}
