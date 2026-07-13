using FluentAssertions;
using System.Windows.Threading;
using TranslatePccs.App;
using TranslatePccs.App.Core;

namespace TranslatePccs.Tests;

public sealed class SubtitleUiUpdatePumpTests
{
    [Fact]
    public void PostDoesNotApplySubtitleSynchronously()
    {
        RunOnSta(() =>
        {
            var updates = new List<SubtitleDisplayModel>();
            var pump = new SubtitleUiUpdatePump(Dispatcher.CurrentDispatcher, updates.Add);

            pump.Post(Display("first"));

            updates.Should().BeEmpty();
            DrainDispatcher();
            updates.Should().ContainSingle()
                .Which.ReferenceText.Should().Be("first");
        });
    }

    [Fact]
    public void PostCoalescesBurstIntoLatestDisplayBeforeDispatcherRuns()
    {
        RunOnSta(() =>
        {
            var updates = new List<SubtitleDisplayModel>();
            var pump = new SubtitleUiUpdatePump(Dispatcher.CurrentDispatcher, updates.Add);

            pump.Post(Display("first"));
            pump.Post(Display("second"));
            pump.Post(Display("latest"));

            DrainDispatcher();

            updates.Should().ContainSingle()
                .Which.ReferenceText.Should().Be("latest");
        });
    }

    [Fact]
    public void PostCanScheduleAnotherUpdateAfterCurrentBatchIsApplied()
    {
        RunOnSta(() =>
        {
            var updates = new List<SubtitleDisplayModel>();
            var pump = new SubtitleUiUpdatePump(Dispatcher.CurrentDispatcher, updates.Add, TimeSpan.Zero);

            pump.Post(Display("first"));
            DrainDispatcher();
            pump.Post(Display("second"));
            DrainDispatcher();

            updates.Select(update => update.ReferenceText).Should().Equal("first", "second");
        });
    }

    [Fact]
    public void PostThrottlesBurstUpdatesWithinMinimumInterval()
    {
        RunOnSta(() =>
        {
            var updates = new List<SubtitleDisplayModel>();
            var pump = new SubtitleUiUpdatePump(
                Dispatcher.CurrentDispatcher,
                updates.Add,
                TimeSpan.FromMilliseconds(80));

            pump.Post(Display("first"));
            DrainDispatcher();
            pump.Post(Display("second"));
            pump.Post(Display("latest"));
            DrainDispatcher();

            updates.Select(update => update.ReferenceText).Should().Equal("first");

            Thread.Sleep(120);
            DrainDispatcher();

            updates.Select(update => update.ReferenceText).Should().Equal("first", "latest");
        });
    }

    [Fact]
    public void InteractiveWindowMoveDefersSubtitleApplyUntilMoveCompletes()
    {
        RunOnSta(() =>
        {
            var updates = new List<SubtitleDisplayModel>();
            var pump = new SubtitleUiUpdatePump(Dispatcher.CurrentDispatcher, updates.Add, TimeSpan.Zero);

            pump.BeginInteractiveWindowMove();
            pump.Post(Display("first"));
            pump.Post(Display("latest"));
            DrainDispatcher();

            updates.Should().BeEmpty();

            pump.EndInteractiveWindowMove();
            DrainDispatcher();

            updates.Should().ContainSingle()
                .Which.ReferenceText.Should().Be("latest");
        });
    }

    [Fact]
    public void AlreadyQueuedSubtitleApplyIsDeferredWhenInteractiveMoveStarts()
    {
        RunOnSta(() =>
        {
            var updates = new List<SubtitleDisplayModel>();
            var pump = new SubtitleUiUpdatePump(Dispatcher.CurrentDispatcher, updates.Add, TimeSpan.Zero);

            pump.Post(Display("queued"));
            pump.BeginInteractiveWindowMove();
            DrainDispatcher();

            updates.Should().BeEmpty();

            pump.EndInteractiveWindowMove();
            DrainDispatcher();

            updates.Should().ContainSingle()
                .Which.ReferenceText.Should().Be("queued");
        });
    }

    private static SubtitleDisplayModel Display(string referenceText) =>
        new("", referenceText, "Chinese", "English", true);

    private static void DrainDispatcher()
    {
        var frame = new DispatcherFrame();
        Dispatcher.CurrentDispatcher.BeginInvoke(
            new Action(() => frame.Continue = false),
            DispatcherPriority.Background);
        Dispatcher.PushFrame(frame);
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
}
