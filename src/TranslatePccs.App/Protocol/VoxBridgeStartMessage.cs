using System.Text.Json;
using System.Text.Json.Serialization;
using TranslatePccs.App.Core;

namespace TranslatePccs.App.Protocol;

public sealed record VoxBridgeStartMessage(
    [property: JsonPropertyName("type")] string Type,
    [property: JsonPropertyName("language")] string Language,
    [property: JsonPropertyName("translation_direction")] string TranslationDirection,
    [property: JsonPropertyName("asr_context_terms")] IReadOnlyList<string> AsrContextTerms)
{
    public static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = null,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    public static VoxBridgeStartMessage Create(
        TranslationDirection direction,
        IReadOnlyList<string> asrContextTerms) =>
        new(
            "start",
            direction.BackendLanguage(),
            direction.BackendTranslationDirection(),
            asrContextTerms.ToArray());
}
