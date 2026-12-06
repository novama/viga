using Microsoft.Extensions.Time.Testing;
using Viga.IO.FileSystem;

namespace Viga.IO.Tests.FileSystem;

public class CreatedEntriesTests
{
    private static readonly string Root = Path.Combine(Path.GetTempPath(), "created");

    private readonly FakeTimeProvider _time = new();

    [Fact]
    public void TryAdd_RefusesAPathAlreadyKnown()
    {
        var created = new CreatedEntries(_time, ignoreCase: false);

        created.TryAdd(In("d", "f")).ShouldBeTrue();
        created.TryAdd(In("d", "f")).ShouldBeFalse();
        created.TryAdd(In("d", "g")).ShouldBeTrue();
        created.Count.ShouldBe(2);
    }

    [Fact]
    public void IsRepeat_DropsEveryCreatedOfAKnownPath_UntilItIsDeleted()
    {
        var created = new CreatedEntries(_time, ignoreCase: false);

        created.IsRepeat(Created("f")).ShouldBeFalse();
        created.IsRepeat(Created("f")).ShouldBeTrue();
        created.IsRepeat(Created("f")).ShouldBeTrue();
        created.IsRepeat(Deleted("f")).ShouldBeFalse();
        created.IsRepeat(Created("f")).ShouldBeFalse();
        created.IsRepeat(Created("f")).ShouldBeTrue();
    }

    [Fact]
    public void IsRepeat_DropsTheCreatedOfAPathAddedByAListing()
    {
        var created = new CreatedEntries(_time, ignoreCase: false);
        created.TryAdd(In("d", "f"));

        created.IsRepeat(Created("d", "f")).ShouldBeTrue();
        created.IsRepeat(Created("d", "g")).ShouldBeFalse();
    }

    [Fact]
    public void IsRepeat_KeepsAChanged_AndThePathStaysKnown()
    {
        var created = new CreatedEntries(_time, ignoreCase: false);
        created.TryAdd(In("f"));

        created.IsRepeat(new FileSystemEventArgs(WatcherChangeTypes.Changed, Root, "f")).ShouldBeFalse();

        created.IsRepeat(Created("f")).ShouldBeTrue();
    }

    [Fact]
    public void ADeletedPath_IsForgotten_WithWhatWasInside()
    {
        var created = new CreatedEntries(_time, ignoreCase: false);
        created.TryAdd(In("d"));
        created.TryAdd(In("d", "n"));
        created.TryAdd(In("d", "n", "f"));
        created.TryAdd(In("d2"));
        created.TryAdd(In("d.txt"));

        // Sorts right after what is inside d: the separator's next character ('0' or ']').
        var next = "d" + (char)(Path.DirectorySeparatorChar + 1);
        created.TryAdd(In(next));

        created.IsRepeat(Deleted("d")).ShouldBeFalse();

        // Created again after the deletion: real changes, not repeats.
        created.IsRepeat(Created("d")).ShouldBeFalse();
        created.IsRepeat(Created("d", "n", "f")).ShouldBeFalse();

        // Siblings whose names start the same way are still known.
        created.IsRepeat(Created("d2")).ShouldBeTrue();
        created.IsRepeat(Created("d.txt")).ShouldBeTrue();
        created.IsRepeat(Created(next)).ShouldBeTrue();
    }

    [Fact]
    public void ARenamedPath_IsForgotten_WithWhatWasInside_AndSoIsWhatItReplaced()
    {
        var created = new CreatedEntries(_time, ignoreCase: false);
        created.TryAdd(In("d"));
        created.TryAdd(In("d", "f"));
        created.TryAdd(In("e"));
        created.TryAdd(In("e", "g"));

        // d renamed to e, replacing it.
        created.IsRepeat(new RenamedEventArgs(WatcherChangeTypes.Renamed, Root, name: "e", oldName: "d")).ShouldBeFalse();

        created.Count.ShouldBe(0);
    }

    [Fact]
    public void AKnownPath_IsForgottenAfterTheWindow_UnlessARepeatRenewsIt()
    {
        var created = new CreatedEntries(_time, ignoreCase: false);
        created.TryAdd(In("f"));
        created.TryAdd(In("g"));
        created.TryAdd(In("h"));

        _time.Advance(CreatedEntries.Window - TimeSpan.FromTicks(1));
        created.IsRepeat(Created("f")).ShouldBeTrue();
        created.TryAdd(In("h")).ShouldBeFalse();
        _time.Advance(TimeSpan.FromTicks(1));

        created.IsRepeat(Created("g")).ShouldBeFalse();
        created.IsRepeat(Created("f")).ShouldBeTrue();
        created.TryAdd(In("h")).ShouldBeFalse();
        _time.Advance(CreatedEntries.Window);
        created.IsRepeat(Created("f")).ShouldBeFalse();
        created.TryAdd(In("h")).ShouldBeTrue();
    }

    [Fact]
    public void OldPaths_AreRemovedOnceTheTableGrows()
    {
        var created = new CreatedEntries(_time, ignoreCase: false);
        for (var i = 0; i < 1023; i++)
        {
            created.TryAdd(In($"old{i}"));
        }

        _time.Advance(CreatedEntries.Window);
        created.TryAdd(In("new0"));
        created.Count.ShouldBe(1024);
        created.TryAdd(In("new1"));

        created.Count.ShouldBe(2);
    }

    [Fact]
    public void Clear_ForgetsEverything()
    {
        var created = new CreatedEntries(_time, ignoreCase: false);
        created.TryAdd(In("f"));

        created.Clear();

        created.Count.ShouldBe(0);
        created.IsRepeat(Created("f")).ShouldBeFalse();
    }

    [Theory]
    [InlineData(true, true, 1)]
    [InlineData(false, false, 4)]
    public void PathsAreComparedWithTheCaseRulesGiven(bool ignoreCase, bool repeat, int left)
    {
        var created = new CreatedEntries(_time, ignoreCase);
        created.TryAdd(In("D", "F"));
        created.TryAdd(In("E"));
        created.TryAdd(In("E", "G"));

        created.IsRepeat(Created("d", "f")).ShouldBe(repeat);
        created.IsRepeat(Deleted("e")).ShouldBeFalse();
        created.Count.ShouldBe(left);
    }

    private static string In(params string[] parts) => Path.Combine([Root, .. parts]);

    private static FileSystemEventArgs Created(params string[] parts) =>
        new(WatcherChangeTypes.Created, Root, Path.Combine(parts));

    private static FileSystemEventArgs Deleted(params string[] parts) =>
        new(WatcherChangeTypes.Deleted, Root, Path.Combine(parts));
}
