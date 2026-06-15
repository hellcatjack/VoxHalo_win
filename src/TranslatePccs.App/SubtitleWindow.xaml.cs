using System.Windows;
using TranslatePccs.App.Core;
using TranslatePccs.App.Display;
using TranslatePccs.App.ViewModels;

namespace TranslatePccs.App;

public partial class SubtitleWindow : Window
{
    public SubtitleWindow(SubtitleViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }

    public void PlaceOnMonitor(MonitorInfo monitor, DisplayMode mode)
    {
        Left = monitor.Left;
        Top = monitor.Top;
        Width = monitor.Width;
        Height = monitor.Height;
        WindowState = WindowState.Normal;

        if (mode == DisplayMode.Overlay)
        {
            AllowsTransparency = true;
            Background = System.Windows.Media.Brushes.Transparent;
            Topmost = true;
        }
        else
        {
            AllowsTransparency = false;
            Background = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(5, 5, 5));
            Topmost = true;
        }
    }
}
