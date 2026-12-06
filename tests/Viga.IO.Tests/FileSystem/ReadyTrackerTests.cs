using Microsoft.Extensions.Time.Testing;
using Viga.IO.FileSystem;

namespace Viga.IO.Tests.FileSystem;

public class ReadyTrackerTests
{
    [Fact]
    public void Touch_AfterALongRetry_IsDueAfterTheQuietPeriod()
    {
        var time = new FakeTimeProvider();
        var due = new List<string>();
        using var tracker = new ReadyTracker(TimeSpan.FromSeconds(1), time, due.Add);

        tracker.Retry("held.log", TimeSpan.FromSeconds(30));
        tracker.Touch("new.csv");
        time.Advance(TimeSpan.FromSeconds(1));

        due.ShouldBe(["new.csv"]);
        tracker.IsPending("held.log").ShouldBeTrue();
        time.Advance(TimeSpan.FromSeconds(29));
        due.ShouldBe(["new.csv", "held.log"]);
        tracker.Count.ShouldBe(0);
    }

    [Fact]
    public void ATouchedFile_IsDueOnceItsLastTouchIsAQuietPeriodOld()
    {
        var time = new FakeTimeProvider();
        var due = new List<string>();
        using var tracker = new ReadyTracker(TimeSpan.FromSeconds(1), time, due.Add);

        tracker.Touch("a");
        time.Advance(TimeSpan.FromMilliseconds(700));
        tracker.Touch("a");
        time.Advance(TimeSpan.FromMilliseconds(700));
        due.ShouldBeEmpty();
        time.Advance(TimeSpan.FromMilliseconds(300));
        due.ShouldBe(["a"]);

        tracker.Touch("b");
        tracker.Forget("b");
        time.Advance(TimeSpan.FromSeconds(5));
        due.ShouldBe(["a"]);
    }

    [Fact]
    public void Dispose_StopsReporting()
    {
        var time = new FakeTimeProvider();
        var due = new List<string>();
        var tracker = new ReadyTracker(TimeSpan.FromSeconds(1), time, due.Add);
        tracker.Touch("a");

        tracker.Dispose();
        tracker.Touch("b");
        time.Advance(TimeSpan.FromSeconds(5));

        due.ShouldBeEmpty();
        tracker.Count.ShouldBe(0);
    }
}
