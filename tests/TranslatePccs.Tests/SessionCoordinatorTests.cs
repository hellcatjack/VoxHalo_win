using FluentAssertions;
using TranslatePccs.App.Audio;
using TranslatePccs.App.Core;
using TranslatePccs.App.Diagnostics;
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
    public async Task StartAndReconnectUseTheSameImmutableHotwordSnapshot()
    {
        var client = new FakeVoxBridgeClient();
        var audio = new FakeAudioCaptureService();
        var coordinator = new SubtitleSessionCoordinator(
            client,
            audio,
            new SubtitleStateStore(TranslationDirection.EnglishToChinese));
        var requestedTerms = new List<string> { "Elisha", "Qwen3-ASR" };

        await coordinator.StartAsync(
            new Uri("wss://example.test/ws"),
            TranslationDirection.EnglishToChinese,
            new AudioDeviceInfo("loopback", "System Audio", true),
            requestedTerms,
            CancellationToken.None);
        requestedTerms[0] = "mutated-after-start";
        client.Raise(new VoxBridgeEvent
        {
            Type = VoxBridgeEventType.Error,
            RawType = "error",
            Message = "idle timeout"
        });
        client.Disconnect();

        await audio.RaiseAsync([1, 2, 3, 4]);

        client.StartedContextSnapshots.Should().HaveCount(2);
        client.StartedContextSnapshots[0].Should().Equal("Elisha", "Qwen3-ASR");
        client.StartedContextSnapshots[1].Should().Equal("Elisha", "Qwen3-ASR");
    }

    [Fact]
    public async Task SessionDiagnosticsLogHotwordShapeWithoutContents()
    {
        var dir = Directory.CreateTempSubdirectory();
        var logger = new DiagnosticsLogger(Path.Combine(dir.FullName, "client.log"));
        var coordinator = new SubtitleSessionCoordinator(
            new FakeVoxBridgeClient(),
            new FakeAudioCaptureService(),
            new SubtitleStateStore(TranslationDirection.EnglishToChinese),
            logger);

        await coordinator.StartAsync(
            new Uri("wss://example.test/ws"),
            TranslationDirection.EnglishToChinese,
            new AudioDeviceInfo("loopback", "System Audio", true),
            ["private-hotword", "𠮷"],
            CancellationToken.None);

        var log = File.ReadAllText(Path.Combine(dir.FullName, "client.log"));
        log.Should().Contain("hotword_count");
        log.Should().Contain("hotword_chars");
        log.Should().Contain("\"hotword_chars\":\"17\"");
        log.Should().NotContain("private-hotword");
        log.Should().NotContain("𠮷");
    }

    [Fact]
    public async Task StartedAcknowledgementReportsActiveHotwordCountWithoutBeingOverwritten()
    {
        var client = new FakeVoxBridgeClient();
        client.OnStart = () => client.Raise(new VoxBridgeEvent
        {
            Type = VoxBridgeEventType.Started,
            RawType = "started",
            AsrContextActive = true,
            AsrContextTermCount = 2,
            AsrContextChars = 17
        });
        var coordinator = new SubtitleSessionCoordinator(
            client,
            new FakeAudioCaptureService(),
            new SubtitleStateStore(TranslationDirection.EnglishToChinese));
        var statuses = new List<string>();
        coordinator.StatusChanged += (_, status) => statuses.Add(status);

        await coordinator.StartAsync(
            new Uri("wss://example.test/ws"),
            TranslationDirection.EnglishToChinese,
            new AudioDeviceInfo("loopback", "System Audio", true),
            ["Elisha", "Qwen3-ASR"],
            CancellationToken.None);

        statuses.Last().Should().Be("Running · Hotwords: 2");
    }

    [Fact]
    public async Task LegacyStartedAcknowledgementReportsUnconfirmedRequestedHotwords()
    {
        var client = new FakeVoxBridgeClient();
        var coordinator = new SubtitleSessionCoordinator(
            client,
            new FakeAudioCaptureService(),
            new SubtitleStateStore(TranslationDirection.EnglishToChinese));
        var statuses = new List<string>();
        coordinator.StatusChanged += (_, status) => statuses.Add(status);

        await coordinator.StartAsync(
            new Uri("wss://example.test/ws"),
            TranslationDirection.EnglishToChinese,
            new AudioDeviceInfo("loopback", "System Audio", true),
            ["Elisha"],
            CancellationToken.None);
        client.Raise(new VoxBridgeEvent { Type = VoxBridgeEventType.Started, RawType = "started" });

        statuses.Last().Should().Be("Running · Hotwords not confirmed");
    }

    [Fact]
    public async Task LegacyStartedAcknowledgementKeepsPlainRunningForEmptyHotwords()
    {
        var client = new FakeVoxBridgeClient();
        var coordinator = new SubtitleSessionCoordinator(
            client,
            new FakeAudioCaptureService(),
            new SubtitleStateStore(TranslationDirection.EnglishToChinese));
        var statuses = new List<string>();
        coordinator.StatusChanged += (_, status) => statuses.Add(status);

        await coordinator.StartAsync(
            new Uri("wss://example.test/ws"),
            TranslationDirection.EnglishToChinese,
            new AudioDeviceInfo("loopback", "System Audio", true),
            [],
            CancellationToken.None);
        client.Raise(new VoxBridgeEvent { Type = VoxBridgeEventType.Started, RawType = "started" });

        statuses.Last().Should().Be("Running");
    }

    [Fact]
    public async Task BackendStartRejectionDoesNotStartAudioOrGetOverwrittenByRunning()
    {
        var client = new FakeVoxBridgeClient();
        var rejection = "ASR context accepts at most 160 characters";
        client.OnStart = () => client.Raise(new VoxBridgeEvent
        {
            Type = VoxBridgeEventType.Error,
            RawType = "error",
            Message = rejection
        });
        var audio = new FakeAudioCaptureService();
        var coordinator = new SubtitleSessionCoordinator(
            client,
            audio,
            new SubtitleStateStore(TranslationDirection.EnglishToChinese));
        var statuses = new List<string>();
        coordinator.StatusChanged += (_, status) => statuses.Add(status);

        var act = async () => await coordinator.StartAsync(
            new Uri("wss://example.test/ws"),
            TranslationDirection.EnglishToChinese,
            new AudioDeviceInfo("loopback", "System Audio", true),
            ["Elisha"],
            CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>().WithMessage($"*{rejection}*");
        audio.StartedDevice.Should().BeNull();
        statuses.Last().Should().Be(rejection);
    }

    [Fact]
    public async Task BackendRejectionDuringAudioStartupStopsAudioAndRemainsTheFinalStatus()
    {
        var client = new FakeVoxBridgeClient();
        var audioStartEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseAudioStart = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var audio = new FakeAudioCaptureService
        {
            OnStartAsync = async () =>
            {
                audioStartEntered.SetResult();
                await releaseAudioStart.Task;
            }
        };
        var coordinator = new SubtitleSessionCoordinator(
            client,
            audio,
            new SubtitleStateStore(TranslationDirection.EnglishToChinese));
        var statuses = new List<string>();
        coordinator.StatusChanged += (_, status) => statuses.Add(status);
        var rejection = "ASR context rejected during startup";

        var startTask = coordinator.StartAsync(
            new Uri("wss://example.test/ws"),
            TranslationDirection.EnglishToChinese,
            new AudioDeviceInfo("loopback", "System Audio", true),
            ["Elisha"],
            CancellationToken.None);
        await audioStartEntered.Task.WaitAsync(TimeSpan.FromSeconds(2));
        client.Raise(new VoxBridgeEvent
        {
            Type = VoxBridgeEventType.Error,
            RawType = "error",
            Message = rejection
        });
        releaseAudioStart.SetResult();

        var act = async () => await startTask;
        await act.Should().ThrowAsync<InvalidOperationException>().WithMessage($"*{rejection}*");
        audio.StopCount.Should().Be(1);
        statuses.Last().Should().Be(rejection);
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

    [Fact]
    public void BackendEventsAreLoggedByShapeWithoutTranscriptText()
    {
        var dir = Directory.CreateTempSubdirectory();
        var logger = new DiagnosticsLogger(Path.Combine(dir.FullName, "client.log"));
        var client = new FakeVoxBridgeClient();
        var translationText = "This exact translated sentence must not be written.";
        var coordinator = new SubtitleSessionCoordinator(
            client,
            new FakeAudioCaptureService(),
            new SubtitleStateStore(TranslationDirection.EnglishToChinese),
            logger);

        client.Raise(new VoxBridgeEvent
        {
            Type = VoxBridgeEventType.SentenceTranslation,
            RawType = "sentence_translation",
            SentenceId = "s1",
            Translation = translationText,
            Seq = 12,
            IsStable = true,
            SliceCommit = false,
            Stability = new VoxBridgeStability
            {
                IsStable = true,
                Phase = "solidified",
                Reason = "sentence_committed",
                SentenceId = "s1",
                SegmentId = 4,
                Seq = 12,
                CommittedCount = 3,
                TentativeChars = 0,
                UnstableChars = 0
            }
        });

        var log = File.ReadAllText(Path.Combine(dir.FullName, "client.log"));
        log.Should().Contain("backend_event");
        log.Should().Contain("sentence_translation");
        log.Should().Contain("translation_length");
        log.Should().Contain(translationText.Length.ToString());
        log.Should().Contain("is_stable");
        log.Should().Contain("slice_commit");
        log.Should().Contain("stability_phase");
        log.Should().Contain("solidified");
        log.Should().Contain("stability_committed_count");
        log.Should().NotContain(translationText);
    }

    [Fact]
    public void BackendEventsCanLogTranscriptFieldsForExplicitDiagnosticRuns()
    {
        var dir = Directory.CreateTempSubdirectory();
        var logger = new DiagnosticsLogger(Path.Combine(dir.FullName, "client.log"), includeTranscriptText: true);
        var client = new FakeVoxBridgeClient();
        var sourceText = "Elijah said, please stay here.";
        var translationText = "以利亚说，请留在这里。";
        var coordinator = new SubtitleSessionCoordinator(
            client,
            new FakeAudioCaptureService(),
            new SubtitleStateStore(TranslationDirection.EnglishToChinese),
            logger);

        client.Raise(new VoxBridgeEvent
        {
            Type = VoxBridgeEventType.SentenceTranslation,
            RawType = "sentence_translation",
            SentenceId = "s1",
            Text = sourceText,
            Translation = translationText,
            Seq = 12
        });

        var log = File.ReadAllText(Path.Combine(dir.FullName, "client.log"));
        log.Should().Contain(sourceText);
        log.Should().Contain(translationText);
    }

    [Fact]
    public void BackendErrorMessagesAreLoggedByLengthWithoutPotentialHotwordContents()
    {
        var dir = Directory.CreateTempSubdirectory();
        var logger = new DiagnosticsLogger(
            Path.Combine(dir.FullName, "client.log"),
            includeTranscriptText: true);
        var client = new FakeVoxBridgeClient();
        var coordinator = new SubtitleSessionCoordinator(
            client,
            new FakeAudioCaptureService(),
            new SubtitleStateStore(TranslationDirection.EnglishToChinese),
            logger);
        var message = "Context rejected for private-hotword";

        client.Raise(new VoxBridgeEvent
        {
            Type = VoxBridgeEventType.Error,
            RawType = "error",
            Message = message
        });

        var log = File.ReadAllText(Path.Combine(dir.FullName, "client.log"));
        log.Should().Contain("message_length");
        log.Should().Contain(message.Length.ToString());
        log.Should().NotContain(message);
        log.Should().NotContain("private-hotword");
    }

    [Fact]
    public void DisabledDiagnosticsDoesNotAllocateBackendEventLogShape()
    {
        var dir = Directory.CreateTempSubdirectory();
        var logger = new DiagnosticsLogger(Path.Combine(dir.FullName, "client.log"), isEnabled: false);
        var client = new FakeVoxBridgeClient();
        var coordinator = new SubtitleSessionCoordinator(
            client,
            new FakeAudioCaptureService(),
            new SubtitleStateStore(TranslationDirection.EnglishToChinese),
            logger);
        var evt = new VoxBridgeEvent
        {
            Type = VoxBridgeEventType.Unknown,
            RawType = "future_high_rate_event",
            Text = new string('x', 2000),
            StateText = new string('y', 2000),
            DeltaText = new string('z', 2000),
            TentativeText = new string('a', 2000),
            CommittedText = new string('b', 2000),
            Translation = new string('c', 2000),
            Seq = 12
        };

        client.Raise(evt);
        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var index = 0; index < 1000; index++)
        {
            client.Raise(evt);
        }

        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        allocated.Should().BeLessThan(1_000_000);
        File.Exists(Path.Combine(dir.FullName, "client.log")).Should().BeFalse();
    }

    [Fact]
    public async Task StopWaitsForBackendFinalBeforeReportingStopped()
    {
        var client = new FakeVoxBridgeClient();
        var audio = new FakeAudioCaptureService();
        var store = new SubtitleStateStore(TranslationDirection.EnglishToChinese);
        var coordinator = new SubtitleSessionCoordinator(client, audio, store);
        var statuses = new List<string>();
        coordinator.StatusChanged += (_, status) => statuses.Add(status);
        client.OnFinishAsync = () =>
        {
            _ = Task.Run(async () =>
            {
                await Task.Delay(60);
                client.Raise(new VoxBridgeEvent
                {
                    Type = VoxBridgeEventType.Final,
                    RawType = "final",
                    Text = "The final long recognized sentence.",
                    Translation = "最终长句翻译。",
                    Seq = 99
                });
            });
            return Task.CompletedTask;
        };

        await coordinator.StartAsync(
            new Uri("ws://127.0.0.1:8024/ws"),
            TranslationDirection.EnglishToChinese,
            new AudioDeviceInfo("line", "USB Line In", false),
            CancellationToken.None);

        var stopTask = coordinator.StopAsync();
        await Task.Delay(20);

        stopTask.IsCompleted.Should().BeFalse();

        await stopTask.WaitAsync(TimeSpan.FromSeconds(2));
        statuses.Last().Should().Be("Stopped");
        store.Current.ReferenceText.Should().Be("The final long recognized sentence.");
        store.Current.PrimarySegments.Should().Equal("最终长句翻译。");
    }

    [Fact]
    public async Task ConcurrentStopAsyncCallsDoNotRaceFinalEventState()
    {
        var client = new FakeVoxBridgeClient();
        var audio = new FakeAudioCaptureService();
        var store = new SubtitleStateStore(TranslationDirection.EnglishToChinese);
        var coordinator = new SubtitleSessionCoordinator(client, audio, store);
        var finishCalls = 0;
        var finishCallStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseFinishCalls = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        client.OnFinishAsync = async () =>
        {
            Interlocked.Increment(ref finishCalls);
            finishCallStarted.SetResult();
            await releaseFinishCalls.Task;
        };

        await coordinator.StartAsync(
            new Uri("ws://127.0.0.1:8024/ws"),
            TranslationDirection.EnglishToChinese,
            new AudioDeviceInfo("line", "USB Line In", false),
            CancellationToken.None);

        var firstStop = coordinator.StopAsync();
        var secondStop = coordinator.StopAsync();

        await finishCallStarted.Task.WaitAsync(TimeSpan.FromSeconds(2));
        releaseFinishCalls.SetResult();
        await Task.Delay(20);
        client.Raise(new VoxBridgeEvent
        {
            Type = VoxBridgeEventType.Final,
            RawType = "final",
            Seq = 100
        });

        var act = async () => await Task.WhenAll(firstStop, secondStop).WaitAsync(TimeSpan.FromSeconds(2));

        await act.Should().NotThrowAsync();
        finishCalls.Should().Be(1);
    }

    [Fact]
    public async Task AudioAfterBackendIdleTimeoutReconnectsAndContinuesSending()
    {
        var client = new FakeVoxBridgeClient();
        var audio = new FakeAudioCaptureService();
        var store = new SubtitleStateStore(TranslationDirection.EnglishToChinese);
        var coordinator = new SubtitleSessionCoordinator(client, audio, store);
        var statuses = new List<string>();
        coordinator.StatusChanged += (_, status) => statuses.Add(status);

        await coordinator.StartAsync(
            new Uri("wss://example.test/ws"),
            TranslationDirection.EnglishToChinese,
            new AudioDeviceInfo("loopback", "System Audio", true),
            CancellationToken.None);

        client.Raise(new VoxBridgeEvent
        {
            Type = VoxBridgeEventType.Error,
            RawType = "error",
            Message = "idle timeout"
        });
        client.Disconnect();

        await audio.RaiseAsync([1, 2, 3, 4]);

        client.ConnectCount.Should().Be(2);
        client.StartCount.Should().Be(2);
        client.SentAudioFrames.Should().Be(1);
        statuses.Should().Contain("Reconnecting");
        statuses.Last().Should().Be("Running");
    }

    [Fact]
    public async Task AudioAfterReceiveLoopFailureReconnectsEvenWhenSocketStillLooksOpen()
    {
        var client = new FakeVoxBridgeClient();
        var audio = new FakeAudioCaptureService();
        var store = new SubtitleStateStore(TranslationDirection.EnglishToChinese);
        var coordinator = new SubtitleSessionCoordinator(client, audio, store);
        var statuses = new List<string>();
        coordinator.StatusChanged += (_, status) => statuses.Add(status);

        await coordinator.StartAsync(
            new Uri("wss://example.test/ws"),
            TranslationDirection.EnglishToChinese,
            new AudioDeviceInfo("loopback", "System Audio", true),
            CancellationToken.None);

        client.RaiseStatus("Receive error: idle timeout");
        client.IsConnected.Should().BeTrue();

        await audio.RaiseAsync([1, 2, 3, 4]);

        client.ConnectCount.Should().Be(2);
        client.StartCount.Should().Be(2);
        client.SentAudioFrames.Should().Be(1);
        statuses.Should().Contain("Receive error: idle timeout");
        statuses.Should().Contain("Reconnecting");
        statuses.Last().Should().Be("Running");
    }

    [Fact]
    public async Task AudioAfterLongLocalSilenceReconnectsBeforeSendingNextFrame()
    {
        var clock = new ManualTimeProvider();
        var client = new FakeVoxBridgeClient();
        var audio = new FakeAudioCaptureService();
        var store = new SubtitleStateStore(TranslationDirection.EnglishToChinese);
        var coordinator = new SubtitleSessionCoordinator(client, audio, store, timeProvider: clock);
        var statuses = new List<string>();
        coordinator.StatusChanged += (_, status) => statuses.Add(status);

        await coordinator.StartAsync(
            new Uri("wss://example.test/ws"),
            TranslationDirection.EnglishToChinese,
            new AudioDeviceInfo("loopback", "System Audio", true),
            CancellationToken.None);

        await audio.RaiseAsync([1, 2, 3, 4]);
        clock.Advance(TimeSpan.FromMinutes(9));

        await audio.RaiseAsync([5, 6, 7, 8]);

        client.ConnectCount.Should().Be(2);
        client.StartCount.Should().Be(2);
        client.SentAudioFrames.Should().Be(2);
        statuses.Should().Contain("Audio idle reconnect");
        statuses.Should().Contain("Reconnecting");
        statuses.Last().Should().Be("Running");
    }

    [Fact]
    public async Task SlowAudioSendKeepsARecentBoundedBacklogWithoutConcurrentSends()
    {
        var firstSendStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseFirstSend = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var newestFrameSent = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var client = new FakeVoxBridgeClient
        {
            OnSendAudioFrameAsync = async (frame, cancellationToken) =>
            {
                if (frame[0] == 0)
                {
                    firstSendStarted.TrySetResult();
                    await releaseFirstSend.Task.WaitAsync(cancellationToken);
                }

                if (frame[0] == 100)
                {
                    newestFrameSent.TrySetResult();
                }
            }
        };
        var audio = new FakeAudioCaptureService();
        var coordinator = new SubtitleSessionCoordinator(
            client,
            audio,
            new SubtitleStateStore(TranslationDirection.EnglishToChinese));

        await coordinator.StartAsync(
            new Uri("wss://example.test/ws"),
            TranslationDirection.EnglishToChinese,
            new AudioDeviceInfo("loopback", "System Audio", true),
            CancellationToken.None);

        audio.Raise([0]);
        await firstSendStarted.Task.WaitAsync(TimeSpan.FromSeconds(2));
        for (var value = 1; value <= 100; value++)
        {
            audio.Raise([(byte)value]);
        }

        client.AudioSendAttempts.Should().Be(1);
        releaseFirstSend.TrySetResult();
        await newestFrameSent.Task.WaitAsync(TimeSpan.FromSeconds(2));

        client.MaxConcurrentAudioSends.Should().Be(1);
        client.SentAudioPayloads.Select(frame => (int)frame[0])
            .Should().Equal([0, 93, 94, 95, 96, 97, 98, 99, 100]);

        client.OnFinishAsync = () =>
        {
            client.Raise(new VoxBridgeEvent { Type = VoxBridgeEventType.Final, RawType = "final" });
            return Task.CompletedTask;
        };
        await coordinator.StopAsync();
    }

    private sealed class FakeVoxBridgeClient : IVoxBridgeClient
    {
        private readonly object _sentAudioGate = new();
        private readonly List<byte[]> _sentAudioPayloads = [];
        private int _activeAudioSends;
        private int _audioSendAttempts;
        private int _maxConcurrentAudioSends;
        private int _sentAudioFrames;

        public event EventHandler<VoxBridgeEvent>? EventReceived;
        public event EventHandler<string>? StatusChanged;
        public bool IsConnected { get; private set; }
        public string? ConnectedUri { get; private set; }
        public TranslationDirection? StartedDirection { get; private set; }
        public int ConnectCount { get; private set; }
        public int StartCount { get; private set; }
        public List<string[]> StartedContextSnapshots { get; } = [];
        public int SentAudioFrames => Volatile.Read(ref _sentAudioFrames);
        public int AudioSendAttempts => Volatile.Read(ref _audioSendAttempts);
        public int MaxConcurrentAudioSends => Volatile.Read(ref _maxConcurrentAudioSends);
        public IReadOnlyList<byte[]> SentAudioPayloads
        {
            get
            {
                lock (_sentAudioGate)
                {
                    return _sentAudioPayloads.ToArray();
                }
            }
        }

        public Func<Task>? OnFinishAsync { get; set; }
        public Func<byte[], CancellationToken, Task>? OnSendAudioFrameAsync { get; set; }
        public Action? OnStart { get; set; }

        public VoxBridgeAuthCredentials? ConnectedAuthCredentials { get; private set; }

        public Task ConnectAsync(Uri uri, VoxBridgeAuthCredentials? authCredentials, CancellationToken cancellationToken)
        {
            ConnectedUri = uri.ToString();
            ConnectedAuthCredentials = authCredentials;
            ConnectCount++;
            IsConnected = true;
            return Task.CompletedTask;
        }

        public Task StartAsync(
            TranslationDirection direction,
            IReadOnlyList<string> asrContextTerms,
            CancellationToken cancellationToken)
        {
            StartCount++;
            StartedDirection = direction;
            StartedContextSnapshots.Add(asrContextTerms.ToArray());
            OnStart?.Invoke();
            return Task.CompletedTask;
        }

        public Task SetTranslationDirectionAsync(TranslationDirection direction, CancellationToken cancellationToken) =>
            Task.CompletedTask;

        public async Task SendAudioFrameAsync(byte[] pcm16Frame, CancellationToken cancellationToken)
        {
            if (!IsConnected)
            {
                throw new InvalidOperationException("not connected");
            }

            Interlocked.Increment(ref _audioSendAttempts);
            var activeSends = Interlocked.Increment(ref _activeAudioSends);
            UpdateMaximum(ref _maxConcurrentAudioSends, activeSends);
            lock (_sentAudioGate)
            {
                _sentAudioPayloads.Add(pcm16Frame.ToArray());
            }

            try
            {
                if (OnSendAudioFrameAsync is not null)
                {
                    await OnSendAudioFrameAsync(pcm16Frame, cancellationToken);
                }

                Interlocked.Increment(ref _sentAudioFrames);
            }
            finally
            {
                Interlocked.Decrement(ref _activeAudioSends);
            }
        }

        public Task FinishAsync(CancellationToken cancellationToken) =>
            OnFinishAsync?.Invoke() ?? Task.CompletedTask;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;

        public void Raise(VoxBridgeEvent evt) => EventReceived?.Invoke(this, evt);

        public void RaiseStatus(string status) => StatusChanged?.Invoke(this, status);

        public void Disconnect() => IsConnected = false;

        private static void UpdateMaximum(ref int maximum, int candidate)
        {
            var current = Volatile.Read(ref maximum);
            while (candidate > current)
            {
                var observed = Interlocked.CompareExchange(ref maximum, candidate, current);
                if (observed == current)
                {
                    return;
                }

                current = observed;
            }
        }
    }

    private sealed class FakeAudioCaptureService : IAudioCaptureService
    {
        public event EventHandler<byte[]>? PcmFrameReady;
        public AudioDeviceInfo? StartedDevice { get; private set; }
        public int StopCount { get; private set; }
        public Func<Task>? OnStartAsync { get; set; }
        public IReadOnlyList<AudioDeviceInfo> EnumerateInputDevices() => [];

        public async Task StartAsync(AudioDeviceInfo device, CancellationToken cancellationToken)
        {
            StartedDevice = device;
            if (OnStartAsync is not null)
            {
                await OnStartAsync();
            }
        }

        public Task StopAsync()
        {
            StopCount++;
            return Task.CompletedTask;
        }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;

        public void Raise(byte[] frame) => PcmFrameReady?.Invoke(this, frame);

        public async Task RaiseAsync(byte[] frame)
        {
            PcmFrameReady?.Invoke(this, frame);
            await Task.Delay(25);
        }
    }

    private sealed class ManualTimeProvider : TimeProvider
    {
        private DateTimeOffset _utcNow = new(2026, 6, 15, 12, 0, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => _utcNow;

        public void Advance(TimeSpan interval) => _utcNow += interval;
    }
}
