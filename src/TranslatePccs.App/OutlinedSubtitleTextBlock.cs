using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using WpfControl = System.Windows.Controls.Control;
using WpfSize = System.Windows.Size;

namespace TranslatePccs.App;

public sealed class OutlinedSubtitleTextBlock : WpfControl
{
    private Geometry? _cachedGeometry;
    private GeometryCacheKey? _cachedGeometryKey;

    public static readonly DependencyProperty TextProperty =
        DependencyProperty.Register(
            nameof(Text),
            typeof(string),
            typeof(OutlinedSubtitleTextBlock),
            new FrameworkPropertyMetadata(string.Empty, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty TextAlignmentProperty =
        DependencyProperty.Register(
            nameof(TextAlignment),
            typeof(TextAlignment),
            typeof(OutlinedSubtitleTextBlock),
            new FrameworkPropertyMetadata(TextAlignment.Left, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty TextWrappingProperty =
        DependencyProperty.Register(
            nameof(TextWrapping),
            typeof(TextWrapping),
            typeof(OutlinedSubtitleTextBlock),
            new FrameworkPropertyMetadata(TextWrapping.Wrap, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty TextTrimmingProperty =
        DependencyProperty.Register(
            nameof(TextTrimming),
            typeof(TextTrimming),
            typeof(OutlinedSubtitleTextBlock),
            new FrameworkPropertyMetadata(TextTrimming.None, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty LineHeightProperty =
        DependencyProperty.Register(
            nameof(LineHeight),
            typeof(double),
            typeof(OutlinedSubtitleTextBlock),
            new FrameworkPropertyMetadata(double.NaN, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty OutlineBrushProperty =
        DependencyProperty.Register(
            nameof(OutlineBrush),
            typeof(System.Windows.Media.Brush),
            typeof(OutlinedSubtitleTextBlock),
            new FrameworkPropertyMetadata(System.Windows.Media.Brushes.Black, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty OutlineThicknessProperty =
        DependencyProperty.Register(
            nameof(OutlineThickness),
            typeof(double),
            typeof(OutlinedSubtitleTextBlock),
            new FrameworkPropertyMetadata(1.5, FrameworkPropertyMetadataOptions.AffectsRender));

    static OutlinedSubtitleTextBlock()
    {
        FontFamilyProperty.OverrideMetadata(
            typeof(OutlinedSubtitleTextBlock),
            new FrameworkPropertyMetadata(System.Windows.SystemFonts.MessageFontFamily, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));
        FontSizeProperty.OverrideMetadata(
            typeof(OutlinedSubtitleTextBlock),
            new FrameworkPropertyMetadata(System.Windows.SystemFonts.MessageFontSize, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));
        FontStyleProperty.OverrideMetadata(
            typeof(OutlinedSubtitleTextBlock),
            new FrameworkPropertyMetadata(FontStyles.Normal, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));
        FontWeightProperty.OverrideMetadata(
            typeof(OutlinedSubtitleTextBlock),
            new FrameworkPropertyMetadata(FontWeights.Normal, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));
        FontStretchProperty.OverrideMetadata(
            typeof(OutlinedSubtitleTextBlock),
            new FrameworkPropertyMetadata(FontStretches.Normal, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));
        ForegroundProperty.OverrideMetadata(
            typeof(OutlinedSubtitleTextBlock),
            new FrameworkPropertyMetadata(System.Windows.Media.Brushes.White, FrameworkPropertyMetadataOptions.AffectsRender));
    }

    public string Text
    {
        get => (string)GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    public TextAlignment TextAlignment
    {
        get => (TextAlignment)GetValue(TextAlignmentProperty);
        set => SetValue(TextAlignmentProperty, value);
    }

    public TextWrapping TextWrapping
    {
        get => (TextWrapping)GetValue(TextWrappingProperty);
        set => SetValue(TextWrappingProperty, value);
    }

    public TextTrimming TextTrimming
    {
        get => (TextTrimming)GetValue(TextTrimmingProperty);
        set => SetValue(TextTrimmingProperty, value);
    }

    public double LineHeight
    {
        get => (double)GetValue(LineHeightProperty);
        set => SetValue(LineHeightProperty, value);
    }

    public System.Windows.Media.Brush OutlineBrush
    {
        get => (System.Windows.Media.Brush)GetValue(OutlineBrushProperty);
        set => SetValue(OutlineBrushProperty, value);
    }

    public double OutlineThickness
    {
        get => (double)GetValue(OutlineThicknessProperty);
        set => SetValue(OutlineThicknessProperty, value);
    }

    internal Geometry? CachedGeometry => _cachedGeometry;

    protected override WpfSize MeasureOverride(WpfSize constraint)
    {
        if (string.IsNullOrEmpty(Text))
        {
            return new WpfSize(0, 0);
        }

        var maxWidth = ResolveMaxTextWidth(constraint.Width);
        var formattedText = BuildFormattedText(maxWidth);
        return new WpfSize(
            Math.Min(maxWidth, formattedText.WidthIncludingTrailingWhitespace),
            formattedText.Height);
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        base.OnRender(drawingContext);

        if (string.IsNullOrEmpty(Text))
        {
            return;
        }

        var geometry = GetOrBuildGeometry(ResolveMaxTextWidth(RenderSize.Width));
        var thickness = Math.Max(0, OutlineThickness);
        if (thickness > 0)
        {
            var outlinePen = new System.Windows.Media.Pen(OutlineBrush, thickness * 2)
            {
                LineJoin = PenLineJoin.Round
            };
            drawingContext.DrawGeometry(OutlineBrush, outlinePen, geometry);
        }

        drawingContext.DrawGeometry(Foreground, null, geometry);
    }

    private Geometry GetOrBuildGeometry(double maxTextWidth)
    {
        var pixelsPerDip = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        var key = new GeometryCacheKey(
            Text,
            maxTextWidth,
            FontFamily.Source,
            FontSize,
            FontStyle,
            FontWeight,
            FontStretch,
            TextAlignment,
            TextTrimming,
            FlowDirection,
            IsUsablePositiveNumber(LineHeight) ? LineHeight : 0,
            pixelsPerDip);
        if (_cachedGeometry is not null &&
            _cachedGeometryKey == key)
        {
            return _cachedGeometry;
        }

        var formattedText = BuildFormattedText(maxTextWidth, pixelsPerDip);
        var geometry = formattedText.BuildGeometry(new System.Windows.Point(0, 0));
        if (geometry.CanFreeze)
        {
            geometry.Freeze();
        }

        _cachedGeometry = geometry;
        _cachedGeometryKey = key;
        return geometry;
    }

    private FormattedText BuildFormattedText(double maxTextWidth)
    {
        var pixelsPerDip = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        return BuildFormattedText(maxTextWidth, pixelsPerDip);
    }

    private FormattedText BuildFormattedText(double maxTextWidth, double pixelsPerDip)
    {
        var typeface = new Typeface(FontFamily, FontStyle, FontWeight, FontStretch);
        var formattedText = new FormattedText(
            Text,
            CultureInfo.CurrentUICulture,
            FlowDirection,
            typeface,
            FontSize,
            Foreground,
            pixelsPerDip)
        {
            MaxTextWidth = maxTextWidth,
            TextAlignment = TextAlignment,
            Trimming = TextTrimming
        };

        if (IsUsablePositiveNumber(LineHeight))
        {
            formattedText.LineHeight = LineHeight;
        }

        return formattedText;
    }

    private double ResolveMaxTextWidth(double availableWidth)
    {
        if (TextWrapping == TextWrapping.NoWrap)
        {
            return 100000;
        }

        if (IsUsablePositiveNumber(availableWidth))
        {
            return Math.Max(1, availableWidth);
        }

        return 100000;
    }

    private static bool IsUsablePositiveNumber(double value) =>
        !double.IsNaN(value) && !double.IsInfinity(value) && value > 0;

    private readonly record struct GeometryCacheKey(
        string Text,
        double MaxTextWidth,
        string FontFamily,
        double FontSize,
        System.Windows.FontStyle FontStyle,
        FontWeight FontWeight,
        FontStretch FontStretch,
        TextAlignment TextAlignment,
        TextTrimming TextTrimming,
        System.Windows.FlowDirection FlowDirection,
        double LineHeight,
        double PixelsPerDip);
}
