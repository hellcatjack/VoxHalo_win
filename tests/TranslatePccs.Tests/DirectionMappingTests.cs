using System.Text.Json;
using FluentAssertions;
using TranslatePccs.App.Core;
using TranslatePccs.App.Protocol;

namespace TranslatePccs.Tests;

public sealed class DirectionMappingTests
{
    [Theory]
    [InlineData(TranslationDirection.ChineseToEnglish, "Chinese", "zh2en", "English", "Chinese")]
    [InlineData(TranslationDirection.EnglishToChinese, "English", "en2zh", "Chinese", "English")]
    public void DirectionMapsToBackendAndDisplayLanguages(
        TranslationDirection direction,
        string backendLanguage,
        string backendDirection,
        string targetLanguage,
        string sourceLanguage)
    {
        direction.BackendLanguage().Should().Be(backendLanguage);
        direction.BackendTranslationDirection().Should().Be(backendDirection);
        direction.TargetLanguageLabel().Should().Be(targetLanguage);
        direction.SourceLanguageLabel().Should().Be(sourceLanguage);
    }

    [Fact]
    public void StartPayloadUsesVoxBridgeProtocolNames()
    {
        var message = VoxBridgeStartMessage.Create(TranslationDirection.EnglishToChinese, []);

        var json = JsonSerializer.Serialize(message, VoxBridgeStartMessage.JsonOptions);

        json.Should().Contain("\"type\":\"start\"");
        json.Should().Contain("\"language\":\"English\"");
        json.Should().Contain("\"translation_direction\":\"en2zh\"");
        json.Should().Contain("\"asr_context_terms\":[]");
    }
}
