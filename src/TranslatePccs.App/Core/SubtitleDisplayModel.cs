using System.Text;

namespace TranslatePccs.App.Core;

public sealed record SubtitleDisplayModel
{
    private const int MaxPrimaryStreamCharacters = 480;
    private const string TrimmedPrefix = "...";
    private readonly string[] _stablePrimarySegments;
    private readonly string[] _primarySegments;
    private readonly string _stablePrimaryText;
    private readonly string _primaryText;
    private IReadOnlyList<string>? _referenceSegments;

    public SubtitleDisplayModel(
        IReadOnlyList<string> stablePrimaryLines,
        string activePrimaryText,
        string referenceText,
        string targetLanguage,
        string sourceLanguage,
        bool isProcessing)
    {
        StablePrimaryLines = stablePrimaryLines;
        ActivePrimaryText = activePrimaryText;
        ReferenceText = referenceText;
        TargetLanguage = targetLanguage;
        SourceLanguage = sourceLanguage;
        IsProcessing = isProcessing;

        _stablePrimarySegments = NormalizeSegments(stablePrimaryLines);
        var activePrimarySegment = NormalizeSubtitleSegment(activePrimaryText);
        _primarySegments = BuildPrimarySegments(_stablePrimarySegments, activePrimarySegment);
        _stablePrimaryText = JoinSubtitleStream(_stablePrimarySegments);
        _primaryText = LimitRecentText(JoinSubtitleStream(_primarySegments));
    }

    public SubtitleDisplayModel(
        string primaryText,
        string referenceText,
        string targetLanguage,
        string sourceLanguage,
        bool isProcessing)
        : this(
            [],
            primaryText,
            referenceText,
            targetLanguage,
            sourceLanguage,
            isProcessing)
    {
    }

    internal SubtitleDisplayModel(
        string[] stablePrimaryLines,
        string activePrimaryText,
        string referenceText,
        string targetLanguage,
        string sourceLanguage,
        bool isProcessing,
        string[] primarySegments,
        string[] referenceSegments)
    {
        StablePrimaryLines = stablePrimaryLines;
        ActivePrimaryText = activePrimaryText;
        ReferenceText = referenceText;
        TargetLanguage = targetLanguage;
        SourceLanguage = sourceLanguage;
        IsProcessing = isProcessing;

        _stablePrimarySegments = stablePrimaryLines;
        _primarySegments = primarySegments;
        _stablePrimaryText = JoinSubtitleStream(_stablePrimarySegments);
        _primaryText = LimitRecentText(JoinSubtitleStream(_primarySegments));
        _referenceSegments = referenceSegments;
    }

    public IReadOnlyList<string> StablePrimaryLines { get; }

    public string ActivePrimaryText { get; }

    public string ReferenceText { get; }

    public string TargetLanguage { get; }

    public string SourceLanguage { get; }

    public bool IsProcessing { get; }

    public string StablePrimaryText => _stablePrimaryText;

    public string PrimaryText => _primaryText;

    public IReadOnlyList<string> PrimarySegments => _primarySegments;

    public IReadOnlyList<string> ReferenceSegments
    {
        get
        {
            if (_referenceSegments is { Count: > 0 })
            {
                return _referenceSegments;
            }

            _referenceSegments = string.IsNullOrWhiteSpace(ReferenceText)
                ? []
                : NormalizeSegments([ReferenceText]);
            return _referenceSegments;
        }
        init
        {
            _referenceSegments = value is null ? [] : NormalizeSegments(value);
        }
    }

    public static SubtitleDisplayModel Empty(TranslationDirection direction) =>
        new([], "", "", direction.TargetLanguageLabel(), direction.SourceLanguageLabel(), false);

    private static string[] NormalizeSegments(IEnumerable<string?> segments) =>
        segments
            .Where(segment => !string.IsNullOrWhiteSpace(segment))
            .Select(segment => NormalizeSubtitleSegment(segment!))
            .Where(segment => segment.Length > 0)
            .ToArray();

    private static string[] BuildPrimarySegments(IReadOnlyList<string> stablePrimarySegments, string activePrimarySegment) =>
        stablePrimarySegments
            .Append(activePrimarySegment)
            .Where(segment => !string.IsNullOrWhiteSpace(segment))
            .ToArray();

    private static string JoinSubtitleStream(IEnumerable<string> segments) =>
        string.Join(" ", segments.Where(segment => !string.IsNullOrWhiteSpace(segment)));

    private static string NormalizeSubtitleSegment(string segment) =>
        CollapseWhitespace(segment);

    private static string CollapseWhitespace(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return "";
        }

        StringBuilder? builder = null;
        var pendingSpace = false;
        for (var index = 0; index < text.Length; index++)
        {
            var character = text[index];
            if (char.IsWhiteSpace(character))
            {
                if (builder is not null || index > 0)
                {
                    pendingSpace = true;
                }

                continue;
            }

            if (builder is null)
            {
                if (pendingSpace || index > 0 && char.IsWhiteSpace(text[index - 1]))
                {
                    builder = new StringBuilder(text.Length);
                    builder.Append(text.AsSpan(0, index).Trim());
                }
            }

            if (builder is not null)
            {
                if (pendingSpace && builder.Length > 0)
                {
                    builder.Append(' ');
                }

                builder.Append(character);
            }

            pendingSpace = false;
        }

        return builder is null
            ? text.Trim()
            : builder.ToString();
    }

    private static string LimitRecentText(string text)
    {
        if (text.Length <= MaxPrimaryStreamCharacters)
        {
            return text;
        }

        var start = text.Length - MaxPrimaryStreamCharacters;
        var nextSpace = text.IndexOf(' ', start);
        if (nextSpace >= 0 && nextSpace < text.Length - 1)
        {
            start = nextSpace + 1;
        }

        return TrimmedPrefix + text[start..].TrimStart();
    }
}
