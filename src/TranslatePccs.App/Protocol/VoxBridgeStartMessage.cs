using System.Text.Json;
using System.Text.Json.Serialization;
using TranslatePccs.App.Core;

namespace TranslatePccs.App.Protocol;

public sealed record VoxBridgeStartMessage(
    [property: JsonPropertyName("type")] string Type,
    [property: JsonPropertyName("language")] string Language,
    [property: JsonPropertyName("translation_direction")] string TranslationDirection)
{
    public static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = null,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    public static VoxBridgeStartMessage Create(TranslationDirection direction) =>
        new("start", direction.BackendLanguage(), direction.BackendTranslationDirection());
}
