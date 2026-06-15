using FluentAssertions;
using TranslatePccs.App.Audio;
using TranslatePccs.App.Core;
using TranslatePccs.App.Protocol;
using TranslatePccs.App.Session;

namespace TranslatePccs.Tests;

public sealed class SessionCoordinatorTests
{
    [Fact]
    public async Task StartConnectsBackendStartsDirectionAndAudio()
    {
        var client = new FakeVoxBridgeClient();
        var audio = new FakeAudioCaptureService();
        var store = new SubtitleStateStore(TranslationDirection.EnglishToChinese);
        var coordinator = new SubtitleSessionCoordinator(client, audio, store);
        var device = new AudioDeviceInfo("line", "USB Line In", false);

        await coordinator.StartAsync(new Uri("ws://127.0.0.1:8024/ws"), TranslationDirection.EnglishToChinese, device, CancellationToken.None);

        client.ConnectedUri.Should().Be("ws://127.0.0.1:8024/ws");
        client.StartedDirection.Should().Be(TranslationDirection.EnglishToChinese);
        audio.StartedDevice.Should().Be(device);
    }

    [Fact]
    public async Task StartResetsSubtitleStateToSelectedDirection()
    {
        var client = new FakeVoxBridgeClient();
        var audio = new FakeAudioCaptureService();
        var store = new SubtitleStateStore(TranslationDirection.ChineseToEnglish);
        var coordinator = new SubtitleSessionCoordinator(client, audio, store);

        await coordinator.StartAsync(
            new Uri("ws://127.0.0.1:8024/ws"),
            TranslationDirection.EnglishToChinese,
            new AudioDeviceInfo("line", "USB Line In", false),
            CancellationToken.None);

        store.Current.TargetLanguage.Should().Be("Chinese");
        store.Current.SourceLanguage.Should().Be("English");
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
        public string? ConnectedUri { get; private set; }
        public TranslationDirection? StartedDirection { get; private set; }

        public Task ConnectAsync(Uri uri, CancellationToken cancellationToken)
        {
            ConnectedUri = uri.ToString();
            IsConnected = true;
            return Task.CompletedTask;
        }

        public Task StartAsync(TranslationDirection direction, CancellationToken cancellationToken)
        {
            StartedDirection = direction;
            return Task.CompletedTask;
        }

        public Task SendAudioFrameAsync(byte[] pcm16Frame, CancellationToken cancellationToken) => Task.CompletedTask;

        public Task FinishAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;

        public void Raise(VoxBridgeEvent evt) => EventReceived?.Invoke(this, evt);
    }

    private sealed class FakeAudioCaptureService : IAudioCaptureService
    {
        public event EventHandler<byte[]>? PcmFrameReady;
        public AudioDeviceInfo? StartedDevice { get; private set; }
        public IReadOnlyList<AudioDeviceInfo> EnumerateInputDevices() => [];

        public Task StartAsync(AudioDeviceInfo device, CancellationToken cancellationToken)
        {
            StartedDevice = device;
            return Task.CompletedTask;
        }

        public Task StopAsync() => Task.CompletedTask;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;

        public void Raise(byte[] frame) => PcmFrameReady?.Invoke(this, frame);
    }
}
