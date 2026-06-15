using TranslatePccs.App.Protocol;

namespace TranslatePccs.App.Core;

public sealed class SubtitleStateStore
{
    private TranslationDirection _direction;
    private readonly List<SubtitleRow> _rows = [];
    private string _partialReference = "";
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
        _partialReference = "";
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
                UpsertSource(evt, clearTranslation: true);
                break;
            case VoxBridgeEventType.SentenceTranslation:
                ApplyTranslation(evt);
                break;
            case VoxBridgeEventType.Partial:
                _partialReference = FirstNonBlank(evt.TentativeText, evt.Text, evt.CommittedText);
                break;
            case VoxBridgeEventType.SentenceReset:
                _rows.Clear();
                _partialReference = "";
                _isProcessing = false;
                break;
            case VoxBridgeEventType.Processing:
                _isProcessing = true;
                break;
            case VoxBridgeEventType.Final:
                _isProcessing = false;
                _partialReference = FirstNonBlank(evt.TentativeText, evt.Text, evt.CommittedText, _partialReference);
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
        var row = new SubtitleRow(
            evt.SentenceId,
            evt.Text.Trim(),
            existingTranslation,
            evt.Seq ?? 0,
            evt.TimestampMs);

        if (index >= 0)
        {
            _rows[index] = row;
        }
        else
        {
            _rows.Add(row);
        }
    }

    private void ApplyTranslation(VoxBridgeEvent evt)
    {
        if (string.IsNullOrWhiteSpace(evt.SentenceId))
        {
            return;
        }

        var index = _rows.FindIndex(row => row.SentenceId == evt.SentenceId);
        if (index < 0)
        {
            return;
        }

        var row = _rows[index];
        _rows[index] = row with
        {
            Translation = (evt.Translation ?? "").Trim(),
            Seq = Math.Max(row.Seq, evt.Seq ?? row.Seq)
        };
    }

    private SubtitleDisplayModel BuildCurrent()
    {
        var latestTranslated = _rows.LastOrDefault(row => !string.IsNullOrWhiteSpace(row.Translation));
        var latestSource = _rows.LastOrDefault(row => !string.IsNullOrWhiteSpace(row.SourceText));
        var reference = FirstNonBlank(_partialReference, latestSource?.SourceText);

        return new SubtitleDisplayModel(
            latestTranslated?.Translation ?? "",
            reference,
            _direction.TargetLanguageLabel(),
            _direction.SourceLanguageLabel(),
            _isProcessing);
    }

    private static string FirstNonBlank(params string?[] values) =>
        values.FirstOrDefault(value => !string.IsNullOrWhiteSpace(value))?.Trim() ?? "";
}
