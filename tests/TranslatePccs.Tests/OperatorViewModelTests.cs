using FluentAssertions;
using System.Text.Json;
using TranslatePccs.App.Audio;
using TranslatePccs.App.Core;
using TranslatePccs.App.Display;
using TranslatePccs.App.Protocol;
using TranslatePccs.App.Session;
using TranslatePccs.App.Settings;
using TranslatePccs.App.ViewModels;

namespace TranslatePccs.Tests;

[CollectionDefinition(EnvironmentVariableTestCollection.Name, DisableParallelization = true)]
public sealed class EnvironmentVariableTestCollection
{
    public const string Name = "Environment variable tests";
}

[Collection(EnvironmentVariableTestCollection.Name)]
public sealed class OperatorViewModelTests
{
    [Fact]
    public void DisplayModeOptionsOnlyAllowTransparentOverlay()
    {
        var audio = new FakeAudioCaptureService();
        var coordinator = new SubtitleSessionCoordinator(
            new FakeVoxBridgeClient(),
            audio,
            new SubtitleStateStore(TranslationDirection.ChineseToEnglish));
        var dir = Directory.CreateTempSubdirectory();
        var settings = new SettingsStore(Path.Combine(dir.FullName, "settings.json"));

        var viewModel = new OperatorViewModel(coordinator, settings, audio, new MonitorService());

        viewModel.DisplayModes.Should().Equal(DisplayMode.Overlay);
    }

    [Fact]
    public void LegacyFullScreenSettingIsNormalizedToOverlay()
    {
        var audio = new FakeAudioCaptureService();
        var coordinator = new SubtitleSessionCoordinator(
            new FakeVoxBridgeClient(),
            audio,
            new SubtitleStateStore(TranslationDirection.ChineseToEnglish));
        var dir = Directory.CreateTempSubdirectory();
        var settings = new SettingsStore(Path.Combine(dir.FullName, "settings.json"));
        settings.Save(new AppSettings(
            "ws://192.168.1.31:8024/ws",
            TranslationDirection.ChineseToEnglish,
            NAudioCaptureService.SystemAudioDeviceId,
            null,
            DisplayMode.FullScreen));

        var viewModel = new OperatorViewModel(coordinator, settings, audio, new MonitorService());

        viewModel.BackendUrl.Should().Be(AppSettings.PublicBackendUrl);
        viewModel.SelectedDisplayMode.Should().Be(DisplayMode.Overlay);
    }

    [Fact]
    public void LoadsSubtitleLayoutSettings()
    {
        var audio = new FakeAudioCaptureService();
        var coordinator = new SubtitleSessionCoordinator(
            new FakeVoxBridgeClient(),
            audio,
            new SubtitleStateStore(TranslationDirection.ChineseToEnglish));
        var dir = Directory.CreateTempSubdirectory();
        var path = Path.Combine(dir.FullName, "settings.json");
        var settings = new SettingsStore(path);
        settings.Save(new AppSettings(
            AppSettings.PublicBackendUrl,
            TranslationDirection.ChineseToEnglish,
            NAudioCaptureService.SystemAudioDeviceId,
            null,
            DisplayMode.Overlay,
            384,
            30,
            150,
            "#FFD966"));

        var viewModel = new OperatorViewModel(coordinator, settings, audio, new MonitorService());

        viewModel.TopTranslationAreaHeight.Should().Be(384);
        viewModel.TopTranslationFontSize.Should().Be(30);
        viewModel.TopTranslationTopOffset.Should().Be(150);
        viewModel.SelectedTopTranslationColorOption.HexColor.Should().Be("#FFD966");
        viewModel.SelectedRecognitionSubtitleColorOption.HexColor.Should().Be(AppSettings.DefaultRecognitionSubtitleColor);
    }

    [Fact]
    public void PersistsAuthenticationUsernameAndLayoutButNotPassword()
    {
        var previousUsername = Environment.GetEnvironmentVariable("VOXBRIDGE_AUTH_USERNAME");
        var previousPassword = Environment.GetEnvironmentVariable("VOXBRIDGE_AUTH_PASSWORD");
        try
        {
            Environment.SetEnvironmentVariable("VOXBRIDGE_AUTH_USERNAME", null);
            Environment.SetEnvironmentVariable("VOXBRIDGE_AUTH_PASSWORD", null);

            var audio = new FakeAudioCaptureService();
            var client = new FakeVoxBridgeClient();
            var coordinator = new SubtitleSessionCoordinator(
                client,
                audio,
                new SubtitleStateStore(TranslationDirection.ChineseToEnglish));
            var dir = Directory.CreateTempSubdirectory();
            var path = Path.Combine(dir.FullName, "settings.json");
            var settings = new SettingsStore(path);
            settings.Save(new AppSettings(
                AppSettings.PublicBackendUrl,
                TranslationDirection.EnglishToChinese,
                NAudioCaptureService.SystemAudioDeviceId,
                null,
                DisplayMode.Overlay,
                AppSettings.DefaultTopTranslationAreaHeight,
                AppSettings.DefaultTopTranslationFontSize,
                AppSettings.DefaultTopTranslationTopOffset,
                AppSettings.DefaultTopTranslationColor,
                "operator",
                "legacy-synthetic-secret",
                144,
                22,
                96,
                "#8FE8FF"));

            var viewModel = new OperatorViewModel(coordinator, settings, audio, new MonitorService());

            viewModel.AuthUsername.Should().Be("operator");
            viewModel.AuthPassword.Should().BeEmpty();
            viewModel.RecognitionSubtitleAreaHeight.Should().Be(144);
            viewModel.RecognitionSubtitleFontSize.Should().Be(22);
            viewModel.RecognitionSubtitleBottomOffset.Should().Be(96);
            viewModel.SelectedRecognitionSubtitleColorOption.HexColor.Should().Be("#8FE8FF");

            viewModel.AuthUsername = "admin";
            viewModel.AuthPassword = "runtime-synthetic-secret";
            viewModel.RecognitionSubtitleAreaHeight = 160;
            viewModel.RecognitionSubtitleFontSize = 24;
            viewModel.RecognitionSubtitleBottomOffset = 120;
            viewModel.SelectedRecognitionSubtitleColorOption = viewModel.SubtitleColorOptions.Single(
                option => option.HexColor == "#FFD966");

            var saved = settings.Load();
            saved.AuthUsername.Should().Be("admin");
            saved.AuthPassword.Should().BeEmpty();
            saved.RecognitionSubtitleAreaHeight.Should().Be(160);
            saved.RecognitionSubtitleFontSize.Should().Be(24);
            saved.RecognitionSubtitleBottomOffset.Should().Be(120);
            saved.RecognitionSubtitleColor.Should().Be("#FFD966");

            var json = File.ReadAllText(path);
            json.Should().NotContain("legacy-synthetic-secret");
            json.Should().NotContain("runtime-synthetic-secret");
            using var document = JsonDocument.Parse(json);
            document.RootElement.TryGetProperty(nameof(AppSettings.AuthPassword), out _).Should().BeFalse();
        }
        finally
        {
            Environment.SetEnvironmentVariable("VOXBRIDGE_AUTH_USERNAME", previousUsername);
            Environment.SetEnvironmentVariable("VOXBRIDGE_AUTH_PASSWORD", previousPassword);
        }
    }

    [Fact]
    public async Task StartPassesAuthCredentialsWhenPasswordIsProvided()
    {
        var audio = new FakeAudioCaptureService();
        var client = new FakeVoxBridgeClient();
        var coordinator = new SubtitleSessionCoordinator(
            client,
            audio,
            new SubtitleStateStore(TranslationDirection.EnglishToChinese));
        var dir = Directory.CreateTempSubdirectory();
        var settings = new SettingsStore(Path.Combine(dir.FullName, "settings.json"));
        var viewModel = new OperatorViewModel(coordinator, settings, audio, new MonitorService())
        {
            BackendUrl = "wss://example.test/ws",
            SelectedDirection = TranslationDirection.EnglishToChinese,
            AuthUsername = "operator",
            AuthPassword = "secret"
        };

        viewModel.StartCommand.Execute(null);
        await WaitUntilAsync(() => client.ConnectedAuthCredentials is not null);

        client.ConnectedAuthCredentials.Should().Be(new VoxBridgeAuthCredentials("operator", "secret"));
    }

    [Fact]
    public async Task EnvironmentPasswordIsUsedForSessionWithoutBeingPersisted()
    {
        var previousPassword = Environment.GetEnvironmentVariable("VOXBRIDGE_AUTH_PASSWORD");
        try
        {
            Environment.SetEnvironmentVariable("VOXBRIDGE_AUTH_PASSWORD", "environment-synthetic-secret");
            var audio = new FakeAudioCaptureService();
            var client = new FakeVoxBridgeClient();
            var coordinator = new SubtitleSessionCoordinator(
                client,
                audio,
                new SubtitleStateStore(TranslationDirection.EnglishToChinese));
            var dir = Directory.CreateTempSubdirectory();
            var path = Path.Combine(dir.FullName, "settings.json");
            var settings = new SettingsStore(path);
            var viewModel = new OperatorViewModel(coordinator, settings, audio, new MonitorService())
            {
                BackendUrl = "wss://example.test/ws",
                SelectedDirection = TranslationDirection.EnglishToChinese,
                AuthUsername = "operator"
            };

            viewModel.StartCommand.Execute(null);
            await WaitUntilAsync(() => client.ConnectedAuthCredentials is not null && File.Exists(path));

            viewModel.AuthPassword.Should().Be("environment-synthetic-secret");
            client.ConnectedAuthCredentials.Should().Be(
                new VoxBridgeAuthCredentials("operator", "environment-synthetic-secret"));
            var json = File.ReadAllText(path);
            json.Should().NotContain("environment-synthetic-secret");
            using var document = JsonDocument.Parse(json);
            document.RootElement.TryGetProperty(nameof(AppSettings.AuthPassword), out _).Should().BeFalse();
        }
        finally
        {
            Environment.SetEnvironmentVariable("VOXBRIDGE_AUTH_PASSWORD", previousPassword);
        }
    }

    [Fact]
    public async Task StartShowsErrorAndResetsRunningStateWhenAuthenticationFails()
    {
        var audio = new FakeAudioCaptureService();
        var client = new FakeVoxBridgeClient
        {
            ConnectException = new InvalidOperationException("VoxBridge authentication failed.")
        };
        var coordinator = new SubtitleSessionCoordinator(
            client,
            audio,
            new SubtitleStateStore(TranslationDirection.EnglishToChinese));
        var dir = Directory.CreateTempSubdirectory();
        var settings = new SettingsStore(Path.Combine(dir.FullName, "settings.json"));
        var viewModel = new OperatorViewModel(coordinator, settings, audio, new MonitorService())
        {
            BackendUrl = "wss://example.test/ws",
            SelectedDirection = TranslationDirection.EnglishToChinese,
            AuthUsername = "operator",
            AuthPassword = "wrong-password"
        };

        viewModel.StartCommand.Execute(null);
        await WaitUntilAsync(() => viewModel.Status.Contains("Authentication failed", StringComparison.OrdinalIgnoreCase));

        viewModel.Status.Should().Be("Authentication failed. Please check username/password.");
        viewModel.IsRunning.Should().BeFalse();
        viewModel.CanEditSessionSettings.Should().BeTrue();
    }

    [Fact]
    public async Task BackendStartRejectionCleansUpWithoutWaitingForFinal()
    {
        var audio = new FakeAudioCaptureService();
        var client = new FakeVoxBridgeClient
        {
            StartErrorMessage = "ASR context accepts at most 160 characters"
        };
        var coordinator = new SubtitleSessionCoordinator(
            client,
            audio,
            new SubtitleStateStore(TranslationDirection.EnglishToChinese));
        var dir = Directory.CreateTempSubdirectory();
        var settings = new SettingsStore(Path.Combine(dir.FullName, "settings.json"));
        var viewModel = new OperatorViewModel(coordinator, settings, audio, new MonitorService())
        {
            BackendUrl = "wss://example.test/ws",
            HotwordsText = "Elisha"
        };

        viewModel.StartCommand.Execute(null);
        await WaitUntilAsync(() => !viewModel.IsRunning && viewModel.Status.StartsWith("Start failed:"));

        client.FinishCount.Should().Be(0);
        viewModel.Status.Should().Contain("ASR context accepts at most 160 characters");
        viewModel.CanEditSessionSettings.Should().BeTrue();
    }

    [Fact]
    public void ChangingSubtitleLayoutSettingsPersistsThem()
    {
        var audio = new FakeAudioCaptureService();
        var coordinator = new SubtitleSessionCoordinator(
            new FakeVoxBridgeClient(),
            audio,
            new SubtitleStateStore(TranslationDirection.ChineseToEnglish));
        var dir = Directory.CreateTempSubdirectory();
        var path = Path.Combine(dir.FullName, "settings.json");
        var settings = new SettingsStore(path);
        var viewModel = new OperatorViewModel(coordinator, settings, audio, new MonitorService());

        viewModel.TopTranslationAreaHeight = 420;
        viewModel.TopTranslationFontSize = 28;
        viewModel.TopTranslationTopOffset = 160;
        viewModel.SelectedTopTranslationColorOption = viewModel.TopTranslationColorOptions.Single(option => option.HexColor == "#FFD966");
        viewModel.RecognitionSubtitleAreaHeight = 132;
        viewModel.RecognitionSubtitleFontSize = 21;
        viewModel.RecognitionSubtitleBottomOffset = 88;
        viewModel.SelectedRecognitionSubtitleColorOption = viewModel.SubtitleColorOptions.Single(option => option.HexColor == "#8FE8FF");

        var saved = settings.Load();
        saved.TopTranslationAreaHeight.Should().Be(420);
        saved.TopTranslationFontSize.Should().Be(28);
        saved.TopTranslationTopOffset.Should().Be(160);
        saved.TopTranslationColor.Should().Be("#FFD966");
        saved.RecognitionSubtitleAreaHeight.Should().Be(132);
        saved.RecognitionSubtitleFontSize.Should().Be(21);
        saved.RecognitionSubtitleBottomOffset.Should().Be(88);
        saved.RecognitionSubtitleColor.Should().Be("#8FE8FF");
    }

    [Fact]
    public void LoadsAndAutomaticallyPersistsRawHotwordInput()
    {
        var audio = new FakeAudioCaptureService();
        var coordinator = new SubtitleSessionCoordinator(
            new FakeVoxBridgeClient(),
            audio,
            new SubtitleStateStore(TranslationDirection.ChineseToEnglish));
        var dir = Directory.CreateTempSubdirectory();
        var path = Path.Combine(dir.FullName, "settings.json");
        var settings = new SettingsStore(path);
        settings.Save(AppSettings.Defaults with { AsrContextTermsText = "Elisha\r\nQwen3-ASR" });

        var viewModel = new OperatorViewModel(coordinator, settings, audio, new MonitorService());
        viewModel.HotwordsText.Should().Be("Elisha\r\nQwen3-ASR");

        viewModel.HotwordsText = "U.S.，Elisha";

        settings.Load().AsrContextTermsText.Should().Be("U.S.，Elisha");
    }

    [Fact]
    public async Task StartParsesAndPassesHotwordsInOperatorOrder()
    {
        var audio = new FakeAudioCaptureService();
        var client = new FakeVoxBridgeClient();
        var coordinator = new SubtitleSessionCoordinator(
            client,
            audio,
            new SubtitleStateStore(TranslationDirection.EnglishToChinese));
        var dir = Directory.CreateTempSubdirectory();
        var settings = new SettingsStore(Path.Combine(dir.FullName, "settings.json"));
        var viewModel = new OperatorViewModel(coordinator, settings, audio, new MonitorService())
        {
            BackendUrl = "wss://example.test/ws",
            HotwordsText = "Elisha, Qwen3-ASR elisha"
        };

        viewModel.StartCommand.Execute(null);
        await WaitUntilAsync(() => client.StartedContextTerms is not null);

        client.StartedContextTerms.Should().Equal("Elisha", "Qwen3-ASR");
    }

    [Fact]
    public async Task InvalidHotwordInputBlocksConnectionAndRemainsEditable()
    {
        var audio = new FakeAudioCaptureService();
        var client = new FakeVoxBridgeClient();
        var coordinator = new SubtitleSessionCoordinator(
            client,
            audio,
            new SubtitleStateStore(TranslationDirection.EnglishToChinese));
        var dir = Directory.CreateTempSubdirectory();
        var settings = new SettingsStore(Path.Combine(dir.FullName, "settings.json"));
        var viewModel = new OperatorViewModel(coordinator, settings, audio, new MonitorService())
        {
            BackendUrl = "wss://example.test/ws",
            HotwordsText = "not-a-term!"
        };

        viewModel.StartCommand.Execute(null);
        await WaitUntilAsync(() => viewModel.Status.Contains("punctuation", StringComparison.OrdinalIgnoreCase));

        client.ConnectCount.Should().Be(0);
        viewModel.IsRunning.Should().BeFalse();
        viewModel.CanEditSessionSettings.Should().BeTrue();
        viewModel.HotwordsText.Should().Be("not-a-term!");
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

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        var deadline = DateTimeOffset.UtcNow.AddSeconds(3);
        while (DateTimeOffset.UtcNow < deadline)
        {
            if (condition())
            {
                return;
            }

            await Task.Delay(25);
        }

        condition().Should().BeTrue();
    }

    private sealed class FakeVoxBridgeClient : IVoxBridgeClient
    {
        public event EventHandler<VoxBridgeEvent>? EventReceived;

        public event EventHandler<string>? StatusChanged
        {
            add { }
            remove { }
        }

        public bool IsConnected { get; private set; }

        public VoxBridgeAuthCredentials? ConnectedAuthCredentials { get; private set; }

        public int ConnectCount { get; private set; }

        public int FinishCount { get; private set; }

        public string[]? StartedContextTerms { get; private set; }

        public Exception? ConnectException { get; set; }

        public string? StartErrorMessage { get; set; }

        public Task ConnectAsync(Uri uri, VoxBridgeAuthCredentials? authCredentials, CancellationToken cancellationToken)
        {
            ConnectCount++;
            if (ConnectException is not null)
            {
                return Task.FromException(ConnectException);
            }

            ConnectedAuthCredentials = authCredentials;
            IsConnected = true;
            return Task.CompletedTask;
        }

        public Task StartAsync(
            TranslationDirection direction,
            IReadOnlyList<string> asrContextTerms,
            CancellationToken cancellationToken)
        {
            StartedContextTerms = asrContextTerms.ToArray();
            if (!string.IsNullOrWhiteSpace(StartErrorMessage))
            {
                EventReceived?.Invoke(this, new VoxBridgeEvent
                {
                    Type = VoxBridgeEventType.Error,
                    RawType = "error",
                    Message = StartErrorMessage
                });
            }

            return Task.CompletedTask;
        }

        public Task SetTranslationDirectionAsync(TranslationDirection direction, CancellationToken cancellationToken) => Task.CompletedTask;

        public Task SendAudioFrameAsync(byte[] pcm16Frame, CancellationToken cancellationToken) => Task.CompletedTask;

        public Task FinishAsync(CancellationToken cancellationToken)
        {
            FinishCount++;
            return Task.CompletedTask;
        }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
