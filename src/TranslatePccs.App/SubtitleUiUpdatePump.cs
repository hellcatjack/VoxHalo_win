using System.Windows.Threading;
using TranslatePccs.App.Core;

namespace TranslatePccs.App;

public sealed class SubtitleUiUpdatePump
{
    public static readonly TimeSpan DefaultMinimumUpdateInterval = TimeSpan.FromMilliseconds(150);

    private readonly Dispatcher _dispatcher;
    private readonly Action<SubtitleDisplayModel> _apply;
    private readonly TimeSpan _minimumUpdateInterval;
    private readonly object _gate = new();
    private SubtitleDisplayModel? _pendingDisplay;
    private bool _isScheduled;
    private bool _isInteractiveWindowMoveActive;
    private DateTimeOffset _lastAppliedAt = DateTimeOffset.MinValue;

    public SubtitleUiUpdatePump(Dispatcher dispatcher, Action<SubtitleDisplayModel> apply)
        : this(dispatcher, apply, DefaultMinimumUpdateInterval)
    {
    }

    public SubtitleUiUpdatePump(
        Dispatcher dispatcher,
        Action<SubtitleDisplayModel> apply,
        TimeSpan minimumUpdateInterval)
    {
        _dispatcher = dispatcher;
        _apply = apply;
        _minimumUpdateInterval = minimumUpdateInterval < TimeSpan.Zero
            ? TimeSpan.Zero
            : minimumUpdateInterval;
    }

    public void Post(SubtitleDisplayModel display)
    {
        TimeSpan delay;
        lock (_gate)
        {
            _pendingDisplay = display;
            if (_isScheduled || _isInteractiveWindowMoveActive)
            {
                return;
            }

            _isScheduled = true;
            delay = CalculateScheduleDelay(DateTimeOffset.UtcNow);
        }

        if (delay <= TimeSpan.Zero)
        {
            ScheduleApplyLatestDisplay();
            return;
        }

        _ = DelayThenScheduleApplyLatestDisplayAsync(delay);
    }

    public void BeginInteractiveWindowMove()
    {
        lock (_gate)
        {
            _isInteractiveWindowMoveActive = true;
        }
    }

    public void EndInteractiveWindowMove()
    {
        var shouldSchedule = false;
        lock (_gate)
        {
            _isInteractiveWindowMoveActive = false;
            if (_pendingDisplay is not null && !_isScheduled)
            {
                _isScheduled = true;
                shouldSchedule = true;
            }
        }

        if (shouldSchedule)
        {
            ScheduleApplyLatestDisplay();
        }
    }

    private void ApplyLatestDisplay()
    {
        SubtitleDisplayModel? display;
        lock (_gate)
        {
            if (_isInteractiveWindowMoveActive)
            {
                _isScheduled = false;
                return;
            }

            display = _pendingDisplay;
            _pendingDisplay = null;
            _isScheduled = false;
            _lastAppliedAt = DateTimeOffset.UtcNow;
        }

        if (display is not null)
        {
            _apply(display);
        }
    }

    private TimeSpan CalculateScheduleDelay(DateTimeOffset now)
    {
        if (_minimumUpdateInterval <= TimeSpan.Zero ||
            _lastAppliedAt == DateTimeOffset.MinValue)
        {
            return TimeSpan.Zero;
        }

        var elapsed = now - _lastAppliedAt;
        return elapsed >= _minimumUpdateInterval
            ? TimeSpan.Zero
            : _minimumUpdateInterval - elapsed;
    }

    private async Task DelayThenScheduleApplyLatestDisplayAsync(TimeSpan delay)
    {
        await Task.Delay(delay).ConfigureAwait(false);
        ScheduleApplyLatestDisplay();
    }

    private void ScheduleApplyLatestDisplay()
    {
        if (_dispatcher.HasShutdownStarted || _dispatcher.HasShutdownFinished)
        {
            ClearScheduledState();
            return;
        }

        _dispatcher.BeginInvoke(ApplyLatestDisplay, DispatcherPriority.Background);
    }

    private void ClearScheduledState()
    {
        lock (_gate)
        {
            _pendingDisplay = null;
            _isScheduled = false;
        }
    }
}
