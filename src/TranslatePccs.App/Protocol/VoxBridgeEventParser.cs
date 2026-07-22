using System.Text.Json;

namespace TranslatePccs.App.Protocol;

public static class VoxBridgeEventParser
{
    public static VoxBridgeEvent Parse(string json)
    {
        using var document = JsonDocument.Parse(json);
        return Parse(document.RootElement);
    }

    public static VoxBridgeEvent Parse(ReadOnlyMemory<byte> utf8Json)
    {
        using var document = JsonDocument.Parse(utf8Json);
        return Parse(document.RootElement);
    }

    private static VoxBridgeEvent Parse(JsonElement root)
    {
        var rawType = ReadString(root, "type") ?? "";

        return new VoxBridgeEvent
        {
            Type = MapType(rawType),
            RawType = rawType,
            SentenceId = ReadString(root, "sentence_id"),
            Text = ReadString(root, "text"),
            StateText = ReadString(root, "state_text"),
            DeltaText = ReadString(root, "delta_text"),
            TextReset = ReadBool(root, "text_reset"),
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
            TimestampMs = ReadLong(root, "ts_ms"),
            SliceCommit = ReadBool(root, "slice_commit"),
            IsStable = ReadBool(root, "is_stable"),
            AsrContextActive = ReadBool(root, "asr_context_active"),
            AsrContextTermCount = ReadInt(root, "asr_context_term_count"),
            AsrContextChars = ReadInt(root, "asr_context_chars"),
            Stability = ReadStability(root)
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
            "translation_direction" => VoxBridgeEventType.TranslationDirection,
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

    private static bool? ReadBool(JsonElement root, string name) =>
        root.TryGetProperty(name, out var value) && value.ValueKind is JsonValueKind.True or JsonValueKind.False
            ? value.GetBoolean()
            : null;

    private static long? ReadLong(JsonElement root, string name) =>
        root.TryGetProperty(name, out var value) && value.TryGetInt64(out var result)
            ? result
            : null;

    private static VoxBridgeStability? ReadStability(JsonElement root)
    {
        if (!root.TryGetProperty("stability", out var value) || value.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        return new VoxBridgeStability
        {
            IsStable = ReadBool(value, "is_stable"),
            Phase = ReadString(value, "phase"),
            Reason = ReadString(value, "reason"),
            SentenceId = ReadString(value, "sentence_id"),
            SegmentId = ReadInt(value, "segment_id"),
            Seq = ReadInt(value, "seq"),
            CommittedCount = ReadInt(value, "committed_count"),
            TentativeChars = ReadInt(value, "tentative_chars"),
            UnstableChars = ReadInt(value, "unstable_chars")
        };
    }
}
