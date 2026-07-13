using Microsoft.Extensions.DependencyInjection;
using System.Windows;
using TranslatePccs.App.Audio;
using TranslatePccs.App.Core;
using TranslatePccs.App.Diagnostics;
using TranslatePccs.App.Display;
using TranslatePccs.App.Protocol;
using TranslatePccs.App.Session;
using TranslatePccs.App.Settings;
using TranslatePccs.App.ViewModels;

namespace TranslatePccs.App;

public partial class App : System.Windows.Application
{
    private ServiceProvider? _services;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        var services = new ServiceCollection();
        services.AddSingleton<SettingsStore>();
        services.AddSingleton(_ => new DiagnosticsLogger(isEnabled: IsDiagnosticsEnabled()));
        services.AddSingleton<MonitorService>();
        services.AddSingleton<IAudioCaptureService, NAudioCaptureService>();
        services.AddSingleton<IVoxBridgeClient, VoxBridgeClient>();
        services.AddSingleton(new SubtitleStateStore(TranslationDirection.ChineseToEnglish));
        services.AddSingleton<SubtitleSessionCoordinator>();
        services.AddSingleton<SubtitleViewModel>();
        services.AddSingleton(provider => new SubtitleUiUpdatePump(
            Dispatcher,
            provider.GetRequiredService<SubtitleViewModel>().Update));
        services.AddSingleton<OperatorViewModel>();
        services.AddSingleton<SubtitleWindow>();
        services.AddSingleton<MainWindow>();
        _services = services.BuildServiceProvider();
        var coordinator = _services.GetRequiredService<SubtitleSessionCoordinator>();
        var subtitleUpdatePump = _services.GetRequiredService<SubtitleUiUpdatePump>();
        coordinator.SubtitleChanged += (_, display) =>
        {
            subtitleUpdatePump.Post(display);
        };
        MainWindow = _services.GetRequiredService<MainWindow>();
        MainWindow.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _services?.Dispose();
        base.OnExit(e);
    }

    private static bool IsDiagnosticsEnabled() =>
        string.Equals(
            Environment.GetEnvironmentVariable("TRANSLATEPCCS_DIAGNOSTICS"),
            "1",
            StringComparison.Ordinal);
}
