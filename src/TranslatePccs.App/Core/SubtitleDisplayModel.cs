namespace TranslatePccs.App.Core;

public sealed record SubtitleDisplayModel(
    string PrimaryText,
    string ReferenceText,
    string TargetLanguage,
    string SourceLanguage,
    bool IsProcessing)
{
    public static SubtitleDisplayModel Empty(TranslationDirection direction) =>
        new("", "", direction.TargetLanguageLabel(), direction.SourceLanguageLabel(), false);
}
