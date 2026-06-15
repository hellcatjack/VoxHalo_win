using System.Text.Json;

namespace TranslatePccs.App.Protocol;

public static class VoxBridgeEventParser
{
    public static VoxBridgeEvent Parse(string json)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        var rawType = ReadString(root, "type") ?? "";

        return new VoxBridgeEvent
        {
            Type = MapType(rawType),
            RawType = rawType,
            SentenceId = ReadString(root, "sentence_id"),
            Text = ReadString(root, "text"),
            TentativeText = ReadString(root, "tentative_text"),
            CommittedText = ReadString(root, "committed_text"),
            Translation = ReadString(root, "translation"),
            Language = ReadString(root, "language"),
            Message = ReadString(root, "message"),
            Reason = ReadString(root, "reason"),
            TranslationDirection = ReadString(root, "translation_direction"),
            TranslationSourceLanguage = ReadString(root, "translation_source_language"),
            TranslationTargetLanguage = ReadString(root, "translation_target_language"),
            Seq = ReadInt(root, "seq"),
            SampleRate = ReadInt(root, "sample_rate"),
            TimestampMs = ReadLong(root, "ts_ms")
        };
    }

    private static VoxBridgeEventType MapType(string rawType) =>
        rawType switch
        {
            "ready" => VoxBridgeEventType.Ready,
            "started" => VoxBridgeEventType.Started,
            "partial" => VoxBridgeEventType.Partial,
            "sentence_committed" => VoxBridgeEventType.SentenceCommitted,
            "sentence_updated" => VoxBridgeEventType.SentenceUpdated,
            "sentence_translation" => VoxBridgeEventType.SentenceTranslation,
            "sentence_reset" => VoxBridgeEventType.SentenceReset,
            "processing" => VoxBridgeEventType.Processing,
            "final" => VoxBridgeEventType.Final,
            "error" => VoxBridgeEventType.Error,
            "pong" => VoxBridgeEventType.Pong,
            _ => VoxBridgeEventType.Unknown
        };

    private static string? ReadString(JsonElement root, string name) =>
        root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private static int? ReadInt(JsonElement root, string name) =>
        root.TryGetProperty(name, out var value) && value.TryGetInt32(out var result)
            ? result
            : null;

    private static long? ReadLong(JsonElement root, string name) =>
        root.TryGetProperty(name, out var value) && value.TryGetInt64(out var result)
            ? result
            : null;
}
