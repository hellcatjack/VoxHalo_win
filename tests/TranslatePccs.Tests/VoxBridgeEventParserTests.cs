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
    public void ParsesStartedHotwordContextMetadata()
    {
        var parsed = VoxBridgeEventParser.Parse("""
            {
              "type":"started",
              "asr_context_active":true,
              "asr_context_term_count":2,
              "asr_context_chars":17
            }
            """);

        parsed.Type.Should().Be(VoxBridgeEventType.Started);
        parsed.AsrContextActive.Should().BeTrue();
        parsed.AsrContextTermCount.Should().Be(2);
        parsed.AsrContextChars.Should().Be(17);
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
    public void ParsesUtf8BackendMessageWithoutStringPreconversion()
    {
        var bytes = System.Text.Encoding.UTF8.GetBytes(
            """{"type":"sentence_translation","sentence_id":"abc-1","translation":"神是良善的","seq":5}""");

        var parsed = VoxBridgeEventParser.Parse(bytes.AsMemory());

        parsed.Type.Should().Be(VoxBridgeEventType.SentenceTranslation);
        parsed.SentenceId.Should().Be("abc-1");
        parsed.Translation.Should().Be("神是良善的");
        parsed.Seq.Should().Be(5);
    }

    [Fact]
    public void ParsesBackendIncrementalPartialFields()
    {
        var parsed = VoxBridgeEventParser.Parse("""
            {
              "type":"partial",
              "language":"English",
              "text":"First sentence. Second",
              "state_text":"First sentence. Second",
              "delta_text":" Second",
              "text_reset":false,
              "tentative_text":"Second",
              "committed_text":"First sentence.",
              "translation":"第一句。",
              "seq":9
            }
            """);

        parsed.Type.Should().Be(VoxBridgeEventType.Partial);
        parsed.StateText.Should().Be("First sentence. Second");
        parsed.DeltaText.Should().Be(" Second");
        parsed.TextReset.Should().BeFalse();
        parsed.TentativeText.Should().Be("Second");
        parsed.CommittedText.Should().Be("First sentence.");
        parsed.Translation.Should().Be("第一句。");
        parsed.Seq.Should().Be(9);
    }

    [Fact]
    public void ParsesBackendStabilityContractFields()
    {
        var parsed = VoxBridgeEventParser.Parse("""
            {
              "type":"sentence_updated",
              "sentence_id":"abc-1",
              "text":"Corrected source.",
              "language":"English",
              "seq":44,
              "ts_ms":1781901841676,
              "slice_commit":false,
              "is_stable":true,
              "stability":{
                "is_stable":true,
                "phase":"solidified",
                "reason":"sentence_updated",
                "sentence_id":"abc-1",
                "segment_id":3,
                "seq":44,
                "committed_count":7,
                "tentative_chars":0,
                "unstable_chars":0
              }
            }
            """);

        parsed.Type.Should().Be(VoxBridgeEventType.SentenceUpdated);
        parsed.SentenceId.Should().Be("abc-1");
        parsed.SliceCommit.Should().BeFalse();
        parsed.IsStable.Should().BeTrue();
        parsed.Stability.Should().NotBeNull();
        parsed.Stability!.IsStable.Should().BeTrue();
        parsed.Stability.Phase.Should().Be("solidified");
        parsed.Stability.Reason.Should().Be("sentence_updated");
        parsed.Stability.SentenceId.Should().Be("abc-1");
        parsed.Stability.SegmentId.Should().Be(3);
        parsed.Stability.Seq.Should().Be(44);
        parsed.Stability.CommittedCount.Should().Be(7);
        parsed.Stability.TentativeChars.Should().Be(0);
        parsed.Stability.UnstableChars.Should().Be(0);
    }

    [Fact]
    public void ParsesTranslationDirectionEvent()
    {
        var parsed = VoxBridgeEventParser.Parse("""
            {
              "type":"translation_direction",
              "translation_direction":"en2zh",
              "translation_source_language":"English",
              "translation_target_language":"Chinese"
            }
            """);

        parsed.Type.Should().Be(VoxBridgeEventType.TranslationDirection);
        parsed.TranslationDirection.Should().Be("en2zh");
        parsed.TranslationSourceLanguage.Should().Be("English");
        parsed.TranslationTargetLanguage.Should().Be("Chinese");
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
