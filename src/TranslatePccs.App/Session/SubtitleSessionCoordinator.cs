using TranslatePccs.App.Audio;
using TranslatePccs.App.Core;
using TranslatePccs.App.Protocol;

namespace TranslatePccs.App.Session;

public sealed class SubtitleSessionCoordinator
{
    private readonly IVoxBridgeClient _client;
    private readonly IAudioCaptureService _audio;
    private readonly SubtitleStateStore _store;
    private CancellationTokenSource? _sessionCts;

    public SubtitleSessionCoordinator(IVoxBridgeClient client, IAudioCaptureService audio, SubtitleStateStore store)
    {
        _client = client;
        _audio = audio;
        _store = store;
        _client.EventReceived += OnEventReceived;
        _audio.PcmFrameReady += OnPcmFrameReady;
    }

    public event EventHandler<SubtitleDisplayModel>? SubtitleChanged;
    public event EventHandler<string>? StatusChanged;

    public async Task StartAsync(Uri backendUri, TranslationDirection direction, AudioDeviceInfo device, CancellationToken cancellationToken)
    {
        _sessionCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        _store.ResetDirection(direction);
        await _client.ConnectAsync(backendUri, _sessionCts.Token);
        await _client.StartAsync(direction, _sessionCts.Token);
        await _audio.StartAsync(device, _sessionCts.Token);
        StatusChanged?.Invoke(this, "Running");
    }

    public async Task StopAsync()
    {
        _sessionCts?.Cancel();
        await _audio.StopAsync();
        if (_client.IsConnected)
        {
            await _client.FinishAsync(CancellationToken.None);
        }

        StatusChanged?.Invoke(this, "Stopped");
    }

    private void OnEventReceived(object? sender, VoxBridgeEvent evt)
    {
        var display = _store.Apply(evt);
        SubtitleChanged?.Invoke(this, display);
        if (evt.Type == VoxBridgeEventType.Error && !string.IsNullOrWhiteSpace(evt.Message))
        {
            StatusChanged?.Invoke(this, evt.Message);
        }
    }

    private async void OnPcmFrameReady(object? sender, byte[] frame)
    {
        if (!_client.IsConnected)
        {
            return;
        }

        try
        {
            await _client.SendAudioFrameAsync(frame, _sessionCts?.Token ?? CancellationToken.None);
        }
        catch (OperationCanceledException)
        {
        }
    }
}
