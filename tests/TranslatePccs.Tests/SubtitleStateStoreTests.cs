using FluentAssertions;
using TranslatePccs.App.Core;
using TranslatePccs.App.Protocol;

namespace TranslatePccs.Tests;

public sealed class SubtitleStateStoreTests
{
    [Fact]
    public void LongSessionRetainsOnlyRecentRowsAndDisplayedSegments()
    {
        var store = new SubtitleStateStore(TranslationDirection.EnglishToChinese);

        for (var index = 0; index < 2000; index++)
        {
            AddTranslatedSentence(
                store,
                $"s{index}",
                $"source {index}.",
                $"translation {index}.",
                index * 2);
        }

        store.Rows.Should().HaveCount(48);
        store.Rows.Select(row => row.SentenceId)
            .Should().Equal(Enumerable.Range(1952, 48).Select(index => $"s{index}"));
        store.Current.PrimarySegments.Should().HaveCount(24);
        store.Current.PrimarySegments.Should().Equal(
            Enumerable.Range(1976, 24).Select(index => $"translation {index}."));
        store.Current.ReferenceSegments.Should().HaveCount(24);
        store.Current.ReferenceSegments.Should().Equal(
            Enumerable.Range(1976, 24).Select(index => $"source {index}."));
    }

    [Fact]
    public void LargeCumulativePartialAggregatesRetainOnlyARecentTail()
    {
        var store = new SubtitleStateStore(TranslationDirection.EnglishToChinese);
        var historicalText = new string('x', 100_000);

        store.Apply(new VoxBridgeEvent
        {
            Type = VoxBridgeEventType.Partial,
            RawType = "partial",
            TentativeText = "current live source",
            CommittedText = $"{historicalText} recent source.",
            Translation = $"{historicalText} recent translation."
        });

        store.Current.PrimaryText.Length.Should().BeLessThan(20_000);
        store.Current.PrimaryText.Should().EndWith("recent translation.");
        store.Current.PrimarySegments[0].Length.Should().BeLessThan(20_000);
        store.Current.ReferenceSegments[0].Length.Should().BeLessThan(20_000);
        store.Current.ReferenceSegments[0].Should().EndWith("recent source.");
        store.Current.ReferenceText.Should().Be("current live source");
    }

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
    public void PartialUpdatesReferenceWithLiveRecognizedTextWithoutChangingTranslation()
    {
        var store = new SubtitleStateStore(TranslationDirection.EnglishToChinese);
        store.Apply(new VoxBridgeEvent { Type = VoxBridgeEventType.SentenceCommitted, RawType = "sentence_committed", SentenceId = "s1", Text = "God is good.", Seq = 1 });
        store.Apply(new VoxBridgeEvent { Type = VoxBridgeEventType.SentenceTranslation, RawType = "sentence_translation", SentenceId = "s1", Translation = "神是良善的。", Seq = 2 });

        store.Apply(new VoxBridgeEvent { Type = VoxBridgeEventType.Partial, RawType = "partial", TentativeText = "God is good. All the time", Seq = 3 });

        store.Current.PrimaryText.Should().Be("神是良善的。");
        store.Current.ReferenceText.Should().Be("All the time");
    }

    [Fact]
    public void PartialBeforeCommitShowsTentativeReferenceImmediately()
    {
        var store = new SubtitleStateStore(TranslationDirection.EnglishToChinese);

        store.Apply(new VoxBridgeEvent { Type = VoxBridgeEventType.Partial, RawType = "partial", TentativeText = "God is good and", Seq = 1 });
        store.Current.ReferenceText.Should().Be("God is good and");

        store.Apply(new VoxBridgeEvent { Type = VoxBridgeEventType.SentenceCommitted, RawType = "sentence_committed", SentenceId = "s1", Text = "God is good.", Seq = 2 });

        store.Current.ReferenceText.Should().Be("God is good.");
    }

    [Fact]
    public void HistoricalSourceUpdateDoesNotReplaceLowerLatestRecognizedSentence()
    {
        var store = new SubtitleStateStore(TranslationDirection.EnglishToChinese);

        store.Apply(new VoxBridgeEvent { Type = VoxBridgeEventType.SentenceCommitted, RawType = "sentence_committed", SentenceId = "s1", Text = "First recognized sentence.", Seq = 1 });
        store.Apply(new VoxBridgeEvent { Type = VoxBridgeEventType.SentenceCommitted, RawType = "sentence_committed", SentenceId = "s2", Text = "Second recognized sentence.", Seq = 2 });

        store.Apply(new VoxBridgeEvent { Type = VoxBridgeEventType.SentenceUpdated, RawType = "sentence_updated", SentenceId = "s1", Text = "Corrected first recognized sentence.", Seq = 3 });

        store.Current.ReferenceText.Should().Be("Second recognized sentence.");
    }

    [Fact]
    public void SentenceUpdatePreservesDisplayedTranslation()
    {
        var store = new SubtitleStateStore(TranslationDirection.ChineseToEnglish);
        store.Apply(new VoxBridgeEvent { Type = VoxBridgeEventType.SentenceCommitted, RawType = "sentence_committed", SentenceId = "s1", Text = "旧文本", Seq = 1 });
        store.Apply(new VoxBridgeEvent { Type = VoxBridgeEventType.SentenceTranslation, RawType = "sentence_translation", SentenceId = "s1", Translation = "Old text", Seq = 2 });
        store.Apply(new VoxBridgeEvent { Type = VoxBridgeEventType.SentenceUpdated, RawType = "sentence_updated", SentenceId = "s1", Text = "新文本", Seq = 3 });

        store.Current.PrimaryText.Should().Be("Old text");
        store.Current.ReferenceText.Should().Be("新文本");
    }

    [Fact]
    public void TranslationArrivingBeforeSourceIsDisplayedAndPreserved()
    {
        var store = new SubtitleStateStore(TranslationDirection.EnglishToChinese);

        store.Apply(new VoxBridgeEvent
        {
            Type = VoxBridgeEventType.SentenceTranslation,
            RawType = "sentence_translation",
            SentenceId = "s1",
            Translation = "Translation one",
            Seq = 2
        });

        store.Current.PrimarySegments.Should().Equal("Translation one");
        store.Current.ReferenceText.Should().Be("");

        store.Apply(new VoxBridgeEvent
        {
            Type = VoxBridgeEventType.SentenceCommitted,
            RawType = "sentence_committed",
            SentenceId = "s1",
            Text = "Source one.",
            Seq = 1
        });

        store.Current.PrimarySegments.Should().Equal("Translation one");
        store.Current.ReferenceText.Should().Be("Source one.");
    }

    [Fact]
    public void SentenceUpdateKeepsDisplayedTranslationUntilReplacementTranslationArrives()
    {
        var store = new SubtitleStateStore(TranslationDirection.EnglishToChinese);
        store.Apply(new VoxBridgeEvent { Type = VoxBridgeEventType.SentenceCommitted, RawType = "sentence_committed", SentenceId = "s1", Text = "Old source", Seq = 1 });
        store.Apply(new VoxBridgeEvent { Type = VoxBridgeEventType.SentenceTranslation, RawType = "sentence_translation", SentenceId = "s1", Translation = "Old translation", Seq = 2 });

        store.Apply(new VoxBridgeEvent { Type = VoxBridgeEventType.SentenceUpdated, RawType = "sentence_updated", SentenceId = "s1", Text = "Corrected source", Seq = 3 });

        store.Current.ActivePrimaryText.Should().Be("Old translation");
        store.Current.PrimarySegments.Should().Equal("Old translation");

        store.Apply(new VoxBridgeEvent { Type = VoxBridgeEventType.SentenceTranslation, RawType = "sentence_translation", SentenceId = "s1", Translation = "Corrected translation", Seq = 4 });

        store.Current.ActivePrimaryText.Should().Be("Corrected translation");
        store.Current.PrimarySegments.Should().Equal("Corrected translation");
    }

    [Fact]
    public void PrimaryTextShowsRecentTranslationsAsContinuousStream()
    {
        var store = new SubtitleStateStore(TranslationDirection.EnglishToChinese);

        for (var index = 1; index <= 4; index++)
        {
            var sentenceId = $"s{index}";
            store.Apply(new VoxBridgeEvent
            {
                Type = VoxBridgeEventType.SentenceCommitted,
                RawType = "sentence_committed",
                SentenceId = sentenceId,
                Text = $"Source {index}",
                Seq = index * 2 - 1
            });
            store.Apply(new VoxBridgeEvent
            {
                Type = VoxBridgeEventType.SentenceTranslation,
                RawType = "sentence_translation",
                SentenceId = sentenceId,
                Translation = $"Translation {index}",
                Seq = index * 2
            });
        }

        store.Current.PrimaryText.Should().Be("Translation 1 Translation 2 Translation 3 Translation 4");
        store.Current.PrimaryText.Should().NotContain(Environment.NewLine);
        store.Current.ReferenceText.Should().Be("Source 4");
    }

    [Fact]
    public void ReferenceSegmentsRetainRecentRecognizedSentencesForVerticalScroll()
    {
        var store = new SubtitleStateStore(TranslationDirection.EnglishToChinese);

        for (var index = 1; index <= 4; index++)
        {
            store.Apply(new VoxBridgeEvent
            {
                Type = VoxBridgeEventType.SentenceCommitted,
                RawType = "sentence_committed",
                SentenceId = $"s{index}",
                Text = $"Recognized sentence {index}.",
                Seq = index
            });
        }

        store.Current.ReferenceText.Should().Be("Recognized sentence 4.");
        store.Current.ReferenceSegments.Should().Equal(
            "Recognized sentence 1.",
            "Recognized sentence 2.",
            "Recognized sentence 3.",
            "Recognized sentence 4.");
    }

    [Fact]
    public void ReferenceSegmentsAppendLivePartialAfterCommittedRecognition()
    {
        var store = new SubtitleStateStore(TranslationDirection.EnglishToChinese);

        store.Apply(new VoxBridgeEvent
        {
            Type = VoxBridgeEventType.SentenceCommitted,
            RawType = "sentence_committed",
            SentenceId = "s1",
            Text = "Recognized sentence one.",
            Seq = 1
        });
        store.Apply(new VoxBridgeEvent
        {
            Type = VoxBridgeEventType.Partial,
            RawType = "partial",
            TentativeText = "Recognized sentence two is still live",
            Seq = 2
        });

        store.Current.ReferenceText.Should().Be("Recognized sentence two is still live");
        store.Current.ReferenceSegments.Should().Equal(
            "Recognized sentence one.",
            "Recognized sentence two is still live");
    }

    [Fact]
    public void PartialCommittedAggregateKeepsShortRecognizedSentenceWhenLiveReferenceAdvances()
    {
        var store = new SubtitleStateStore(TranslationDirection.ChineseToEnglish);
        AddTranslatedSentence(store, "s1", "Opening source.", "Opening translation.", 1);

        store.Apply(new VoxBridgeEvent
        {
            Type = VoxBridgeEventType.Partial,
            RawType = "partial",
            TentativeText = "Short phrase.",
            Seq = 3
        });

        store.Current.ReferenceSegments.Should().Equal("Opening source.", "Short phrase.");

        store.Apply(new VoxBridgeEvent
        {
            Type = VoxBridgeEventType.Partial,
            RawType = "partial",
            Text = "Opening source. Short phrase. Next live phrase",
            CommittedText = "Opening source. Short phrase.",
            TentativeText = "Next live phrase",
            Translation = "Opening translation. Short phrase translation.",
            Seq = 4
        });

        store.Current.ReferenceSegments.Should().Equal(
            "Opening source.",
            "Short phrase.",
            "Next live phrase");
        store.Current.PrimarySegments.Should().Equal(
            "Opening translation.",
            "Short phrase translation.");
    }

    [Fact]
    public void LaterSentenceEventsReplacePartialCommittedAggregateFallbackWithoutDuplicating()
    {
        var store = new SubtitleStateStore(TranslationDirection.ChineseToEnglish);
        AddTranslatedSentence(store, "s1", "Opening source.", "Opening translation.", 1);

        store.Apply(new VoxBridgeEvent
        {
            Type = VoxBridgeEventType.Partial,
            RawType = "partial",
            Text = "Opening source. Short phrase. Next live phrase",
            CommittedText = "Opening source. Short phrase.",
            TentativeText = "Next live phrase",
            Translation = "Opening translation. Short phrase translation.",
            Seq = 3
        });
        store.Apply(new VoxBridgeEvent
        {
            Type = VoxBridgeEventType.SentenceCommitted,
            RawType = "sentence_committed",
            SentenceId = "s2",
            Text = "Short phrase.",
            Seq = 4
        });
        store.Apply(new VoxBridgeEvent
        {
            Type = VoxBridgeEventType.SentenceTranslation,
            RawType = "sentence_translation",
            SentenceId = "s2",
            Translation = "Short phrase translation.",
            Seq = 5
        });

        store.Current.ReferenceSegments.Should().Equal(
            "Opening source.",
            "Short phrase.");
        store.Current.PrimarySegments.Should().Equal(
            "Opening translation.",
            "Short phrase translation.");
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

    [Fact]
    public void FinalCommitReconcileResetClearsDisplayedRowsForBackendRebuild()
    {
        var store = new SubtitleStateStore(TranslationDirection.EnglishToChinese);
        AddTranslatedSentence(store, "s1", "Opening source.", "Opening translation.", 1);
        AddTranslatedSentence(store, "s2", "Middle source.", "Middle translation.", 3);
        AddTranslatedSentence(store, "s3", "Tail source.", "Tail translation.", 5);

        store.Apply(new VoxBridgeEvent
        {
            Type = VoxBridgeEventType.SentenceReset,
            RawType = "sentence_reset",
            Reason = "final_commit_reconcile"
        });

        store.Current.PrimaryText.Should().Be("");
        store.Current.ReferenceText.Should().Be("");
        store.Rows.Should().BeEmpty();
    }

    [Fact]
    public void FinalCommitReconcileReplayBuildsOnlyBackendCanonicalRows()
    {
        var store = new SubtitleStateStore(TranslationDirection.EnglishToChinese);
        AddTranslatedSentence(store, "s1", "Opening source.", "Opening translation.", 1);
        AddTranslatedSentence(store, "s2", "Tail source one.", "Old tail translation one.", 3);
        AddTranslatedSentence(store, "s3", "Tail source two.", "Old tail translation two.", 5);

        store.Apply(new VoxBridgeEvent
        {
            Type = VoxBridgeEventType.SentenceReset,
            RawType = "sentence_reset",
            Reason = "final_commit_reconcile"
        });
        AddTranslatedSentence(store, "r1", "Tail source one.", "Reconciled tail translation one.", 7);
        AddTranslatedSentence(store, "r2", "Tail source two.", "Reconciled tail translation two.", 9);
        store.Apply(new VoxBridgeEvent
        {
            Type = VoxBridgeEventType.Final,
            RawType = "final",
            Translation = "Reconciled tail translation one. Reconciled tail translation two.",
            Seq = 11
        });

        store.Current.PrimarySegments.Should().Equal(
            "Reconciled tail translation one.",
            "Reconciled tail translation two.");
        store.Current.ReferenceText.Should().Be("Tail source two.");
        store.Rows.Select(row => row.SentenceId).Should().Equal("r1", "r2");
    }

    [Fact]
    public void RepeatedTranslationForSameSentenceUpdatesActiveLineWithoutStableHistory()
    {
        var store = new SubtitleStateStore(TranslationDirection.EnglishToChinese);

        store.Apply(new VoxBridgeEvent { Type = VoxBridgeEventType.SentenceCommitted, RawType = "sentence_committed", SentenceId = "s1", Text = "In the beginning", Seq = 1 });
        store.Apply(new VoxBridgeEvent { Type = VoxBridgeEventType.SentenceTranslation, RawType = "sentence_translation", SentenceId = "s1", Translation = "In the beginning", Seq = 2 });

        store.Current.StablePrimaryText.Should().Be("");
        store.Current.ActivePrimaryText.Should().Be("In the beginning");

        store.Apply(new VoxBridgeEvent { Type = VoxBridgeEventType.SentenceTranslation, RawType = "sentence_translation", SentenceId = "s1", Translation = "In the beginning God created", Seq = 3 });

        store.Current.StablePrimaryText.Should().Be("");
        store.Current.ActivePrimaryText.Should().Be("In the beginning God created");
        store.Current.PrimaryText.Should().Be("In the beginning God created");
    }

    [Fact]
    public void NewSentenceTranslationFinalizesPreviousActiveLineIntoStableHistory()
    {
        var store = new SubtitleStateStore(TranslationDirection.EnglishToChinese);

        store.Apply(new VoxBridgeEvent { Type = VoxBridgeEventType.SentenceCommitted, RawType = "sentence_committed", SentenceId = "s1", Text = "First source", Seq = 1 });
        store.Apply(new VoxBridgeEvent { Type = VoxBridgeEventType.SentenceTranslation, RawType = "sentence_translation", SentenceId = "s1", Translation = "First translation", Seq = 2 });
        store.Apply(new VoxBridgeEvent { Type = VoxBridgeEventType.SentenceCommitted, RawType = "sentence_committed", SentenceId = "s2", Text = "Second source", Seq = 3 });
        store.Apply(new VoxBridgeEvent { Type = VoxBridgeEventType.SentenceTranslation, RawType = "sentence_translation", SentenceId = "s2", Translation = "Second translation", Seq = 4 });

        store.Current.StablePrimaryText.Should().Be("First translation");
        store.Current.ActivePrimaryText.Should().Be("Second translation");
        store.Current.PrimaryText.Should().Be("First translation Second translation");
        store.Current.PrimaryText.Should().NotContain(Environment.NewLine);
    }

    [Fact]
    public void OutOfOrderSentenceTranslationsFillCommittedTimelineWithoutDroppingLateOlderSentence()
    {
        var store = new SubtitleStateStore(TranslationDirection.EnglishToChinese);

        store.Apply(new VoxBridgeEvent { Type = VoxBridgeEventType.SentenceCommitted, RawType = "sentence_committed", SentenceId = "s1", Text = "First source", Seq = 1 });
        store.Apply(new VoxBridgeEvent { Type = VoxBridgeEventType.SentenceCommitted, RawType = "sentence_committed", SentenceId = "s2", Text = "Second source", Seq = 2 });
        store.Apply(new VoxBridgeEvent { Type = VoxBridgeEventType.SentenceCommitted, RawType = "sentence_committed", SentenceId = "s3", Text = "Third source", Seq = 3 });

        store.Apply(new VoxBridgeEvent { Type = VoxBridgeEventType.SentenceTranslation, RawType = "sentence_translation", SentenceId = "s1", Translation = "First translation", Seq = 4 });
        store.Apply(new VoxBridgeEvent { Type = VoxBridgeEventType.SentenceTranslation, RawType = "sentence_translation", SentenceId = "s3", Translation = "Third translation", Seq = 6 });
        store.Apply(new VoxBridgeEvent { Type = VoxBridgeEventType.SentenceTranslation, RawType = "sentence_translation", SentenceId = "s2", Translation = "Second translation", Seq = 5 });

        store.Current.PrimarySegments.Should().Equal(
            "First translation",
            "Second translation",
            "Third translation");
        store.Current.StablePrimaryText.Should().Be("First translation Second translation");
        store.Current.ActivePrimaryText.Should().Be("Third translation");
    }

    [Fact]
    public void StableHistoryKeepsDisplayedSentencesWhenActiveSentenceAdvances()
    {
        var store = new SubtitleStateStore(TranslationDirection.EnglishToChinese);

        for (var index = 1; index <= 4; index++)
        {
            var sentenceId = $"s{index}";
            store.Apply(new VoxBridgeEvent
            {
                Type = VoxBridgeEventType.SentenceCommitted,
                RawType = "sentence_committed",
                SentenceId = sentenceId,
                Text = $"Source {index}",
                Seq = index * 2 - 1
            });
            store.Apply(new VoxBridgeEvent
            {
                Type = VoxBridgeEventType.SentenceTranslation,
                RawType = "sentence_translation",
                SentenceId = sentenceId,
                Translation = $"Translation {index}",
                Seq = index * 2
            });
        }

        store.Current.StablePrimaryText.Should().Be("Translation 1 Translation 2 Translation 3");
        store.Current.ActivePrimaryText.Should().Be("Translation 4");
        store.Current.PrimaryText.Should().Be("Translation 1 Translation 2 Translation 3 Translation 4");
        store.Current.PrimaryText.Should().NotContain(Environment.NewLine);
    }

    [Fact]
    public void StableHistoryRetainsDisplayedSentencesForVerticalScroll()
    {
        var store = new SubtitleStateStore(TranslationDirection.EnglishToChinese);

        for (var index = 1; index <= 6; index++)
        {
            var sentenceId = $"s{index}";
            store.Apply(new VoxBridgeEvent
            {
                Type = VoxBridgeEventType.SentenceCommitted,
                RawType = "sentence_committed",
                SentenceId = sentenceId,
                Text = $"Source {index}",
                Seq = index * 2 - 1
            });
            store.Apply(new VoxBridgeEvent
            {
                Type = VoxBridgeEventType.SentenceTranslation,
                RawType = "sentence_translation",
                SentenceId = sentenceId,
                Translation = $"Translation {index}",
                Seq = index * 2
            });
        }

        store.Current.PrimarySegments.Should().Equal(
            "Translation 1",
            "Translation 2",
            "Translation 3",
            "Translation 4",
            "Translation 5",
            "Translation 6");
    }

    [Fact]
    public void PrimaryTextKeepsNewestContinuousStreamWithinReadableWindow()
    {
        var store = new SubtitleStateStore(TranslationDirection.EnglishToChinese);

        for (var index = 1; index <= 4; index++)
        {
            var sentenceId = $"s{index}";
            store.Apply(new VoxBridgeEvent
            {
                Type = VoxBridgeEventType.SentenceCommitted,
                RawType = "sentence_committed",
                SentenceId = sentenceId,
                Text = $"Source {index}",
                Seq = index * 2 - 1
            });
            store.Apply(new VoxBridgeEvent
            {
                Type = VoxBridgeEventType.SentenceTranslation,
                RawType = "sentence_translation",
                SentenceId = sentenceId,
                Translation = $"Translation {index} " + new string('x', 90),
                Seq = index * 2
            });
        }

        store.Current.PrimaryText.Should().NotContain(Environment.NewLine);
        store.Current.PrimaryText.Length.Should().BeLessThanOrEqualTo(483);
        store.Current.PrimaryText.Should().EndWith("Translation 4 " + new string('x', 90));
    }

    [Fact]
    public void PartialChangesOnlyReferenceAndLeavesStructuredTargetTextStable()
    {
        var store = new SubtitleStateStore(TranslationDirection.EnglishToChinese);
        store.Apply(new VoxBridgeEvent { Type = VoxBridgeEventType.SentenceCommitted, RawType = "sentence_committed", SentenceId = "s1", Text = "God is good.", Seq = 1 });
        store.Apply(new VoxBridgeEvent { Type = VoxBridgeEventType.SentenceTranslation, RawType = "sentence_translation", SentenceId = "s1", Translation = "God is good.", Seq = 2 });

        store.Apply(new VoxBridgeEvent { Type = VoxBridgeEventType.Partial, RawType = "partial", TentativeText = "God is good. All the time", Seq = 3 });

        store.Current.StablePrimaryText.Should().Be("");
        store.Current.ActivePrimaryText.Should().Be("God is good.");
        store.Current.ReferenceText.Should().Be("All the time");
    }

    [Fact]
    public void PartialUsesTentativeTextAfterCommittedPrefixForLiveReference()
    {
        var store = new SubtitleStateStore(TranslationDirection.EnglishToChinese);

        store.Apply(new VoxBridgeEvent
        {
            Type = VoxBridgeEventType.Partial,
            RawType = "partial",
            CommittedText = "Now when the Lord was about to take Elijah up to heaven by a whirlwind,",
            TentativeText = "Elijah and Elisha were on their way from Gilgal.",
            Seq = 1
        });

        store.Current.ReferenceText.Should().Be("Elijah and Elisha were on their way from Gilgal.");
        store.Current.PrimaryText.Should().Be("");
    }

    [Fact]
    public void PartialWithShortTentativeDoesNotRepeatedlyNormalizeLargeCommittedHistory()
    {
        var store = new SubtitleStateStore(TranslationDirection.EnglishToChinese);
        var committedHistory = string.Join(" ", Enumerable.Repeat("already committed recognition history", 300));
        var evt = new VoxBridgeEvent
        {
            Type = VoxBridgeEventType.Partial,
            RawType = "partial",
            CommittedText = committedHistory,
            TentativeText = "short live tail",
            Text = committedHistory + " short live tail",
            Seq = 1
        };

        store.Apply(evt);
        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var index = 0; index < 100; index++)
        {
            store.Apply(evt with { Seq = index + 2 });
        }

        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        store.Current.ReferenceText.Should().Be("short live tail");
        allocated.Should().BeLessThan(2_000_000);
    }

    [Fact]
    public void PartialUpdatesDoNotRebuildStableTargetAndReferenceHistory()
    {
        var store = new SubtitleStateStore(TranslationDirection.EnglishToChinese);
        for (var index = 1; index <= 24; index++)
        {
            AddTranslatedSentence(
                store,
                $"s{index}",
                $"Recognized  sentence  {index}  with  extra  spacing.",
                $"Translated  sentence  {index}  with  extra  spacing.",
                index * 2);
        }

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var index = 0; index < 100; index++)
        {
            store.Apply(new VoxBridgeEvent
            {
                Type = VoxBridgeEventType.Partial,
                RawType = "partial",
                TentativeText = $"live  recognition  tail  {index}",
                Seq = 1000 + index
            });
        }

        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        store.Current.PrimarySegments.Should().HaveCount(24);
        store.Current.ReferenceSegments.Should().HaveCount(24);
        allocated.Should().BeLessThan(2_000_000);
    }

    [Fact]
    public void PartialTextResetTrustsBackendStateTextWithoutLocalPrefixTrimming()
    {
        var store = new SubtitleStateStore(TranslationDirection.EnglishToChinese);
        store.Apply(new VoxBridgeEvent
        {
            Type = VoxBridgeEventType.Partial,
            RawType = "partial",
            TentativeText = "First partial sentence that may reset.",
            StateText = "First partial sentence that may reset.",
            Seq = 1
        });

        store.Apply(new VoxBridgeEvent
        {
            Type = VoxBridgeEventType.Partial,
            RawType = "partial",
            Text = "Different corrected recognition after reset.",
            StateText = "Different corrected recognition after reset.",
            DeltaText = "Different corrected recognition after reset.",
            TextReset = true,
            Seq = 2
        });

        store.Current.ReferenceText.Should().Be("Different corrected recognition after reset.");
    }

    [Fact]
    public void FinalAggregateTranslationIsDisplayedWhenSentenceTranslationEventIsMissing()
    {
        var store = new SubtitleStateStore(TranslationDirection.EnglishToChinese);
        var longRecognizedSentence = string.Join(
            " ",
            Enumerable.Repeat("The king spoke a long sentence without a clean pause", 14));
        var longTranslation = string.Join(
            " ",
            Enumerable.Repeat("王说了一段很长但已经完成的句子", 14));

        store.Apply(new VoxBridgeEvent
        {
            Type = VoxBridgeEventType.Final,
            RawType = "final",
            Text = longRecognizedSentence,
            Translation = longTranslation,
            Seq = 99
        });

        store.Current.ReferenceText.Should().Be(longRecognizedSentence);
        store.Current.PrimarySegments.Should().Equal(longTranslation);
    }

    [Fact]
    public void FinalDoesNotReplaceLatestCommittedReferenceWithAggregateText()
    {
        var store = new SubtitleStateStore(TranslationDirection.EnglishToChinese);
        store.Apply(new VoxBridgeEvent { Type = VoxBridgeEventType.SentenceCommitted, RawType = "sentence_committed", SentenceId = "s1", Text = "The latest stable sentence.", Seq = 1 });

        store.Apply(new VoxBridgeEvent
        {
            Type = VoxBridgeEventType.Final,
            RawType = "final",
            Text = "The latest stable sentence. A final aggregate sentence that is much longer.",
            Translation = "Final aggregate translation.",
            Seq = 2
        });

        store.Current.ReferenceText.Should().Be("The latest stable sentence.");
    }

    [Fact]
    public void HistoricalTranslationWithoutSourceUpdateDoesNotRewriteStableDisplayedTranslation()
    {
        var store = new SubtitleStateStore(TranslationDirection.EnglishToChinese);

        store.Apply(new VoxBridgeEvent { Type = VoxBridgeEventType.SentenceCommitted, RawType = "sentence_committed", SentenceId = "s1", Text = "First source", Seq = 1 });
        store.Apply(new VoxBridgeEvent { Type = VoxBridgeEventType.SentenceTranslation, RawType = "sentence_translation", SentenceId = "s1", Translation = "First translation", Seq = 2 });
        store.Apply(new VoxBridgeEvent { Type = VoxBridgeEventType.SentenceCommitted, RawType = "sentence_committed", SentenceId = "s2", Text = "Second source", Seq = 3 });
        store.Apply(new VoxBridgeEvent { Type = VoxBridgeEventType.SentenceTranslation, RawType = "sentence_translation", SentenceId = "s2", Translation = "Second translation", Seq = 4 });

        store.Apply(new VoxBridgeEvent { Type = VoxBridgeEventType.SentenceTranslation, RawType = "sentence_translation", SentenceId = "s1", Translation = "Unrequested corrected first translation", Seq = 6 });

        store.Current.StablePrimaryText.Should().Be("First translation");
        store.Current.ActivePrimaryText.Should().Be("Second translation");
    }

    [Fact]
    public void HistoricalSentenceUpdateUsesReplacementTranslationToAvoidDroppingUpgradedContent()
    {
        var store = new SubtitleStateStore(TranslationDirection.EnglishToChinese);

        store.Apply(new VoxBridgeEvent { Type = VoxBridgeEventType.SentenceCommitted, RawType = "sentence_committed", SentenceId = "s1", Text = "Elijah said stay here.", Seq = 1 });
        store.Apply(new VoxBridgeEvent { Type = VoxBridgeEventType.SentenceTranslation, RawType = "sentence_translation", SentenceId = "s1", Translation = "Elijah said stay here.", Seq = 2 });
        store.Apply(new VoxBridgeEvent { Type = VoxBridgeEventType.SentenceCommitted, RawType = "sentence_committed", SentenceId = "s2", Text = "They went on.", Seq = 3 });
        store.Apply(new VoxBridgeEvent { Type = VoxBridgeEventType.SentenceTranslation, RawType = "sentence_translation", SentenceId = "s2", Translation = "They went on.", Seq = 4 });

        store.Apply(new VoxBridgeEvent { Type = VoxBridgeEventType.SentenceUpdated, RawType = "sentence_updated", SentenceId = "s1", Text = "Elijah said, please stay here, for the Lord has sent me to the Jordan.", Seq = 5 });
        store.Apply(new VoxBridgeEvent { Type = VoxBridgeEventType.SentenceTranslation, RawType = "sentence_translation", SentenceId = "s1", Translation = "Elijah said, please stay here, for the Lord has sent me to the Jordan.", Seq = 6 });

        store.Current.PrimarySegments.Should().Equal(
            "Elijah said, please stay here, for the Lord has sent me to the Jordan.",
            "They went on.");
    }

    [Fact]
    public void PartialAggregateTranslationDoesNotAddLiveTargetTail()
    {
        var store = new SubtitleStateStore(TranslationDirection.EnglishToChinese);

        store.Apply(new VoxBridgeEvent { Type = VoxBridgeEventType.SentenceCommitted, RawType = "sentence_committed", SentenceId = "s1", Text = "First source.", Seq = 1 });
        store.Apply(new VoxBridgeEvent { Type = VoxBridgeEventType.SentenceTranslation, RawType = "sentence_translation", SentenceId = "s1", Translation = "First stable translation.", Seq = 2 });
        store.Apply(new VoxBridgeEvent { Type = VoxBridgeEventType.SentenceCommitted, RawType = "sentence_committed", SentenceId = "s2", Text = "Second source.", Seq = 3 });
        store.Apply(new VoxBridgeEvent { Type = VoxBridgeEventType.SentenceTranslation, RawType = "sentence_translation", SentenceId = "s2", Translation = "Second stable translation.", Seq = 4 });

        store.Apply(new VoxBridgeEvent
        {
            Type = VoxBridgeEventType.Partial,
            RawType = "partial",
            Translation = "First translation revised by backend. Second stable translation. Live partial translation appears sooner.",
            Seq = 5
        });

        store.Current.PrimarySegments.Should().Equal(
            "First stable translation.",
            "Second stable translation.");
        store.Current.StablePrimaryText.Should().Be("First stable translation.");
        store.Current.ActivePrimaryText.Should().Be("Second stable translation.");
    }

    [Fact]
    public void PartialTranslationBeforeSentenceTranslationDoesNotShowPrimarySubtitle()
    {
        var store = new SubtitleStateStore(TranslationDirection.ChineseToEnglish);

        store.Apply(new VoxBridgeEvent
        {
            Type = VoxBridgeEventType.Partial,
            RawType = "partial",
            Text = "当你独自一人被送到罗马斗兽。",
            TentativeText = "当你独自一人被送到罗马斗兽。",
            Translation = "When you are sent alone to the Roman arena.",
            Seq = 28
        });

        store.Current.PrimaryText.Should().Be("");
        store.Current.ReferenceText.Should().Be("当你独自一人被送到罗马斗兽。");
    }

    [Fact]
    public void BackendStableChineseSentenceTranslationIsDisplayedWithoutLocalHoldback()
    {
        var store = new SubtitleStateStore(TranslationDirection.ChineseToEnglish);

        store.Apply(new VoxBridgeEvent
        {
            Type = VoxBridgeEventType.SentenceCommitted,
            RawType = "sentence_committed",
            SentenceId = "s1",
            Text = "说他接下来是说：“弟兄姐妹，我。”",
            IsStable = true,
            Stability = new VoxBridgeStability
            {
                IsStable = true,
                Phase = "solidified",
                Reason = "sentence_committed",
                SentenceId = "s1",
                Seq = 1
            },
            Seq = 1
        });
        store.Apply(new VoxBridgeEvent
        {
            Type = VoxBridgeEventType.SentenceTranslation,
            RawType = "sentence_translation",
            SentenceId = "s1",
            Translation = "He then said, \"Brothers and sisters, I.\"",
            Seq = 2
        });

        store.Current.PrimaryText.Should().Be("He then said, \"Brothers and sisters, I.\"");
        store.Current.ReferenceText.Should().Be("说他接下来是说：“弟兄姐妹，我。”");

        store.Apply(new VoxBridgeEvent
        {
            Type = VoxBridgeEventType.SentenceUpdated,
            RawType = "sentence_updated",
            SentenceId = "s1",
            Text = "说他接下来是说：“弟兄姐妹，我是说时候不多了。”",
            Seq = 3
        });
        store.Apply(new VoxBridgeEvent
        {
            Type = VoxBridgeEventType.SentenceTranslation,
            RawType = "sentence_translation",
            SentenceId = "s1",
            Translation = "He then said, \"Brothers and sisters, I mean the time is short.\"",
            Seq = 4
        });

        store.Current.PrimaryText.Should().Be("He then said, \"Brothers and sisters, I mean the time is short.\"");
    }

    [Fact]
    public void ChineseCompleteSentenceEndingWithObjectPronounIsDisplayed()
    {
        var store = new SubtitleStateStore(TranslationDirection.ChineseToEnglish);

        store.Apply(new VoxBridgeEvent
        {
            Type = VoxBridgeEventType.SentenceCommitted,
            RawType = "sentence_committed",
            SentenceId = "s1",
            Text = "在极度艰难的时期，你的家人比以往任何时间都更需要你。",
            Seq = 1
        });
        store.Apply(new VoxBridgeEvent
        {
            Type = VoxBridgeEventType.SentenceTranslation,
            RawType = "sentence_translation",
            SentenceId = "s1",
            Translation = "During these extremely difficult times, your family needs you more than ever before.",
            Seq = 2
        });

        store.Current.PrimaryText.Should().Be("During these extremely difficult times, your family needs you more than ever before.");
    }

    [Fact]
    public void ChineseCompleteSentenceEndingWithCompoundWordContainingDuiIsDisplayed()
    {
        var store = new SubtitleStateStore(TranslationDirection.ChineseToEnglish);

        AddTranslatedSentence(
            store,
            "s1",
            "当你独自一人被送到罗马斗兽场，你可以勇敢地面对。",
            "When you are sent alone to the Colosseum in Rome, you can face it bravely.",
            1);

        store.Current.PrimaryText.Should().Be("When you are sent alone to the Colosseum in Rome, you can face it bravely.");
    }

    [Fact]
    public void ChineseCompleteSentenceEndingWithCompoundWordContainingLaiIsDisplayed()
    {
        var store = new SubtitleStateStore(TranslationDirection.ChineseToEnglish);

        AddTranslatedSentence(
            store,
            "s1",
            "提醒所有的基督徒：无论是单身的，或是已婚的，都要准备好在主的再来。",
            "Remind all Christians: whether single or married, everyone must be prepared for the coming of the Lord.",
            1);

        store.Current.PrimaryText.Should().Be("Remind all Christians: whether single or married, everyone must be prepared for the coming of the Lord.");
    }

    private static void AddTranslatedSentence(
        SubtitleStateStore store,
        string sentenceId,
        string source,
        string translation,
        int seq)
    {
        store.Apply(new VoxBridgeEvent
        {
            Type = VoxBridgeEventType.SentenceCommitted,
            RawType = "sentence_committed",
            SentenceId = sentenceId,
            Text = source,
            Seq = seq
        });
        store.Apply(new VoxBridgeEvent
        {
            Type = VoxBridgeEventType.SentenceTranslation,
            RawType = "sentence_translation",
            SentenceId = sentenceId,
            Translation = translation,
            Seq = seq + 1
        });
    }
}
