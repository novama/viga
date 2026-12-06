using Microsoft.Extensions.Time.Testing;
using Viga.IO.FileSystem;

namespace Viga.IO.Tests.FileSystem;

public class DuplicateEventFilterTests
{
    private static readonly TimeSpan Window = TimeSpan.FromMilliseconds(100);

    [Fact]
    public void ShouldRaise_DropsTheSameEventForTheSamePathWithinTheWindow()
    {
        var time = new FakeTimeProvider();
        var filter = new DuplicateEventFilter(Window, time);

        filter.ShouldRaise(WatcherChangeTypes.Changed, "a").ShouldBeTrue();
        filter.ShouldRaise(WatcherChangeTypes.Changed, "a").ShouldBeFalse();
        time.Advance(Window - TimeSpan.FromTicks(1));
        filter.ShouldRaise(WatcherChangeTypes.Changed, "a").ShouldBeFalse();
        time.Advance(TimeSpan.FromTicks(1));
        filter.ShouldRaise(WatcherChangeTypes.Changed, "a").ShouldBeTrue();
    }

    [Fact]
    public void ShouldRaise_KeepsOtherPathsAndOtherKindsOfEvent()
    {
        var filter = new DuplicateEventFilter(Window, new FakeTimeProvider());

        filter.ShouldRaise(WatcherChangeTypes.Created, "a").ShouldBeTrue();

        // Novutils 1.x dropped the Changed event that follows a Created one for the same file.
        filter.ShouldRaise(WatcherChangeTypes.Changed, "a").ShouldBeTrue();
        filter.ShouldRaise(WatcherChangeTypes.Changed, "b").ShouldBeTrue();
    }

    [Fact]
    public void ShouldRaise_RaisesOncePerWindowWhileAFileKeepsChanging()
    {
        var time = new FakeTimeProvider();
        var filter = new DuplicateEventFilter(Window, time);
        var raised = 0;

        // An event every 60 ms for 1.2 s. Novutils 1.x restarted the window at every dropped event, so it raised only the first.
        for (var step = 0; step < 20; step++)
        {
            raised += filter.ShouldRaise(WatcherChangeTypes.Changed, "growing.log") ? 1 : 0;
            time.Advance(TimeSpan.FromMilliseconds(60));
        }

        raised.ShouldBe(10);
    }

    [Fact]
    public void ShouldRaise_WithAZeroWindow_RaisesEverything()
    {
        var filter = new DuplicateEventFilter(TimeSpan.Zero, new FakeTimeProvider());

        filter.ShouldRaise(WatcherChangeTypes.Changed, "a").ShouldBeTrue();
        filter.ShouldRaise(WatcherChangeTypes.Changed, "a").ShouldBeTrue();
        filter.Count.ShouldBe(0);
    }

    [Fact]
    public void ShouldRaise_ForgetsOldEntries()
    {
        var time = new FakeTimeProvider();
        var filter = new DuplicateEventFilter(Window, time);
        for (var index = 0; index < 1024; index++)
        {
            filter.ShouldRaise(WatcherChangeTypes.Changed, $"file{index}");
        }

        time.Advance(Window);
        filter.ShouldRaise(WatcherChangeTypes.Changed, "new").ShouldBeTrue();

        filter.Count.ShouldBe(1);
    }

    [Fact]
    public void ShouldRaise_KeepsRecentEntriesDuringABurst()
    {
        var filter = new DuplicateEventFilter(Window, new FakeTimeProvider());
        for (var index = 0; index < 3000; index++)
        {
            filter.ShouldRaise(WatcherChangeTypes.Changed, $"file{index}").ShouldBeTrue();
        }

        filter.Count.ShouldBe(3000);
        filter.ShouldRaise(WatcherChangeTypes.Changed, "file0").ShouldBeFalse();
        filter.ShouldRaise(WatcherChangeTypes.Changed, "file2999").ShouldBeFalse();
    }

    [Fact]
    public void ShouldRaise_NeverDropsTransitions_AndATransitionEndsTheWindowOfItsPath()
    {
        var filter = new DuplicateEventFilter(Window, new FakeTimeProvider());

        // Created, Deleted and Renamed are real changes of state; dropping one leaves the handler believing the
        // wrong thing, as with a file created, deleted and created again within the window.
        foreach (var type in new[] { WatcherChangeTypes.Created, WatcherChangeTypes.Deleted, WatcherChangeTypes.Created, WatcherChangeTypes.Renamed, WatcherChangeTypes.Renamed })
        {
            filter.ShouldRaise(type, "a").ShouldBeTrue(type.ToString());
        }

        filter.ShouldRaise(WatcherChangeTypes.Changed, "a").ShouldBeTrue();
        filter.ShouldRaise(WatcherChangeTypes.Changed, "a").ShouldBeFalse();
        filter.ShouldRaise(WatcherChangeTypes.Deleted, "a").ShouldBeTrue();
        filter.ShouldRaise(WatcherChangeTypes.Created, "a").ShouldBeTrue();
        filter.ShouldRaise(WatcherChangeTypes.Changed, "a").ShouldBeTrue("the Changed after a new Created starts a new window");
    }
}
