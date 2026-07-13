using System.Windows;
using System.Windows.Interop;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows.Threading;
using WpfBrushes = System.Windows.Media.Brushes;
using TranslatePccs.App.Core;
using TranslatePccs.App.Display;
using TranslatePccs.App.Settings;
using TranslatePccs.App.ViewModels;

namespace TranslatePccs.App;

public partial class SubtitleWindow : Window
{
    private const int GwlExStyle = -20;
    private const long WsExTransparent = 0x00000020;
    private const long WsExToolWindow = 0x00000080;
    private const long WsExNoActivate = 0x08000000;
    private readonly SubtitleViewModel _viewModel;
    private bool _primaryScrollQueued;
    private bool _referenceScrollQueued;

    public SubtitleWindow(SubtitleViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;
        viewModel.PropertyChanged += OnSubtitleViewModelPropertyChanged;
        PrimarySubtitleItemsControl.SizeChanged += (_, _) => QueuePrimarySubtitleScrollToEnd();
        ReferenceSubtitleItemsControl.SizeChanged += (_, _) => QueueReferenceSubtitleScrollToEnd();
        ApplyPrimarySubtitleLayout(
            viewModel.PrimarySubtitleAreaHeight,
            viewModel.PrimarySubtitleFontSize,
            viewModel.PrimarySubtitleTopOffset,
            viewModel.PrimarySubtitleColor);
        ApplyReferenceSubtitleLayout(
            viewModel.ReferenceSubtitleAreaHeight,
            viewModel.ReferenceSubtitleFontSize,
            viewModel.ReferenceSubtitleBottomOffset,
            viewModel.ReferenceSubtitleColor);
        ApplyTransparentOverlayProperties();
    }

    public void PlaceOnMonitor(MonitorInfo monitor, DisplayMode mode)
    {
        Left = monitor.Left;
        Top = monitor.Top;
        Width = monitor.Width;
        Height = monitor.Height;
        WindowState = WindowState.Normal;
        ApplyTransparentOverlayProperties();
        ApplyTransparentOverlayExtendedStyles();
    }

    public void ApplyPrimarySubtitleLayout(
        double areaHeight,
        double fontSize,
        double topOffset = AppSettings.DefaultTopTranslationTopOffset,
        string? color = AppSettings.DefaultTopTranslationColor)
    {
        PrimarySubtitleScrollViewer.Height = AppSettings.NormalizeTopTranslationAreaHeight(areaHeight);
        PrimarySubtitleScrollViewer.Margin = new Thickness(
            0,
            AppSettings.NormalizeTopTranslationTopOffset(topOffset),
            0,
            0);
        _viewModel.ApplyPrimarySubtitleLayout(areaHeight, fontSize, topOffset, color);
        QueuePrimarySubtitleScrollToEnd();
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

        ReferenceSubtitleScrollViewer.Height = normalizedAreaHeight;
        ReferenceSubtitleScrollViewer.Margin = new Thickness(0, 14, 0, normalizedBottomOffset);
        _viewModel.ApplyReferenceSubtitleLayout(areaHeight, fontSize, bottomOffset, color);
        QueueReferenceSubtitleScrollToEnd();
    }

    internal static IntPtr AddTransparentOverlayExtendedStyles(IntPtr currentStyle)
    {
        var style = currentStyle.ToInt64();
        style |= WsExTransparent | WsExToolWindow | WsExNoActivate;
        return new IntPtr(style);
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        ApplyTransparentOverlayExtendedStyles();
    }

    protected override void OnClosed(EventArgs e)
    {
        _viewModel.PropertyChanged -= OnSubtitleViewModelPropertyChanged;
        base.OnClosed(e);
    }

    private void ApplyTransparentOverlayProperties()
    {
        Background = WpfBrushes.Transparent;
        Topmost = true;
        ShowActivated = false;
        IsHitTestVisible = false;
    }

    private void OnSubtitleViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(SubtitleViewModel.PrimarySegments) or nameof(SubtitleViewModel.ActivePrimaryText))
        {
            QueuePrimarySubtitleScrollToEnd();
        }

        if (e.PropertyName is nameof(SubtitleViewModel.ReferenceSegments) or nameof(SubtitleViewModel.ReferenceText))
        {
            QueueReferenceSubtitleScrollToEnd();
        }
    }

    private void QueuePrimarySubtitleScrollToEnd()
    {
        if (_primaryScrollQueued || Dispatcher.HasShutdownStarted || Dispatcher.HasShutdownFinished)
        {
            return;
        }

        _primaryScrollQueued = true;
        Dispatcher.BeginInvoke(ScrollPrimarySubtitleToEnd, DispatcherPriority.Background);
    }

    private void ScrollPrimarySubtitleToEnd()
    {
        _primaryScrollQueued = false;
        PrimarySubtitleScrollViewer.ScrollToEnd();
    }

    private void QueueReferenceSubtitleScrollToEnd()
    {
        if (_referenceScrollQueued || Dispatcher.HasShutdownStarted || Dispatcher.HasShutdownFinished)
        {
            return;
        }

        _referenceScrollQueued = true;
        Dispatcher.BeginInvoke(ScrollReferenceSubtitleToEnd, DispatcherPriority.Background);
    }

    private void ScrollReferenceSubtitleToEnd()
    {
        _referenceScrollQueued = false;
        ReferenceSubtitleScrollViewer.ScrollToEnd();
    }

    private void ApplyTransparentOverlayExtendedStyles()
    {
        var handle = new WindowInteropHelper(this).Handle;
        if (handle == IntPtr.Zero)
        {
            return;
        }

        var currentStyle = GetWindowLongPtr(handle, GwlExStyle);
        var nextStyle = AddTransparentOverlayExtendedStyles(currentStyle);
        if (nextStyle != currentStyle)
        {
            SetWindowLongPtr(handle, GwlExStyle, nextStyle);
        }
    }

    private static IntPtr GetWindowLongPtr(IntPtr handle, int index) =>
        IntPtr.Size == 8
            ? GetWindowLongPtr64(handle, index)
            : new IntPtr(GetWindowLong32(handle, index));

    private static IntPtr SetWindowLongPtr(IntPtr handle, int index, IntPtr value) =>
        IntPtr.Size == 8
            ? SetWindowLongPtr64(handle, index, value)
            : new IntPtr(SetWindowLong32(handle, index, value.ToInt32()));

    [DllImport("user32.dll", EntryPoint = "GetWindowLong")]
    private static extern int GetWindowLong32(IntPtr handle, int index);

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtr")]
    private static extern IntPtr GetWindowLongPtr64(IntPtr handle, int index);

    [DllImport("user32.dll", EntryPoint = "SetWindowLong")]
    private static extern int SetWindowLong32(IntPtr handle, int index, int value);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtr")]
    private static extern IntPtr SetWindowLongPtr64(IntPtr handle, int index, IntPtr value);
}
