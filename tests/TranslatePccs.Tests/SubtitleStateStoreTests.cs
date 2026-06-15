using FluentAssertions;
using TranslatePccs.App.Core;
using TranslatePccs.App.Protocol;

namespace TranslatePccs.Tests;

public sealed class SubtitleStateStoreTests
{
    [Fact]
    public void TranslationBecomesPrimaryText()
    {
        var store = new SubtitleStateStore(TranslationDirection.ChineseToEnglish);

        store.Apply(new VoxBridgeEvent { Type = VoxBridgeEventType.SentenceCommitted, RawType = "sentence_committed", SentenceId = "s1", Text = "神是良善的", Seq = 1 });
        store.Apply(new VoxBridgeEvent { Type = VoxBridgeEventType.SentenceTranslation, RawType = "sentence_translation", SentenceId = "s1", Translation = "God is good", Seq = 2 });

        var display = store.Current;
        display.PrimaryText.Should().Be("God is good");
        display.ReferenceText.Should().Be("神是良善的");
        display.TargetLanguage.Should().Be("English");
        display.SourceLanguage.Should().Be("Chinese");
    }

    [Fact]
    public void PartialUpdatesReferenceButKeepsStablePrimary()
    {
        var store = new SubtitleStateStore(TranslationDirection.EnglishToChinese);
        store.Apply(new VoxBridgeEvent { Type = VoxBridgeEventType.SentenceCommitted, RawType = "sentence_committed", SentenceId = "s1", Text = "God is good.", Seq = 1 });
        store.Apply(new VoxBridgeEvent { Type = VoxBridgeEventType.SentenceTranslation, RawType = "sentence_translation", SentenceId = "s1", Translation = "神是良善的。", Seq = 2 });

        store.Apply(new VoxBridgeEvent { Type = VoxBridgeEventType.Partial, RawType = "partial", TentativeText = "God is good. All the time", Seq = 3 });

        store.Current.PrimaryText.Should().Be("神是良善的。");
        store.Current.ReferenceText.Should().Be("God is good. All the time");
    }

    [Fact]
    public void SentenceUpdateClearsStaleTranslation()
    {
        var store = new SubtitleStateStore(TranslationDirection.ChineseToEnglish);
        store.Apply(new VoxBridgeEvent { Type = VoxBridgeEventType.SentenceCommitted, RawType = "sentence_committed", SentenceId = "s1", Text = "旧文本", Seq = 1 });
        store.Apply(new VoxBridgeEvent { Type = VoxBridgeEventType.SentenceTranslation, RawType = "sentence_translation", SentenceId = "s1", Translation = "Old text", Seq = 2 });
        store.Apply(new VoxBridgeEvent { Type = VoxBridgeEventType.SentenceUpdated, RawType = "sentence_updated", SentenceId = "s1", Text = "新文本", Seq = 3 });

        store.Current.PrimaryText.Should().Be("");
        store.Current.ReferenceText.Should().Be("新文本");
    }

    [Fact]
    public void ResetClearsRowsAndDisplayText()
    {
        var store = new SubtitleStateStore(TranslationDirection.ChineseToEnglish);
        store.Apply(new VoxBridgeEvent { Type = VoxBridgeEventType.SentenceCommitted, RawType = "sentence_committed", SentenceId = "s1", Text = "神爱世人", Seq = 1 });
        store.Apply(new VoxBridgeEvent { Type = VoxBridgeEventType.SentenceTranslation, RawType = "sentence_translation", SentenceId = "s1", Translation = "God loves the world", Seq = 2 });

        store.Apply(new VoxBridgeEvent { Type = VoxBridgeEventType.SentenceReset, RawType = "sentence_reset", Reason = "final_redecode" });

        store.Current.PrimaryText.Should().Be("");
        store.Current.ReferenceText.Should().Be("");
    }
}
