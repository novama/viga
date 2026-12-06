using Microsoft.Extensions.Logging.Testing;
using Microsoft.Extensions.Time.Testing;
using Viga.IO.FileSystem;

namespace Viga.IO.Tests.FileSystem;

// macOS reports a new file as created again with later changes to it, up to seconds after; the sequences below are
// the ones measured on macOS 15. A Created for an entry already reported, and not deleted or renamed since, is
// dropped on every system.
public sealed class FileWatcherRepeatedCreatedTests : IDisposable
{
    private readonly TemporaryDirectory _folder = new();
    private readonly FakeTimeProvider _time = new();
    private readonly FakeLogger<FileWatcher> _logger = new();
    private readonly List<string> _raised = [];

    public void Dispose() => _folder.Dispose();

    [Fact]
    public async Task AFileWrittenTwice_IsReportedAsCreatedOnce()
    {
        await using var watcher = Watcher();
        watcher.Start();

        Feed(watcher, "Changed f", "Created f", "Changed f", "Created f");
        await watcher.WhenQueueHandledAsync();

        _raised.ShouldBe(["Changed f", "Created f", "Changed f"]);
    }

    [Fact]
    public async Task AFileCreatedAndDeleted_KeepsItsDeleted()
    {
        await using var watcher = Watcher();
        watcher.Start();

        Feed(watcher, "Changed f", "Created f", "Changed f", "Created f", "Deleted f");
        await watcher.WhenQueueHandledAsync();

        _raised.ShouldBe(["Changed f", "Created f", "Changed f", "Deleted f"]);
    }

    [Fact]
    public async Task AFileCreatedDeletedAndCreatedAgain_IsReportedCreatedAgain()
    {
        await using var watcher = Watcher();
        watcher.Start();

        Feed(watcher, "Changed f", "Created f", "Changed f", "Created f", "Deleted f", "Changed f", "Created f");
        await watcher.WhenQueueHandledAsync();

        _raised.ShouldBe(["Changed f", "Created f", "Changed f", "Deleted f", "Changed f", "Created f"]);
    }

    [Fact]
    public async Task AFileRenamedAway_CanBeCreatedAgainUnderItsOldName()
    {
        await using var watcher = Watcher();
        watcher.Start();

        Feed(watcher, "Created a");
        watcher.OnWatcherEvent(new RenamedEventArgs(WatcherChangeTypes.Renamed, _folder.Path, "b", "a"));
        Feed(watcher, "Created a");
        await watcher.WhenQueueHandledAsync();

        _raised.ShouldBe(["Created a", "Renamed a->b", "Created a"]);
    }

    [Fact]
    public async Task LostSystemEvents_ForgetWhatWasCreated()
    {
        // The Deleted could have been lost; dropping the next Created would hide a real file.
        await using var watcher = Watcher();
        watcher.Start();
        Feed(watcher, "Created f");

        watcher.OnWatcherError(new ErrorEventArgs(new InternalBufferOverflowException()));
        Feed(watcher, "Created f");
        await watcher.WhenQueueHandledAsync();

        _raised.Count(entry => entry == "Created f").ShouldBe(2);
    }

    [Fact]
    public async Task ADeletedDroppedFromAFullQueue_StillForgetsTheFile()
    {
        // Every change the system reports updates what is known before it is queued, or dropped.
        await using var watcher = Watcher(options => options.MaxPendingChanges = 1);
        using var release = new SemaphoreSlim(0);
        using var entered = new SemaphoreSlim(0);
        watcher.Created += (_, e) =>
        {
            if (e.Name == "block")
            {
                entered.Release();
                release.Wait(TimeSpan.FromSeconds(30));
            }
        };
        watcher.Start();
        Feed(watcher, "Created f");
        await watcher.WhenQueueHandledAsync();
        Feed(watcher, "Created block");
        (await entered.WaitAsync(TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken)).ShouldBeTrue();

        // The queue holds one change; the Deleted is dropped.
        Feed(watcher, "Changed x", "Deleted f");
        release.Release();
        await watcher.WhenQueueHandledAsync();
        Feed(watcher, "Created f");
        await watcher.WhenQueueHandledAsync();

        _raised.Count(entry => entry == "Created f").ShouldBe(2);
    }

    [Fact]
    public async Task AResumedDirectory_ForgetsWhatWasCreatedInTheOldOne()
    {
        await using var watcher = Watcher(options => options.RecoveryInterval = TimeSpan.FromSeconds(1));
        watcher.Start();
        Feed(watcher, "Created f");
        await watcher.WhenQueueHandledAsync();

        watcher.OnWatcherError(new ErrorEventArgs(new DirectoryNotFoundException("gone")));
        await watcher.WhenQueueHandledAsync();
        _time.Advance(TimeSpan.FromSeconds(1));
        await watcher.WhenQueueHandledAsync();
        Feed(watcher, "Created f");
        await watcher.WhenQueueHandledAsync();

        _raised.Count(entry => entry == "Created f").ShouldBe(2);
        _logger.Collector.GetSnapshot().ShouldContain(record => record.Message.EndsWith(" resumed", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ARestart_ForgetsWhatWasCreated()
    {
        await using var watcher = Watcher();
        watcher.Start();
        Feed(watcher, "Created f");
        await watcher.WhenQueueHandledAsync();
        watcher.Stop();

        watcher.Start();
        Feed(watcher, "Created f");
        await watcher.WhenQueueHandledAsync();

        _raised.Count(entry => entry == "Created f").ShouldBe(2);
    }

    [Fact]
    public async Task ARepeatedCreated_IsLogged()
    {
        await using var watcher = Watcher();
        watcher.Start();

        Feed(watcher, "Created f", "Created f");
        await watcher.WhenQueueHandledAsync();

        _logger.Collector.GetSnapshot().Count(record => record.Message.Contains("Created", StringComparison.Ordinal)
            && record.Message.Contains("repeat", StringComparison.OrdinalIgnoreCase)).ShouldBe(1, string.Join(" | ",
            _logger.Collector.GetSnapshot().Select(record => record.Message)));
    }

    private FileWatcher Watcher(Action<FileWatcherOptions>? configure = null)
    {
        var options = new FileWatcherOptions { Path = _folder.Path };
        configure?.Invoke(options);
        var watcher = new FileWatcher(options, _time, _logger) { IgnoreSystemEvents = true };
        watcher.Created += (_, e) => _raised.Add("Created " + e.Name);
        watcher.Changed += (_, e) => _raised.Add("Changed " + e.Name);
        watcher.Deleted += (_, e) => _raised.Add("Deleted " + e.Name);
        watcher.Renamed += (_, e) => _raised.Add($"Renamed {e.OldName}->{e.Name}");
        return watcher;
    }

    private void Feed(FileWatcher watcher, params string[] changes)
    {
        foreach (var change in changes)
        {
            var parts = change.Split(' ');
            watcher.OnWatcherEvent(new FileSystemEventArgs(Enum.Parse<WatcherChangeTypes>(parts[0]), _folder.Path, parts[1]));
        }
    }
}
