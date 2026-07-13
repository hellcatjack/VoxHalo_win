using System.Text;
using TranslatePccs.App.Protocol;

namespace TranslatePccs.App.Core;

public sealed class SubtitleStateStore
{
    private const int MaxPrimarySegments = 24;
    private const int MaxReferenceSegments = 24;
    private TranslationDirection _direction;
    private readonly List<SubtitleRow> _rows = [];
    private readonly Dictionary<string, string> _displayedTranslationsBySentenceId = new(StringComparer.Ordinal);
    private readonly HashSet<string> _translationRefreshSentenceIds = new(StringComparer.Ordinal);
    private string _aggregatePrimaryText = "";
    private bool _aggregatePrimaryAllowsLooseTail;
    private string _committedReferenceAggregateRawText = "";
    private string _committedReferenceAggregateText = "";
    private string? _referenceSentenceId;
    private string _referenceText = "";
    private string[] _cachedPrimarySegments = [];
    private string[] _cachedStablePrimaryLines = [];
    private string _cachedActivePrimaryText = "";
    private string[] _cachedReferenceSegments = [];
    private bool _primarySegmentsDirty = true;
    private bool _referenceSegmentsDirty = true;
    private bool _isProcessing;

    public SubtitleStateStore(TranslationDirection direction)
    {
        _direction = direction;
        Current = SubtitleDisplayModel.Empty(direction);
    }

    public SubtitleDisplayModel Current { get; private set; }

    public IReadOnlyList<SubtitleRow> Rows => _rows;

    public void ResetDirection(TranslationDirection direction)
    {
        _direction = direction;
        _rows.Clear();
        _displayedTranslationsBySentenceId.Clear();
        _translationRefreshSentenceIds.Clear();
        _aggregatePrimaryText = "";
        _aggregatePrimaryAllowsLooseTail = false;
        _committedReferenceAggregateRawText = "";
        _committedReferenceAggregateText = "";
        _referenceSentenceId = null;
        _referenceText = "";
        ResetDisplayCache();
        _isProcessing = false;
        Current = SubtitleDisplayModel.Empty(direction);
    }

    public SubtitleDisplayModel Apply(VoxBridgeEvent evt)
    {
        switch (evt.Type)
        {
            case VoxBridgeEventType.SentenceCommitted:
                UpsertSource(evt, clearTranslation: false);
                break;
            case VoxBridgeEventType.SentenceUpdated:
                UpsertSource(evt, clearTranslation: false);
                MarkTranslationRefresh(evt.SentenceId);
                break;
            case VoxBridgeEventType.SentenceTranslation:
                ApplyTranslation(evt);
                break;
            case VoxBridgeEventType.Partial:
                ApplyPartialCommittedAggregate(evt);
                ApplyLiveReference(evt);
                break;
            case VoxBridgeEventType.SentenceReset:
                ClearSubtitleState();
                break;
            case VoxBridgeEventType.Processing:
                _isProcessing = true;
                break;
            case VoxBridgeEventType.Final:
                _isProcessing = false;
                if (string.IsNullOrWhiteSpace(_referenceText))
                {
                    UpdateReferenceText(evt.SentenceId, FirstNonBlank(evt.TentativeText, evt.Text, evt.CommittedText));
                }
                ApplyCommittedReferenceAggregate(evt.CommittedText);
                ApplyAggregateTranslation(evt.Translation, allowLooseTail: true);
                break;
        }

        Current = BuildCurrent();
        return Current;
    }

    private void UpsertSource(VoxBridgeEvent evt, bool clearTranslation)
    {
        if (string.IsNullOrWhiteSpace(evt.SentenceId) || string.IsNullOrWhiteSpace(evt.Text))
        {
            return;
        }

        var index = _rows.FindIndex(row => row.SentenceId == evt.SentenceId);
        var existingTranslation = index >= 0 && !clearTranslation ? _rows[index].Translation : "";
        var existingSeq = index >= 0 ? _rows[index].Seq : 0;
        var row = new SubtitleRow(
            evt.SentenceId,
            evt.Text.Trim(),
            existingTranslation,
            Math.Max(existingSeq, evt.Seq ?? 0),
            evt.TimestampMs);

        if (index >= 0)
        {
            _rows[index] = row;
        }
        else
        {
            _rows.Add(row);
        }

        if (ShouldUpdateReferenceFromSource(evt.SentenceId, index))
        {
            UpdateReferenceText(evt.SentenceId, row.SourceText);
        }

        if (clearTranslation)
        {
            _displayedTranslationsBySentenceId.Remove(evt.SentenceId);
            _primarySegmentsDirty = true;
        }

        _referenceSegmentsDirty = true;
    }

    private bool ShouldUpdateReferenceFromSource(string sentenceId, int existingIndex) =>
        existingIndex < 0 ||
        sentenceId == _referenceSentenceId ||
        existingIndex == _rows.Count - 1;

    private void UpdateReferenceText(string? sentenceId, string text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return;
        }

        if (!string.IsNullOrWhiteSpace(sentenceId))
        {
            _referenceSentenceId = sentenceId;
        }

        var nextText = text.Trim();
        if (!string.Equals(_referenceText, nextText, StringComparison.Ordinal))
        {
            _referenceText = nextText;
            _referenceSegmentsDirty = true;
        }
    }

    private void ApplyTranslation(VoxBridgeEvent evt)
    {
        if (string.IsNullOrWhiteSpace(evt.SentenceId))
        {
            return;
        }

        var translation = (evt.Translation ?? "").Trim();
        if (string.IsNullOrWhiteSpace(translation))
        {
            return;
        }

        var index = _rows.FindIndex(row => row.SentenceId == evt.SentenceId);
        if (index < 0)
        {
            _rows.Add(new SubtitleRow(
                evt.SentenceId,
                "",
                translation,
                evt.Seq ?? 0,
                evt.TimestampMs));
            index = _rows.Count - 1;
        }

        var row = _rows[index];
        var updatedRow = row with
        {
            Translation = translation,
            Seq = Math.Max(row.Seq, evt.Seq ?? row.Seq)
        };
        _rows[index] = updatedRow;

        var lastDisplayedSentenceId = LastDisplayedSentenceId();
        var hasPendingRefresh = _translationRefreshSentenceIds.Remove(evt.SentenceId);
        if (!_displayedTranslationsBySentenceId.ContainsKey(evt.SentenceId) ||
            evt.SentenceId == lastDisplayedSentenceId ||
            hasPendingRefresh)
        {
            _displayedTranslationsBySentenceId[evt.SentenceId] = translation;
            _primarySegmentsDirty = true;
        }
    }

    private void ApplyAggregateTranslation(string? value, bool allowLooseTail)
    {
        var aggregate = NormalizeSubtitleSegment(value ?? "");
        if (string.IsNullOrWhiteSpace(aggregate))
        {
            return;
        }

        if (!string.Equals(_aggregatePrimaryText, aggregate, StringComparison.Ordinal) ||
            _aggregatePrimaryAllowsLooseTail != allowLooseTail)
        {
            _aggregatePrimaryText = aggregate;
            _aggregatePrimaryAllowsLooseTail = allowLooseTail;
            _primarySegmentsDirty = true;
        }
    }

    private void ApplyPartialCommittedAggregate(VoxBridgeEvent evt)
    {
        if (string.IsNullOrWhiteSpace(evt.CommittedText))
        {
            return;
        }

        ApplyCommittedReferenceAggregate(evt.CommittedText);
        ApplyPartialAggregateTranslation(evt.Translation);
    }

    private void ApplyCommittedReferenceAggregate(string? value)
    {
        var rawAggregate = value?.Trim() ?? "";
        if (string.IsNullOrWhiteSpace(rawAggregate) ||
            string.Equals(_committedReferenceAggregateRawText, rawAggregate, StringComparison.Ordinal))
        {
            return;
        }

        var aggregate = NormalizeSubtitleSegment(rawAggregate);
        if (string.IsNullOrWhiteSpace(aggregate))
        {
            return;
        }

        _committedReferenceAggregateRawText = rawAggregate;
        if (!string.Equals(_committedReferenceAggregateText, aggregate, StringComparison.Ordinal))
        {
            _committedReferenceAggregateText = aggregate;
            _referenceSegmentsDirty = true;
        }
    }

    private void ApplyPartialAggregateTranslation(string? value)
    {
        var aggregate = NormalizeSubtitleSegment(value ?? "");
        if (string.IsNullOrWhiteSpace(aggregate) ||
            string.Equals(_aggregatePrimaryText, aggregate, StringComparison.Ordinal) ||
            !CanUsePartialAggregateTranslation(aggregate))
        {
            return;
        }

        ApplyAggregateTranslation(aggregate, allowLooseTail: false);
    }

    private bool CanUsePartialAggregateTranslation(string aggregate)
    {
        var displayedText = JoinSubtitleStream(BuildDisplayedPrimarySegments());
        return string.IsNullOrWhiteSpace(displayedText) ||
            aggregate.StartsWith(displayedText, StringComparison.Ordinal);
    }

    private void ApplyLiveReference(VoxBridgeEvent evt)
    {
        var liveReference = BuildLiveReferenceText(evt);
        if (!string.IsNullOrWhiteSpace(liveReference))
        {
            UpdateReferenceText(evt.SentenceId, liveReference);
        }
    }

    private string BuildLiveReferenceText(VoxBridgeEvent evt)
    {
        var candidate = evt.TextReset == true
            ? FirstNonBlank(evt.TentativeText, evt.StateText, evt.Text, evt.DeltaText, evt.CommittedText)
            : FirstNonBlank(evt.TentativeText, evt.Text, evt.StateText, evt.CommittedText);
        if (string.IsNullOrWhiteSpace(candidate))
        {
            return "";
        }

        var liveReference = NormalizeSubtitleSegment(candidate);
        if (evt.TextReset == true)
        {
            return liveReference;
        }

        if (!string.IsNullOrWhiteSpace(evt.CommittedText) &&
            candidate.StartsWith(evt.CommittedText, StringComparison.OrdinalIgnoreCase))
        {
            var tail = NormalizeSubtitleSegment(candidate[evt.CommittedText.Length..]);
            if (!string.IsNullOrWhiteSpace(tail))
            {
                return tail;
            }
        }

        var referencePrefix = NormalizeSubtitleSegment(_referenceText);
        if (!string.IsNullOrWhiteSpace(referencePrefix))
        {
            var remainder = TrimPrefix(liveReference, referencePrefix);
            if (!string.IsNullOrWhiteSpace(remainder))
            {
                return remainder;
            }
        }

        if (!string.IsNullOrWhiteSpace(evt.TentativeText))
        {
            return liveReference;
        }

        var committedPrefix = NormalizeSubtitleSegment(evt.CommittedText ?? "");
        if (!string.IsNullOrWhiteSpace(committedPrefix))
        {
            var remainder = TrimPrefix(liveReference, committedPrefix);
            if (!string.IsNullOrWhiteSpace(remainder))
            {
                return remainder;
            }
        }

        return liveReference;
    }

    private void ClearSubtitleState()
    {
        _rows.Clear();
        _displayedTranslationsBySentenceId.Clear();
        _translationRefreshSentenceIds.Clear();
        _aggregatePrimaryText = "";
        _aggregatePrimaryAllowsLooseTail = false;
        _committedReferenceAggregateRawText = "";
        _committedReferenceAggregateText = "";
        _referenceSentenceId = null;
        _referenceText = "";
        ResetDisplayCache();
        _isProcessing = false;
    }

    private SubtitleDisplayModel BuildCurrent()
    {
        EnsurePrimaryDisplayCache();
        EnsureReferenceDisplayCache();

        return new SubtitleDisplayModel(
            _cachedStablePrimaryLines,
            _cachedActivePrimaryText,
            _referenceText,
            _direction.TargetLanguageLabel(),
            _direction.SourceLanguageLabel(),
            _isProcessing,
            _cachedPrimarySegments,
            _cachedReferenceSegments);
    }

    private void EnsurePrimaryDisplayCache()
    {
        if (!_primarySegmentsDirty)
        {
            return;
        }

        _cachedPrimarySegments = BuildPrimarySegments();
        _cachedStablePrimaryLines = _cachedPrimarySegments.Length > 1
            ? _cachedPrimarySegments.Take(_cachedPrimarySegments.Length - 1).ToArray()
            : [];
        _cachedActivePrimaryText = _cachedPrimarySegments.Length > 0 ? _cachedPrimarySegments[^1] : "";
        _primarySegmentsDirty = false;
    }

    private void EnsureReferenceDisplayCache()
    {
        if (!_referenceSegmentsDirty)
        {
            return;
        }

        _cachedReferenceSegments = BuildReferenceSegments();
        _referenceSegmentsDirty = false;
    }

    private void ResetDisplayCache()
    {
        _cachedPrimarySegments = [];
        _cachedStablePrimaryLines = [];
        _cachedActivePrimaryText = "";
        _cachedReferenceSegments = [];
        _primarySegmentsDirty = false;
        _referenceSegmentsDirty = false;
    }

    private static string FirstNonBlank(params string?[] values) =>
        values.FirstOrDefault(value => !string.IsNullOrWhiteSpace(value))?.Trim() ?? "";

    private void MarkTranslationRefresh(string? sentenceId)
    {
        if (!string.IsNullOrWhiteSpace(sentenceId))
        {
            _translationRefreshSentenceIds.Add(sentenceId);
        }
    }

    private string? LastDisplayedSentenceId()
    {
        for (var index = _rows.Count - 1; index >= 0; index--)
        {
            var sentenceId = _rows[index].SentenceId;
            if (_displayedTranslationsBySentenceId.ContainsKey(sentenceId))
            {
                return sentenceId;
            }
        }

        return null;
    }

    private string[] BuildPrimarySegments()
    {
        var segments = BuildDisplayedPrimarySegments().ToList();
        var structuredText = JoinSubtitleStream(segments);
        var aggregate = NormalizeSubtitleSegment(_aggregatePrimaryText);

        if (segments.Count == 0)
        {
            AddIfNotBlank(segments, aggregate);
            return KeepNewestSegments(segments);
        }

        if (aggregate.Length > structuredText.Length &&
            aggregate.StartsWith(structuredText, StringComparison.Ordinal))
        {
            AddIfNotBlank(segments, aggregate[structuredText.Length..]);
            return KeepNewestSegments(segments);
        }

        if (_aggregatePrimaryAllowsLooseTail)
        {
            AddIfNotBlank(segments, ExtractLiveTailAfterLastDisplayedSegment(segments, aggregate));
        }

        return KeepNewestSegments(segments);
    }

    private static string ExtractLiveTailAfterLastDisplayedSegment(IReadOnlyList<string> displayedSegments, string aggregate)
    {
        if (displayedSegments.Count == 0 || string.IsNullOrWhiteSpace(aggregate))
        {
            return "";
        }

        var lastDisplayed = NormalizeSubtitleSegment(displayedSegments[^1]);
        if (string.IsNullOrWhiteSpace(lastDisplayed))
        {
            return "";
        }

        var index = aggregate.LastIndexOf(lastDisplayed, StringComparison.OrdinalIgnoreCase);
        if (index < 0)
        {
            return "";
        }

        return aggregate[(index + lastDisplayed.Length)..].TrimStart();
    }

    private IEnumerable<string> BuildDisplayedPrimarySegments()
    {
        foreach (var row in _rows)
        {
            if (_displayedTranslationsBySentenceId.TryGetValue(row.SentenceId, out var translation))
            {
                var normalized = NormalizeSubtitleSegment(translation);
                if (!string.IsNullOrWhiteSpace(normalized))
                {
                    yield return normalized;
                }
            }
        }
    }

    private static void AddIfNotBlank(List<string> segments, string value)
    {
        var normalized = NormalizeSubtitleSegment(value);
        if (!string.IsNullOrWhiteSpace(normalized))
        {
            segments.Add(normalized);
        }
    }

    private static string[] KeepNewestSegments(List<string> segments)
    {
        while (segments.Count > MaxPrimarySegments)
        {
            segments.RemoveAt(0);
        }

        return segments.ToArray();
    }

    private string[] BuildReferenceSegments()
    {
        var segments = _rows
            .Select(row => NormalizeSubtitleSegment(row.SourceText))
            .Where(segment => !string.IsNullOrWhiteSpace(segment))
            .ToList();

        AddCommittedReferenceAggregateTail(segments, _committedReferenceAggregateText);

        var liveReference = NormalizeSubtitleSegment(_referenceText);
        if (!string.IsNullOrWhiteSpace(liveReference) &&
            (segments.Count == 0 || !segments[^1].Equals(liveReference, StringComparison.OrdinalIgnoreCase)))
        {
            segments.Add(liveReference);
        }

        while (segments.Count > MaxReferenceSegments)
        {
            segments.RemoveAt(0);
        }

        return segments.ToArray();
    }

    private static void AddCommittedReferenceAggregateTail(List<string> segments, string aggregate)
    {
        aggregate = NormalizeSubtitleSegment(aggregate);
        if (string.IsNullOrWhiteSpace(aggregate))
        {
            return;
        }

        if (segments.Count == 0)
        {
            AddIfNotBlank(segments, aggregate);
            return;
        }

        var structuredText = JoinSubtitleStream(segments);
        if (aggregate.StartsWith(structuredText, StringComparison.OrdinalIgnoreCase))
        {
            AddIfNotBlank(segments, aggregate[structuredText.Length..]);
            return;
        }

        AddIfNotBlank(segments, ExtractLiveTailAfterLastDisplayedSegment(segments, aggregate));
    }

    private static string JoinSubtitleStream(IEnumerable<string> segments) =>
        NormalizeSubtitleSegment(string.Join(" ", segments.Where(segment => !string.IsNullOrWhiteSpace(segment))));

    private static string NormalizeSubtitleSegment(string text) =>
        CollapseWhitespace(text);

    private static string CollapseWhitespace(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return "";
        }

        StringBuilder? builder = null;
        var pendingSpace = false;
        for (var index = 0; index < text.Length; index++)
        {
            var character = text[index];
            if (char.IsWhiteSpace(character))
            {
                if (builder is not null || index > 0)
                {
                    pendingSpace = true;
                }

                continue;
            }

            if (builder is null)
            {
                if (pendingSpace || index > 0 && char.IsWhiteSpace(text[index - 1]))
                {
                    builder = new StringBuilder(text.Length);
                    builder.Append(text.AsSpan(0, index).Trim());
                }
            }

            if (builder is not null)
            {
                if (pendingSpace && builder.Length > 0)
                {
                    builder.Append(' ');
                }

                builder.Append(character);
            }

            pendingSpace = false;
        }

        return builder is null
            ? text.Trim()
            : builder.ToString();
    }

    private static string TrimPrefix(string text, string prefix)
    {
        if (string.IsNullOrWhiteSpace(text) ||
            string.IsNullOrWhiteSpace(prefix) ||
            !text.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
        {
            return text;
        }

        return text[prefix.Length..].TrimStart();
    }
}
