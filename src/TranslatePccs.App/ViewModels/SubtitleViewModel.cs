using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Media;
using TranslatePccs.App.Core;
using TranslatePccs.App.Settings;
using WpfBrush = System.Windows.Media.Brush;
using WpfColor = System.Windows.Media.Color;
using WpfColorConverter = System.Windows.Media.ColorConverter;

namespace TranslatePccs.App.ViewModels;

public sealed class SubtitleViewModel : INotifyPropertyChanged
{
    private SubtitleDisplayModel _display = SubtitleDisplayModel.Empty(TranslationDirection.ChineseToEnglish);
    private readonly ObservableCollection<string> _primarySegments = [];
    private readonly ObservableCollection<string> _referenceSegments = [];
    private readonly ReadOnlyObservableCollection<string> _primarySegmentsView;
    private readonly ReadOnlyObservableCollection<string> _referenceSegmentsView;
    private double _primarySubtitleAreaHeight = AppSettings.DefaultTopTranslationAreaHeight;
    private double _primarySubtitleFontSize = AppSettings.DefaultTopTranslationFontSize;
    private double _primarySubtitleTopOffset = AppSettings.DefaultTopTranslationTopOffset;
    private string _primarySubtitleColor = AppSettings.DefaultTopTranslationColor;
    private double _referenceSubtitleAreaHeight = AppSettings.DefaultRecognitionSubtitleAreaHeight;
    private double _referenceSubtitleFontSize = AppSettings.DefaultRecognitionSubtitleFontSize;
    private double _referenceSubtitleBottomOffset = AppSettings.DefaultRecognitionSubtitleBottomOffset;
    private string _referenceSubtitleColor = AppSettings.DefaultRecognitionSubtitleColor;

    public SubtitleViewModel()
    {
        _primarySegmentsView = new ReadOnlyObservableCollection<string>(_primarySegments);
        _referenceSegmentsView = new ReadOnlyObservableCollection<string>(_referenceSegments);
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public string StablePrimaryText => _display.StablePrimaryText;

    public string ActivePrimaryText => _display.ActivePrimaryText;

    public string PrimaryText => _display.PrimaryText;

    public ReadOnlyObservableCollection<string> PrimarySegments => _primarySegmentsView;

    public string ReferenceText => _display.ReferenceText;

    public ReadOnlyObservableCollection<string> ReferenceSegments => _referenceSegmentsView;

    public double PrimarySubtitleAreaHeight => _primarySubtitleAreaHeight;

    public double PrimarySubtitleFontSize => _primarySubtitleFontSize;

    public double PrimarySubtitleTopOffset => _primarySubtitleTopOffset;

    public string PrimarySubtitleColor => _primarySubtitleColor;

    public WpfBrush PrimarySubtitleBrush => BuildBrush(_primarySubtitleColor);

    public double PrimarySubtitleLineHeight => AppSettings.CalculateTopTranslationLineHeight(_primarySubtitleFontSize);

    public double ReferenceSubtitleAreaHeight => _referenceSubtitleAreaHeight;

    public double ReferenceSubtitleFontSize => _referenceSubtitleFontSize;

    public double ReferenceSubtitleBottomOffset => _referenceSubtitleBottomOffset;

    public string ReferenceSubtitleColor => _referenceSubtitleColor;

    public WpfBrush ReferenceSubtitleBrush => BuildBrush(_referenceSubtitleColor);

    public double ReferenceSubtitleLineHeight => AppSettings.CalculateRecognitionSubtitleLineHeight(_referenceSubtitleFontSize);

    public void Update(SubtitleDisplayModel display)
    {
        var stablePrimaryTextChanged = !string.Equals(_display.StablePrimaryText, display.StablePrimaryText, StringComparison.Ordinal);
        var activePrimaryTextChanged = !string.Equals(_display.ActivePrimaryText, display.ActivePrimaryText, StringComparison.Ordinal);
        var primaryTextChanged = !string.Equals(_display.PrimaryText, display.PrimaryText, StringComparison.Ordinal);
        var primarySegmentsChanged = !SequenceEqual(_primarySegments, display.PrimarySegments);
        var referenceTextChanged = !string.Equals(_display.ReferenceText, display.ReferenceText, StringComparison.Ordinal);
        var referenceSegmentsChanged = !SequenceEqual(_referenceSegments, display.ReferenceSegments);

        _display = display;
        if (primarySegmentsChanged)
        {
            ReconcileSegments(_primarySegments, display.PrimarySegments);
        }

        if (referenceSegmentsChanged)
        {
            ReconcileSegments(_referenceSegments, display.ReferenceSegments);
        }

        if (stablePrimaryTextChanged)
        {
            OnPropertyChanged(nameof(StablePrimaryText));
        }

        if (activePrimaryTextChanged)
        {
            OnPropertyChanged(nameof(ActivePrimaryText));
        }

        if (primaryTextChanged)
        {
            OnPropertyChanged(nameof(PrimaryText));
        }

        if (primarySegmentsChanged)
        {
            OnPropertyChanged(nameof(PrimarySegments));
        }

        if (referenceTextChanged)
        {
            OnPropertyChanged(nameof(ReferenceText));
        }

        if (referenceSegmentsChanged)
        {
            OnPropertyChanged(nameof(ReferenceSegments));
        }
    }

    public void ApplyPrimarySubtitleLayout(
        double areaHeight,
        double fontSize,
        double topOffset = AppSettings.DefaultTopTranslationTopOffset,
        string? color = AppSettings.DefaultTopTranslationColor)
    {
        var normalizedAreaHeight = AppSettings.NormalizeTopTranslationAreaHeight(areaHeight);
        var normalizedFontSize = AppSettings.NormalizeTopTranslationFontSize(fontSize);
        var normalizedTopOffset = AppSettings.NormalizeTopTranslationTopOffset(topOffset);
        var normalizedColor = AppSettings.NormalizeTopTranslationColor(color);
        var fontSizeChanged = Math.Abs(_primarySubtitleFontSize - normalizedFontSize) > 0.001;

        if (Math.Abs(_primarySubtitleAreaHeight - normalizedAreaHeight) > 0.001)
        {
            _primarySubtitleAreaHeight = normalizedAreaHeight;
            OnPropertyChanged(nameof(PrimarySubtitleAreaHeight));
        }

        if (fontSizeChanged)
        {
            _primarySubtitleFontSize = normalizedFontSize;
            OnPropertyChanged(nameof(PrimarySubtitleFontSize));
            OnPropertyChanged(nameof(PrimarySubtitleLineHeight));
        }

        if (Math.Abs(_primarySubtitleTopOffset - normalizedTopOffset) > 0.001)
        {
            _primarySubtitleTopOffset = normalizedTopOffset;
            OnPropertyChanged(nameof(PrimarySubtitleTopOffset));
        }

        if (!string.Equals(_primarySubtitleColor, normalizedColor, StringComparison.Ordinal))
        {
            _primarySubtitleColor = normalizedColor;
            OnPropertyChanged(nameof(PrimarySubtitleColor));
            OnPropertyChanged(nameof(PrimarySubtitleBrush));
        }
    }

    public void ApplyReferenceSubtitleLayout(
        double areaHeight,
        double fontSize,
        double bottomOffset = AppSettings.DefaultRecognitionSubtitleBottomOffset,
        string? color = AppSettings.DefaultRecognitionSubtitleColor)
    {
        var normalizedAreaHeight = AppSettings.NormalizeRecognitionSubtitleAreaHeight(areaHeight);
        var normalizedFontSize = AppSettings.NormalizeRecognitionSubtitleFontSize(fontSize);
        var normalizedBottomOffset = AppSettings.NormalizeRecognitionSubtitleBottomOffset(bottomOffset);
        var normalizedColor = AppSettings.NormalizeRecognitionSubtitleColor(color);
        var fontSizeChanged = Math.Abs(_referenceSubtitleFontSize - normalizedFontSize) > 0.001;

        if (Math.Abs(_referenceSubtitleAreaHeight - normalizedAreaHeight) > 0.001)
        {
            _referenceSubtitleAreaHeight = normalizedAreaHeight;
            OnPropertyChanged(nameof(ReferenceSubtitleAreaHeight));
        }

        if (fontSizeChanged)
        {
            _referenceSubtitleFontSize = normalizedFontSize;
            OnPropertyChanged(nameof(ReferenceSubtitleFontSize));
            OnPropertyChanged(nameof(ReferenceSubtitleLineHeight));
        }

        if (Math.Abs(_referenceSubtitleBottomOffset - normalizedBottomOffset) > 0.001)
        {
            _referenceSubtitleBottomOffset = normalizedBottomOffset;
            OnPropertyChanged(nameof(ReferenceSubtitleBottomOffset));
        }

        if (!string.Equals(_referenceSubtitleColor, normalizedColor, StringComparison.Ordinal))
        {
            _referenceSubtitleColor = normalizedColor;
            OnPropertyChanged(nameof(ReferenceSubtitleColor));
            OnPropertyChanged(nameof(ReferenceSubtitleBrush));
        }
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));

    private static bool SequenceEqual(IReadOnlyList<string> left, IReadOnlyList<string> right)
    {
        if (ReferenceEquals(left, right))
        {
            return true;
        }

        if (left.Count != right.Count)
        {
            return false;
        }

        for (var index = 0; index < left.Count; index++)
        {
            if (!string.Equals(left[index], right[index], StringComparison.Ordinal))
            {
                return false;
            }
        }

        return true;
    }

    private static void ReconcileSegments(
        ObservableCollection<string> current,
        IReadOnlyList<string> next)
    {
        if (current.Count == next.Count)
        {
            var replacementCount = 0;
            for (var index = 0; index < current.Count; index++)
            {
                if (!string.Equals(current[index], next[index], StringComparison.Ordinal))
                {
                    replacementCount++;
                }
            }

            var commonBlock = FindLongestCommonBlock(current, next);
            var blockEditCount = current.Count + next.Count - (commonBlock.Length * 2);
            if (replacementCount <= blockEditCount)
            {
                for (var index = 0; index < current.Count; index++)
                {
                    if (!string.Equals(current[index], next[index], StringComparison.Ordinal))
                    {
                        current[index] = next[index];
                    }
                }

                return;
            }
        }

        var retainedBlock = FindLongestCommonBlock(current, next);
        for (var index = current.Count - 1;
             index >= retainedBlock.CurrentIndex + retainedBlock.Length;
             index--)
        {
            current.RemoveAt(index);
        }

        for (var index = 0; index < retainedBlock.CurrentIndex; index++)
        {
            current.RemoveAt(0);
        }

        for (var index = retainedBlock.NextIndex - 1; index >= 0; index--)
        {
            current.Insert(0, next[index]);
        }

        for (var index = retainedBlock.NextIndex + retainedBlock.Length; index < next.Count; index++)
        {
            current.Add(next[index]);
        }
    }

    private static CommonSegmentBlock FindLongestCommonBlock(
        IReadOnlyList<string> current,
        IReadOnlyList<string> next)
    {
        var best = new CommonSegmentBlock(0, 0, 0);
        for (var currentIndex = 0; currentIndex < current.Count; currentIndex++)
        {
            for (var nextIndex = 0; nextIndex < next.Count; nextIndex++)
            {
                var length = 0;
                while (currentIndex + length < current.Count &&
                       nextIndex + length < next.Count &&
                       string.Equals(
                           current[currentIndex + length],
                           next[nextIndex + length],
                           StringComparison.Ordinal))
                {
                    length++;
                }

                if (length > best.Length)
                {
                    best = new CommonSegmentBlock(currentIndex, nextIndex, length);
                }
            }
        }

        return best;
    }

    private readonly record struct CommonSegmentBlock(int CurrentIndex, int NextIndex, int Length);

    private static WpfBrush BuildBrush(string color)
    {
        var brush = new SolidColorBrush((WpfColor)WpfColorConverter.ConvertFromString(color));
        brush.Freeze();
        return brush;
    }
}
