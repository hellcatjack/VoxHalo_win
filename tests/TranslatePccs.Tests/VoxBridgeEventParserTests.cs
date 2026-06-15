using FluentAssertions;
using TranslatePccs.App.Protocol;

namespace TranslatePccs.Tests;

public sealed class VoxBridgeEventParserTests
{
    [Fact]
    public void ParsesReadyEvent()
    {
        var parsed = VoxBridgeEventParser.Parse("""{"type":"ready","sample_rate":16000,"translation_direction":"zh2en"}""");

        parsed.Type.Should().Be(VoxBridgeEventType.Ready);
        parsed.SampleRate.Should().Be(16000);
        parsed.TranslationDirection.Should().Be("zh2en");
    }

    [Fact]
    public void ParsesSentenceTranslationEvent()
    {
        var parsed = VoxBridgeEventParser.Parse("""{"type":"sentence_translation","sentence_id":"abc-1","translation":"God is good","seq":5}""");

        parsed.Type.Should().Be(VoxBridgeEventType.SentenceTranslation);
        parsed.SentenceId.Should().Be("abc-1");
        parsed.Translation.Should().Be("God is good");
        parsed.Seq.Should().Be(5);
    }

    [Fact]
    public void UnknownEventIsPreservedForLogging()
    {
        var parsed = VoxBridgeEventParser.Parse("""{"type":"future_event","message":"hello"}""");

        parsed.Type.Should().Be(VoxBridgeEventType.Unknown);
        parsed.RawType.Should().Be("future_event");
        parsed.Message.Should().Be("hello");
    }
}
