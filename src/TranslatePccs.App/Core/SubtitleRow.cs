namespace TranslatePccs.App.Core;

public sealed record SubtitleRow(
    string SentenceId,
    string SourceText,
    string Translation,
    int Seq,
    long? TimestampMs);
