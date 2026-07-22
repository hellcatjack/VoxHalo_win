using System.Windows;
using System.ComponentModel;
using System.Windows.Interop;
using TranslatePccs.App.ViewModels;

namespace TranslatePccs.App;

public partial class MainWindow : Window
{
    private const int WmEnterSizeMove = 0x0231;
    private const int WmExitSizeMove = 0x0232;

    private readonly SubtitleWindow _subtitleWindow;
    private readonly OperatorViewModel _viewModel;
    private readonly SubtitleUiUpdatePump? _subtitleUpdatePump;
    private HwndSource? _source;

    public MainWindow(
        OperatorViewModel viewModel,
        SubtitleWindow subtitleWindow,
        SubtitleUiUpdatePump? subtitleUpdatePump = null)
    {
        InitializeComponent();
        _viewModel = viewModel;
        _subtitleWindow = subtitleWindow;
        _subtitleUpdatePump = subtitleUpdatePump;
        DataContext = viewModel;
        AuthPasswordBox.Password = viewModel.AuthPassword;
        _viewModel.PropertyChanged += OnOperatorViewModelPropertyChanged;
        ApplySubtitleLayoutSettings();
    }

    public static bool IsInteractiveMoveMessage(int message) =>
        message is WmEnterSizeMove or WmExitSizeMove;

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        _source = (HwndSource?)PresentationSource.FromVisual(this);
        _source?.AddHook(OnWindowMessage);
    }

    protected override void OnContentRendered(EventArgs e)
    {
        base.OnContentRendered(e);
        ShowSubtitleWindowOnSelectedMonitor();
    }

    public void ShowSubtitleWindowOnSelectedMonitor()
    {
        if (_viewModel.SelectedMonitor is not null)
        {
            ApplySubtitleLayoutSettings();
            _subtitleWindow.PlaceOnMonitor(_viewModel.SelectedMonitor, _viewModel.SelectedDisplayMode);
            if (!_subtitleWindow.IsVisible)
            {
                _subtitleWindow.Show();
            }
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        _source?.RemoveHook(OnWindowMessage);
        _source = null;
        _subtitleUpdatePump?.EndInteractiveWindowMove();
        _viewModel.PropertyChanged -= OnOperatorViewModelPropertyChanged;
        base.OnClosed(e);
    }

    private IntPtr OnWindowMessage(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WmEnterSizeMove)
        {
            _subtitleUpdatePump?.BeginInteractiveWindowMove();
        }
        else if (msg == WmExitSizeMove)
        {
            _subtitleUpdatePump?.EndInteractiveWindowMove();
        }

        return IntPtr.Zero;
    }

    private void OnOperatorViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(OperatorViewModel.SelectedMonitor) or nameof(OperatorViewModel.SelectedDisplayMode))
        {
            ShowSubtitleWindowOnSelectedMonitor();
        }
        else if (e.PropertyName is nameof(OperatorViewModel.TopTranslationAreaHeight) or
                 nameof(OperatorViewModel.TopTranslationFontSize) or
                 nameof(OperatorViewModel.TopTranslationTopOffset) or
                 nameof(OperatorViewModel.SelectedTopTranslationColorOption) or
                 nameof(OperatorViewModel.RecognitionSubtitleAreaHeight) or
                 nameof(OperatorViewModel.RecognitionSubtitleFontSize) or
                 nameof(OperatorViewModel.RecognitionSubtitleBottomOffset) or
                 nameof(OperatorViewModel.SelectedRecognitionSubtitleColorOption))
        {
            ApplySubtitleLayoutSettings();
        }
    }

    private void ApplySubtitleLayoutSettings()
    {
        _subtitleWindow.ApplyPrimarySubtitleLayout(
            _viewModel.TopTranslationAreaHeight,
            _viewModel.TopTranslationFontSize,
            _viewModel.TopTranslationTopOffset,
            _viewModel.SelectedTopTranslationColorOption.HexColor);
        _subtitleWindow.ApplyReferenceSubtitleLayout(
            _viewModel.RecognitionSubtitleAreaHeight,
            _viewModel.RecognitionSubtitleFontSize,
            _viewModel.RecognitionSubtitleBottomOffset,
            _viewModel.SelectedRecognitionSubtitleColorOption.HexColor);
    }

    private void OnAuthPasswordChanged(object sender, RoutedEventArgs e)
    {
        _viewModel.AuthPassword = AuthPasswordBox.Password;
    }

    private void OnStartButtonClick(object sender, RoutedEventArgs e)
    {
        HotwordsTextBox.GetBindingExpression(System.Windows.Controls.TextBox.TextProperty)?.UpdateSource();
    }
}
