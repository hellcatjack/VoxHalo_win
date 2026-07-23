using System.Threading.Channels;
using TranslatePccs.App.Audio;
using TranslatePccs.App.Core;
using TranslatePccs.App.Diagnostics;
using TranslatePccs.App.Protocol;

namespace TranslatePccs.App.Session;

public sealed class SubtitleSessionCoordinator
{
    private const int MaxPendingAudioFrames = 8;
    private static readonly TimeSpan StopFinalTimeout = TimeSpan.FromSeconds(120);
    private static readonly TimeSpan AudioDrainTimeout = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan AudioIdleReconnectThreshold = TimeSpan.FromMinutes(8);

    private readonly IVoxBridgeClient _client;
    private readonly IAudioCaptureService _audio;
    private readonly SubtitleStateStore _store;
    private readonly DiagnosticsLogger? _diagnostics;
    private readonly TimeProvider _timeProvider;
    private readonly SemaphoreSlim _reconnectGate = new(1, 1);
    private readonly SemaphoreSlim _stopGate = new(1, 1);
    private readonly object _backendStateGate = new();
    private CancellationTokenSource? _sessionCts;
    private CancellationTokenSource? _audioSenderCts;
    private Channel<byte[]>? _audioFrames;
    private Task? _audioSenderTask;
    private TaskCompletionSource? _finalEvent;
    private Uri? _backendUri;
    private VoxBridgeAuthCredentials? _authCredentials;
    private IReadOnlyList<string> _asrContextTerms = Array.Empty<string>();
    private TranslationDirection _direction;
    private bool _isRunning;
    private bool _isStopping;
    private bool _backendSessionFaulted;
    private string? _backendSessionErrorMessage;
    private string _runningStatus = "Running";
    private long _audioFramesSent;
    private long _audioFramesDropped;
    private DateTimeOffset? _lastAudioFrameAt;

    public SubtitleSessionCoordinator(
        IVoxBridgeClient client,
        IAudioCaptureService audio,
        SubtitleStateStore store,
        DiagnosticsLogger? diagnostics = null,
        TimeProvider? timeProvider = null)
    {
        _client = client;
        _audio = audio;
        _store = store;
        _diagnostics = diagnostics;
        _timeProvider = timeProvider ?? TimeProvider.System;
        _client.EventReceived += OnEventReceived;
        _client.StatusChanged += OnClientStatusChanged;
        _audio.PcmFrameReady += OnPcmFrameReady;
    }

    public event EventHandler<SubtitleDisplayModel>? SubtitleChanged;
    public event EventHandler<string>? StatusChanged;

    public Task StartAsync(Uri backendUri, TranslationDirection direction, AudioDeviceInfo device, CancellationToken cancellationToken) =>
        StartAsync(backendUri, direction, device, null, [], cancellationToken);

    public Task StartAsync(
        Uri backendUri,
        TranslationDirection direction,
        AudioDeviceInfo device,
        IReadOnlyList<string> asrContextTerms,
        CancellationToken cancellationToken) =>
        StartAsync(backendUri, direction, device, null, asrContextTerms, cancellationToken);

    public Task StartAsync(
        Uri backendUri,
        TranslationDirection direction,
        AudioDeviceInfo device,
        VoxBridgeAuthCredentials? authCredentials,
        CancellationToken cancellationToken) =>
        StartAsync(backendUri, direction, device, authCredentials, [], cancellationToken);

    public async Task StartAsync(
        Uri backendUri,
        TranslationDirection direction,
        AudioDeviceInfo device,
        VoxBridgeAuthCredentials? authCredentials,
        IReadOnlyList<string> asrContextTerms,
        CancellationToken cancellationToken)
    {
        _sessionCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        _backendUri = backendUri;
        _authCredentials = authCredentials;
        _asrContextTerms = asrContextTerms.ToArray();
        _direction = direction;
        _isRunning = true;
        _isStopping = false;
        ResetBackendSessionFault();
        _runningStatus = "Running";
        _audioFramesSent = 0;
        _audioFramesDropped = 0;
        _lastAudioFrameAt = null;
        _diagnostics?.Event("session_start", new Dictionary<string, string?>
        {
            ["backend_host"] = backendUri.Host,
            ["backend_port"] = backendUri.Port.ToString(),
            ["direction"] = direction.ToString(),
            ["auth_enabled"] = (authCredentials?.HasPassword == true).ToString(),
            ["auth_username"] = authCredentials?.Username,
            ["hotword_count"] = _asrContextTerms.Count.ToString(),
            ["hotword_chars"] = AsrContextTermsParser.CountJoinedCharacters(_asrContextTerms).ToString(),
            ["audio_device_id"] = device.Id,
            ["audio_device_name"] = device.Name
        });
        _store.ResetDirection(direction);
        await _client.ConnectAsync(backendUri, authCredentials, _sessionCts.Token);
        await _client.StartAsync(direction, _asrContextTerms, _sessionCts.Token);
        ThrowIfBackendSessionFaulted();
        StartAudioSender(_sessionCts.Token);
        try
        {
            await _audio.StartAsync(device, _sessionCts.Token);
            PublishRunningStatusOrThrow();
        }
        catch
        {
            await _audio.StopAsync();
            await StopAudioSenderAsync(drainPendingFrames: false);
            throw;
        }
    }

    public async Task StopAsync()
    {
        await _stopGate.WaitAsync();
        TaskCompletionSource? finalEvent = null;
        try
        {
            if (!_isRunning && !_isStopping)
            {
                return;
            }

            _isStopping = true;
            _isRunning = false;
            await _audio.StopAsync();
            await StopAudioSenderAsync(drainPendingFrames: true);
            if (_client.IsConnected && !IsBackendSessionFaulted())
            {
                StatusChanged?.Invoke(this, "Finishing");
                finalEvent = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                _finalEvent = finalEvent;
                await _client.FinishAsync(CancellationToken.None);
                var completed = await Task.WhenAny(finalEvent.Task, Task.Delay(StopFinalTimeout));
                if (completed != finalEvent.Task)
                {
                    StatusChanged?.Invoke(this, "Final wait timeout");
                }
            }

            _sessionCts?.Cancel();
            ResetBackendSessionFault();
            StatusChanged?.Invoke(this, "Stopped");
        }
        finally
        {
            if (ReferenceEquals(_finalEvent, finalEvent))
            {
                _finalEvent = null;
            }

            _isStopping = false;
            _stopGate.Release();
        }
    }

    private void OnEventReceived(object? sender, VoxBridgeEvent evt)
    {
        LogBackendEvent(evt);
        var display = _store.Apply(evt);
        SubtitleChanged?.Invoke(this, display);
        if (evt.Type == VoxBridgeEventType.Error)
        {
            lock (_backendStateGate)
            {
                if (_isRunning && !_isStopping)
                {
                    _backendSessionFaulted = true;
                    _backendSessionErrorMessage = string.IsNullOrWhiteSpace(evt.Message)
                        ? "Backend rejected the session start."
                        : evt.Message;
                }

                if (!string.IsNullOrWhiteSpace(evt.Message))
                {
                    StatusChanged?.Invoke(this, evt.Message);
                }
            }
        }

        if (evt.Type == VoxBridgeEventType.Started)
        {
            _runningStatus = FormatRunningStatus(evt);
            StatusChanged?.Invoke(this, _runningStatus);
        }

        if (evt.Type is VoxBridgeEventType.Final or VoxBridgeEventType.Error)
        {
            _finalEvent?.TrySetResult();
        }
    }

    private void OnClientStatusChanged(object? sender, string status)
    {
        lock (_backendStateGate)
        {
            if (_isRunning && !_isStopping && IsRecoverableConnectionFault(status))
            {
                _backendSessionFaulted = true;
                _backendSessionErrorMessage = status;
            }

            StatusChanged?.Invoke(this, status);
        }
    }

    private void OnPcmFrameReady(object? sender, byte[] frame)
    {
        if (!_isRunning || _sessionCts?.IsCancellationRequested == true)
        {
            return;
        }

        MarkBackendFaultedAfterLongAudioGap();
        var audioFrames = Volatile.Read(ref _audioFrames);
        if (audioFrames is null || audioFrames.Writer.TryWrite(frame))
        {
            return;
        }

        if (!_isRunning)
        {
            return;
        }

        var droppedFrames = 0;
        if (audioFrames.Reader.TryRead(out _))
        {
            droppedFrames++;
        }

        if (!audioFrames.Writer.TryWrite(frame))
        {
            droppedFrames++;
        }

        if (droppedFrames > 0)
        {
            RecordDroppedAudioFrames(droppedFrames);
        }
    }

    private void StartAudioSender(CancellationToken sessionCancellationToken)
    {
        var audioFrames = Channel.CreateBounded<byte[]>(new BoundedChannelOptions(MaxPendingAudioFrames)
        {
            FullMode = BoundedChannelFullMode.Wait,
            SingleReader = false,
            SingleWriter = false,
            AllowSynchronousContinuations = false
        });
        var senderCts = CancellationTokenSource.CreateLinkedTokenSource(sessionCancellationToken);
        _audioFrames = audioFrames;
        _audioSenderCts = senderCts;
        _audioSenderTask = Task.Run(
            () => SendQueuedAudioAsync(audioFrames.Reader, senderCts.Token),
            CancellationToken.None);
    }

    private async Task StopAudioSenderAsync(bool drainPendingFrames)
    {
        var audioFrames = Interlocked.Exchange(ref _audioFrames, null);
        var senderTask = _audioSenderTask;
        var senderCts = _audioSenderCts;
        _audioSenderTask = null;
        _audioSenderCts = null;

        if (audioFrames is null || senderTask is null || senderCts is null)
        {
            senderCts?.Dispose();
            return;
        }

        audioFrames.Writer.TryComplete();
        if (!drainPendingFrames)
        {
            senderCts.Cancel();
        }
        else if (await Task.WhenAny(senderTask, Task.Delay(AudioDrainTimeout)) != senderTask)
        {
            senderCts.Cancel();
            _diagnostics?.Event("audio_drain_timeout", new Dictionary<string, string?>
            {
                ["timeout_ms"] = AudioDrainTimeout.TotalMilliseconds.ToString("0")
            });
        }

        try
        {
            await senderTask;
        }
        catch (OperationCanceledException)
        {
        }
        finally
        {
            senderCts.Dispose();
        }
    }

    private async Task SendQueuedAudioAsync(ChannelReader<byte[]> audioFrames, CancellationToken cancellationToken)
    {
        try
        {
            await foreach (var frame in audioFrames.ReadAllAsync(cancellationToken))
            {
                try
                {
                    await EnsureBackendSessionAsync(cancellationToken);
                    await SendAudioFrameWithReconnectAsync(frame, cancellationToken);
                    var count = Interlocked.Increment(ref _audioFramesSent);
                    if (count <= 3 || count % 50 == 0)
                    {
                        _diagnostics?.Event("audio_frame_sent", new Dictionary<string, string?>
                        {
                            ["frame_count"] = count.ToString(),
                            ["frame_bytes"] = frame.Length.ToString()
                        });
                    }
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    return;
                }
                catch (Exception ex)
                {
                    _backendSessionFaulted = true;
                    StatusChanged?.Invoke(this, $"Audio send error: {ex.Message}");
                }
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
    }

    private void RecordDroppedAudioFrames(int droppedFrames)
    {
        var count = Interlocked.Add(ref _audioFramesDropped, droppedFrames);
        if (count == droppedFrames || count % 50 < droppedFrames)
        {
            _diagnostics?.Event("audio_backlog_trimmed", new Dictionary<string, string?>
            {
                ["dropped_frame_count"] = count.ToString(),
                ["pending_frame_limit"] = MaxPendingAudioFrames.ToString()
            });
        }
    }

    private void MarkBackendFaultedAfterLongAudioGap()
    {
        var now = _timeProvider.GetUtcNow();
        if (_lastAudioFrameAt is { } lastAudioFrameAt &&
            now - lastAudioFrameAt >= AudioIdleReconnectThreshold)
        {
            _backendSessionFaulted = true;
            StatusChanged?.Invoke(this, "Audio idle reconnect");
        }

        _lastAudioFrameAt = now;
    }

    private async Task SendAudioFrameWithReconnectAsync(byte[] frame, CancellationToken cancellationToken)
    {
        try
        {
            await _client.SendAudioFrameAsync(frame, cancellationToken);
        }
        catch when (!cancellationToken.IsCancellationRequested)
        {
            _backendSessionFaulted = true;
            await EnsureBackendSessionAsync(cancellationToken);
            await _client.SendAudioFrameAsync(frame, cancellationToken);
        }
    }

    private async Task EnsureBackendSessionAsync(CancellationToken cancellationToken)
    {
        if (_client.IsConnected && !_backendSessionFaulted)
        {
            return;
        }

        await _reconnectGate.WaitAsync(cancellationToken);
        try
        {
            if (_client.IsConnected && !_backendSessionFaulted)
            {
                return;
            }

            if (_backendUri is null)
            {
                return;
            }

            StatusChanged?.Invoke(this, "Reconnecting");
            _runningStatus = "Running";
            ResetBackendSessionFault();
            await _client.ConnectAsync(_backendUri, _authCredentials, cancellationToken);
            await _client.StartAsync(_direction, _asrContextTerms, cancellationToken);
            PublishRunningStatusOrThrow();
        }
        finally
        {
            _reconnectGate.Release();
        }
    }

    private void LogBackendEvent(VoxBridgeEvent evt)
    {
        if (_diagnostics?.IsEnabled != true)
        {
            return;
        }

        _diagnostics.Event("backend_event", new Dictionary<string, string?>
        {
            ["type"] = evt.RawType,
            ["mapped_type"] = evt.Type.ToString(),
            ["sentence_id"] = evt.SentenceId,
            ["seq"] = evt.Seq?.ToString(),
            ["text_length"] = LengthOf(evt.Text),
            ["state_text_length"] = LengthOf(evt.StateText),
            ["delta_text_length"] = LengthOf(evt.DeltaText),
            ["text_reset"] = evt.TextReset?.ToString(),
            ["tentative_text_length"] = LengthOf(evt.TentativeText),
            ["committed_text_length"] = LengthOf(evt.CommittedText),
            ["translation_length"] = LengthOf(evt.Translation),
            ["is_stable"] = evt.IsStable?.ToString(),
            ["slice_commit"] = evt.SliceCommit?.ToString(),
            ["asr_context_active"] = evt.AsrContextActive?.ToString(),
            ["asr_context_term_count"] = evt.AsrContextTermCount?.ToString(),
            ["asr_context_chars"] = evt.AsrContextChars?.ToString(),
            ["stability_is_stable"] = evt.Stability?.IsStable?.ToString(),
            ["stability_phase"] = evt.Stability?.Phase,
            ["stability_reason"] = evt.Stability?.Reason,
            ["stability_sentence_id"] = evt.Stability?.SentenceId,
            ["stability_segment_id"] = evt.Stability?.SegmentId?.ToString(),
            ["stability_seq"] = evt.Stability?.Seq?.ToString(),
            ["stability_committed_count"] = evt.Stability?.CommittedCount?.ToString(),
            ["stability_tentative_chars"] = evt.Stability?.TentativeChars?.ToString(),
            ["stability_unstable_chars"] = evt.Stability?.UnstableChars?.ToString(),
            ["text"] = evt.Text,
            ["state_text"] = evt.StateText,
            ["delta_text"] = evt.DeltaText,
            ["tentative_text"] = evt.TentativeText,
            ["committed_text"] = evt.CommittedText,
            ["translation"] = evt.Translation,
            ["message_length"] = LengthOf(evt.Message)
        });
    }

    private static string LengthOf(string? value) =>
        (value ?? "").Trim().Length.ToString();

    private static bool IsRecoverableConnectionFault(string status) =>
        status.Equals("Disconnected", StringComparison.OrdinalIgnoreCase) ||
        status.StartsWith("Receive error:", StringComparison.OrdinalIgnoreCase);

    private string FormatRunningStatus(VoxBridgeEvent evt)
    {
        if (_asrContextTerms.Count == 0)
        {
            return "Running";
        }

        if (evt.AsrContextActive is null && evt.AsrContextTermCount is null)
        {
            return "Running · Hotwords not confirmed";
        }

        var activeCount = evt.AsrContextTermCount
            ?? (evt.AsrContextActive == true ? _asrContextTerms.Count : 0);
        return $"Running · Hotwords: {activeCount}";
    }

    private void ThrowIfBackendSessionFaulted()
    {
        lock (_backendStateGate)
        {
            ThrowIfBackendSessionFaultedUnsafe();
        }
    }

    private void PublishRunningStatusOrThrow()
    {
        lock (_backendStateGate)
        {
            ThrowIfBackendSessionFaultedUnsafe();
            StatusChanged?.Invoke(this, _runningStatus);
        }
    }

    private void ThrowIfBackendSessionFaultedUnsafe()
    {
        if (_backendSessionFaulted)
        {
            throw new InvalidOperationException(
                _backendSessionErrorMessage ?? "Backend rejected the session start.");
        }
    }

    private bool IsBackendSessionFaulted()
    {
        lock (_backendStateGate)
        {
            return _backendSessionFaulted;
        }
    }

    private void ResetBackendSessionFault()
    {
        lock (_backendStateGate)
        {
            _backendSessionFaulted = false;
            _backendSessionErrorMessage = null;
        }
    }
}
