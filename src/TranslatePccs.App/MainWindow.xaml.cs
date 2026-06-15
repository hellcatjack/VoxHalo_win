using System.Windows;
using TranslatePccs.App.ViewModels;

namespace TranslatePccs.App;

public partial class MainWindow : Window
{
    private readonly SubtitleWindow _subtitleWindow;
    private readonly OperatorViewModel _viewModel;

    public MainWindow(OperatorViewModel viewModel, SubtitleWindow subtitleWindow)
    {
        InitializeComponent();
        _viewModel = viewModel;
        _subtitleWindow = subtitleWindow;
        DataContext = viewModel;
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
            _subtitleWindow.PlaceOnMonitor(_viewModel.SelectedMonitor, _viewModel.SelectedDisplayMode);
            if (!_subtitleWindow.IsVisible)
            {
                _subtitleWindow.Show();
            }
        }
    }
}
