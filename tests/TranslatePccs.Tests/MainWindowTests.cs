using FluentAssertions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using TranslatePccs.App;
using TranslatePccs.App.Audio;
using TranslatePccs.App.Core;
using TranslatePccs.App.Display;
using TranslatePccs.App.Protocol;
using TranslatePccs.App.Session;
using TranslatePccs.App.Settings;
using TranslatePccs.App.ViewModels;

namespace TranslatePccs.Tests;

public sealed class MainWindowTests
{
    [Fact]
    public void MainWindowRecognizesNativeInteractiveMoveMessages()
    {
        MainWindow.IsInteractiveMoveMessage(0x0231).Should().BeTrue();
        MainWindow.IsInteractiveMoveMessage(0x0232).Should().BeTrue();
        MainWindow.IsInteractiveMoveMessage(0x000F).Should().BeFalse();
    }

    [Fact]
    public void MainWindowUsesStructuredOperatorConsoleLayout()
    {
        RunOnSta(() =>
        {
            var audio = new FakeAudioCaptureService();
            var coordinator = new SubtitleSessionCoordinator(
                new FakeVoxBridgeClient(),
                audio,
                new SubtitleStateStore(TranslationDirection.EnglishToChinese));
            var settingsPath = Path.Combine(Directory.CreateTempSubdirectory().FullName, "settings.json");
            var viewModel = new OperatorViewModel(coordinator, new SettingsStore(settingsPath), audio, new MonitorService());
            var subtitleWindow = new SubtitleWindow(new SubtitleViewModel());
            var mainWindow = new MainWindow(viewModel, subtitleWindow);
            try
            {
                var shell = mainWindow.FindName("ShellRoot").Should().BeOfType<Grid>().Subject;
                var sessionPanel = mainWindow.FindName("SessionPanel").Should().BeOfType<Border>().Subject;
                var overlayPanel = mainWindow.FindName("OverlayPanel").Should().BeOfType<Border>().Subject;
                var translationLayoutGroup = mainWindow.FindName("TranslationLayoutGroup").Should().BeOfType<Border>().Subject;
                var recognitionLayoutGroup = mainWindow.FindName("RecognitionLayoutGroup").Should().BeOfType<Border>().Subject;
                var statusPanel = mainWindow.FindName("StatusPanel").Should().BeOfType<Border>().Subject;
                var actionBar = mainWindow.FindName("ActionBar").Should().BeOfType<Grid>().Subject;

                shell.Background.Should().BeOfType<SolidColorBrush>()
                    .Which.Color.Should().Be(Color.FromRgb(246, 248, 251));
                sessionPanel.CornerRadius.Should().Be(new CornerRadius(8));
                overlayPanel.CornerRadius.Should().Be(new CornerRadius(8));
                translationLayoutGroup.CornerRadius.Should().Be(new CornerRadius(6));
                recognitionLayoutGroup.CornerRadius.Should().Be(new CornerRadius(6));
                statusPanel.CornerRadius.Should().Be(new CornerRadius(8));
                actionBar.HorizontalAlignment.Should().Be(HorizontalAlignment.Stretch);
            }
            finally
            {
                mainWindow.Close();
                subtitleWindow.Close();
            }
        });
    }

    [Fact]
    public void MainWindowProvidesAnAutomaticallyPersistedMultilineHotwordEditor()
    {
        RunOnSta(() =>
        {
            var audio = new FakeAudioCaptureService();
            var coordinator = new SubtitleSessionCoordinator(
                new FakeVoxBridgeClient(),
                audio,
                new SubtitleStateStore(TranslationDirection.EnglishToChinese));
            var settingsPath = Path.Combine(Directory.CreateTempSubdirectory().FullName, "settings.json");
            var viewModel = new OperatorViewModel(coordinator, new SettingsStore(settingsPath), audio, new MonitorService());
            var subtitleWindow = new SubtitleWindow(new SubtitleViewModel());
            var mainWindow = new MainWindow(viewModel, subtitleWindow);
            try
            {
                var editor = mainWindow.FindName("HotwordsTextBox").Should().BeOfType<TextBox>().Subject;

                editor.AcceptsReturn.Should().BeTrue();
                editor.TextWrapping.Should().Be(TextWrapping.Wrap);
                editor.VerticalScrollBarVisibility.Should().Be(ScrollBarVisibility.Auto);
                editor.VerticalContentAlignment.Should().Be(VerticalAlignment.Top);
                editor.ToolTip.Should().BeOfType<string>().Which.Should().Contain("24").And.Contain("160");

                var textBinding = BindingOperations.GetBinding(editor, TextBox.TextProperty);
                textBinding.Should().NotBeNull();
                textBinding!.Path.Path.Should().Be(nameof(OperatorViewModel.HotwordsText));
                textBinding.Mode.Should().Be(BindingMode.TwoWay);
                textBinding.UpdateSourceTrigger.Should().Be(UpdateSourceTrigger.PropertyChanged);
                textBinding.Delay.Should().Be(300);

                var enabledBinding = BindingOperations.GetBinding(editor, UIElement.IsEnabledProperty);
                enabledBinding.Should().NotBeNull();
                enabledBinding!.Path.Path.Should().Be(nameof(OperatorViewModel.CanEditSessionSettings));
            }
            finally
            {
                mainWindow.Close();
                subtitleWindow.Close();
            }
        });
    }

    [Fact]
    public void MainWindowFlushesPendingHotwordTextBeforeStartingTheSession()
    {
        RunOnSta(() =>
        {
            var audio = new FakeAudioCaptureService();
            var client = new FakeVoxBridgeClient();
            var coordinator = new SubtitleSessionCoordinator(
                client,
                audio,
                new SubtitleStateStore(TranslationDirection.EnglishToChinese));
            var settingsPath = Path.Combine(Directory.CreateTempSubdirectory().FullName, "settings.json");
            var viewModel = new OperatorViewModel(coordinator, new SettingsStore(settingsPath), audio, new MonitorService());
            var subtitleWindow = new SubtitleWindow(new SubtitleViewModel());
            var mainWindow = new MainWindow(viewModel, subtitleWindow);
            try
            {
                mainWindow.ShowActivated = false;
                mainWindow.Show();
                var editor = mainWindow.FindName("HotwordsTextBox").Should().BeOfType<TextBox>().Subject;
                var startButton = mainWindow.FindName("StartButton").Should().BeOfType<Button>().Subject;
                editor.SetCurrentValue(TextBox.TextProperty, "Node.js Qwen3-ASR");

                startButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                viewModel.StartCommand.Execute(null);

                client.StartedContextTerms.Should().Equal("Node.js", "Qwen3-ASR");
            }
            finally
            {
                mainWindow.Close();
                subtitleWindow.Close();
            }
        });
    }

    [Fact]
    public void ChangingSelectedMonitorMovesVisibleSubtitleWindowImmediately()
    {
        RunOnSta(() =>
        {
            var audio = new FakeAudioCaptureService();
            var coordinator = new SubtitleSessionCoordinator(
                new FakeVoxBridgeClient(),
                audio,
                new SubtitleStateStore(TranslationDirection.EnglishToChinese));
            var settingsPath = Path.Combine(Directory.CreateTempSubdirectory().FullName, "settings.json");
            var viewModel = new OperatorViewModel(coordinator, new SettingsStore(settingsPath), audio, new MonitorService());
            var subtitleWindow = new SubtitleWindow(new SubtitleViewModel());
            var mainWindow = new MainWindow(viewModel, subtitleWindow);
            try
            {
                var targetMonitor = new MonitorInfo(@"\\.\DISPLAY_TEST", "Target", 123, 234, 800, 600, false);

                viewModel.SelectedMonitor = targetMonitor;

                subtitleWindow.Left.Should().Be(123);
                subtitleWindow.Top.Should().Be(234);
                subtitleWindow.Width.Should().Be(800);
                subtitleWindow.Height.Should().Be(600);
            }
            finally
            {
                mainWindow.Close();
                subtitleWindow.Close();
            }
        });
    }

    [Fact]
    public void ChangingTopTranslationLayoutUpdatesSubtitleWindowImmediately()
    {
        RunOnSta(() =>
        {
            var audio = new FakeAudioCaptureService();
            var coordinator = new SubtitleSessionCoordinator(
                new FakeVoxBridgeClient(),
                audio,
                new SubtitleStateStore(TranslationDirection.EnglishToChinese));
            var settingsPath = Path.Combine(Directory.CreateTempSubdirectory().FullName, "settings.json");
            var viewModel = new OperatorViewModel(coordinator, new SettingsStore(settingsPath), audio, new MonitorService());
            var subtitleViewModel = new SubtitleViewModel();
            var subtitleWindow = new SubtitleWindow(subtitleViewModel);
            var mainWindow = new MainWindow(viewModel, subtitleWindow);
            try
            {
                var scrollViewer = subtitleWindow.FindName("PrimarySubtitleScrollViewer").Should().BeOfType<ScrollViewer>().Subject;

                viewModel.TopTranslationAreaHeight = 392;
                viewModel.TopTranslationFontSize = 26;
                viewModel.TopTranslationTopOffset = 144;
                viewModel.SelectedTopTranslationColorOption = viewModel.TopTranslationColorOptions.Single(option => option.HexColor == "#FFD966");

                scrollViewer.Height.Should().Be(392);
                scrollViewer.Margin.Top.Should().Be(144);
                subtitleViewModel.PrimarySubtitleFontSize.Should().Be(26);
                subtitleViewModel.PrimarySubtitleLineHeight.Should().Be(32);
                subtitleViewModel.PrimarySubtitleColor.Should().Be("#FFD966");
            }
            finally
            {
                mainWindow.Close();
                subtitleWindow.Close();
            }
        });
    }

    [Fact]
    public void ChangingRecognitionSubtitleLayoutUpdatesSubtitleWindowImmediately()
    {
        RunOnSta(() =>
        {
            var audio = new FakeAudioCaptureService();
            var coordinator = new SubtitleSessionCoordinator(
                new FakeVoxBridgeClient(),
                audio,
                new SubtitleStateStore(TranslationDirection.EnglishToChinese));
            var settingsPath = Path.Combine(Directory.CreateTempSubdirectory().FullName, "settings.json");
            var viewModel = new OperatorViewModel(coordinator, new SettingsStore(settingsPath), audio, new MonitorService());
            var subtitleViewModel = new SubtitleViewModel();
            var subtitleWindow = new SubtitleWindow(subtitleViewModel);
            var mainWindow = new MainWindow(viewModel, subtitleWindow);
            try
            {
                var reference = subtitleWindow.FindName("ReferenceSubtitleScrollViewer").Should().BeOfType<ScrollViewer>().Subject;

                viewModel.RecognitionSubtitleAreaHeight = 128;
                viewModel.RecognitionSubtitleFontSize = 22;
                viewModel.RecognitionSubtitleBottomOffset = 72;
                viewModel.SelectedRecognitionSubtitleColorOption = viewModel.SubtitleColorOptions.Single(option => option.HexColor == "#8FE8FF");

                reference.Height.Should().Be(128);
                reference.Margin.Bottom.Should().Be(72);
                subtitleViewModel.ReferenceSubtitleFontSize.Should().Be(22);
                subtitleViewModel.ReferenceSubtitleLineHeight.Should().Be(29);
                subtitleViewModel.ReferenceSubtitleColor.Should().Be("#8FE8FF");
            }
            finally
            {
                mainWindow.Close();
                subtitleWindow.Close();
            }
        });
    }

    private static void RunOnSta(Action action)
    {
        Exception? exception = null;
        var thread = new Thread(() =>
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                exception = ex;
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        if (exception is not null)
        {
            throw exception;
        }
    }

    private sealed class FakeAudioCaptureService : IAudioCaptureService
    {
        public event EventHandler<byte[]>? PcmFrameReady
        {
            add { }
            remove { }
        }

        public IReadOnlyList<AudioDeviceInfo> EnumerateInputDevices() =>
            [new AudioDeviceInfo(NAudioCaptureService.SystemAudioDeviceId, "System Audio (default output)", true)];

        public Task StartAsync(AudioDeviceInfo device, CancellationToken cancellationToken) => Task.CompletedTask;

        public Task StopAsync() => Task.CompletedTask;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    private sealed class FakeVoxBridgeClient : IVoxBridgeClient
    {
        public event EventHandler<VoxBridgeEvent>? EventReceived
        {
            add { }
            remove { }
        }

        public event EventHandler<string>? StatusChanged
        {
            add { }
            remove { }
        }

        public bool IsConnected => false;

        public string[]? StartedContextTerms { get; private set; }

        public Task ConnectAsync(Uri uri, VoxBridgeAuthCredentials? authCredentials, CancellationToken cancellationToken) => Task.CompletedTask;

        public Task StartAsync(
            TranslationDirection direction,
            IReadOnlyList<string> asrContextTerms,
            CancellationToken cancellationToken)
        {
            StartedContextTerms = asrContextTerms.ToArray();
            return Task.CompletedTask;
        }

        public Task SetTranslationDirectionAsync(TranslationDirection direction, CancellationToken cancellationToken) => Task.CompletedTask;

        public Task SendAudioFrameAsync(byte[] pcm16Frame, CancellationToken cancellationToken) => Task.CompletedTask;

        public Task FinishAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
