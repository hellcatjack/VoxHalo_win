namespace TranslatePccs.App.Protocol;

public enum VoxBridgeEventType
{
    Unknown,
    Ready,
    Started,
    Partial,
    SentenceCommitted,
    SentenceUpdated,
    SentenceTranslation,
    SentenceReset,
    Processing,
    Final,
    Error,
    Pong
}

public sealed record VoxBridgeEvent
{
    public required VoxBridgeEventType Type { get; init; }
    public required string RawType { get; init; }
    public string? SentenceId { get; init; }
    public string? Text { get; init; }
    public string? TentativeText { get; init; }
    public string? CommittedText { get; init; }
    public string? Translation { get; init; }
    public string? Language { get; init; }
    public string? Message { get; init; }
    public string? Reason { get; init; }
    public string? TranslationDirection { get; init; }
    public string? TranslationSourceLanguage { get; init; }
    public string? TranslationTargetLanguage { get; init; }
    public int? Seq { get; init; }
    public int? SampleRate { get; init; }
    public long? TimestampMs { get; init; }
}
