using Microsoft.Extensions.Logging.Testing;
using Microsoft.Extensions.Time.Testing;
using Viga.IO.FileSystem;

namespace Viga.IO.Tests.FileSystem;

// Tests that kill the mutants which survived the manual mutation testing of FileWatcher.
public sealed class FileWatcherMutationTests : IDisposable
{
    private readonly TemporaryDirectory _folder = new();
    private readonly FakeTimeProvider _time = new();
    private readonly FakeLogger<FileWatcher> _logger = new();

    public void Dispose() => _folder.Dispose();

    [Fact]
    public async Task AStarDotStarFilter_MatchesFilesWithoutAnExtension_LikeTheSystemWatcher()
    {
        _folder.File("README");
        _folder.File("data.csv");
        await using var watcher = Simulated(new FileWatcher(Options(o =>
        {
            o.Filters.Add("*.*");
            o.ReportExistingFiles = ExistingFilesReport.Together;
        }), _time, _logger));
        IReadOnlyList<string>? found = null;
        watcher.ExistingFilesFound += (_, e) => found = e.Paths;

        watcher.Start();
        await watcher.WhenQueueHandledAsync();

        found.ShouldNotBeNull().Select(Path.GetFileName).Order(StringComparer.Ordinal).ShouldBe(["README", "data.csv"]);
    }

    [Fact]
    public async Task AWhiteSpaceName_FallsBackToThePath()
    {
        await using var watcher = Simulated(new FileWatcher(Options(o => o.Name = "   "), _time, _logger));

        watcher.Name.ShouldBe(_folder.Path);
    }

    [Fact]
    public async Task Recovery_WorksAgainAfterAStopAndStartDuringRecovery()
    {
        await using var watcher = Simulated(new FileWatcher(Options(o => o.ReportExistingFiles = ExistingFilesReport.Together), _time, _logger));
        watcher.Start();
        watcher.OnWatcherError(new ErrorEventArgs(new IOException("gone")));
        watcher.Stop();
        watcher.Start();

        watcher.OnWatcherError(new ErrorEventArgs(new IOException("gone again")));
        _time.Advance(TimeSpan.FromSeconds(5));
        await watcher.WhenQueueHandledAsync();

        Messages().Count(message => message.EndsWith(" resumed", StringComparison.Ordinal)).ShouldBe(1);
    }

    [Fact]
    public async Task ASecondErrorWhileRecovering_DoesNotStartASecondRecovery()
    {
        await using var watcher = Simulated(new FileWatcher(Options(), _time, _logger));
        watcher.Start();

        watcher.OnWatcherError(new ErrorEventArgs(new IOException("first")));
        watcher.OnWatcherError(new ErrorEventArgs(new IOException("second")));
        _time.Advance(TimeSpan.FromSeconds(5));
        await watcher.WhenQueueHandledAsync();

        Messages().Count(message => message.Contains("trying to resume", StringComparison.Ordinal)).ShouldBe(1);
        Messages().Count(message => message.EndsWith(" resumed", StringComparison.Ordinal)).ShouldBe(1);
    }

    [Fact]
    public async Task PeriodicListings_StopWithTheRun_AndDoNotRunWhileRecovering()
    {
        _folder.File("a.txt");
        await using var watcher = Simulated(new FileWatcher(Options(o =>
        {
            o.ReportExistingFiles = ExistingFilesReport.Together;
            o.PeriodicRescanInterval = TimeSpan.FromMinutes(1);
            o.RecoveryInterval = TimeSpan.FromMinutes(10);
        }), _time, _logger));
        var errors = 0;
        watcher.Error += (_, _) => errors++;
        watcher.Start();
        _time.Advance(TimeSpan.FromSeconds(30));
        watcher.Stop();
        watcher.Start();
        await watcher.WhenQueueHandledAsync();

        // Only the timer of the current run lists: one listing per minute, not two. The timer of the first run
        // would fire at 60 s and the current one fires at 90 s; each is handled before the next.
        _time.Advance(TimeSpan.FromSeconds(30));
        await watcher.WhenQueueHandledAsync();
        _time.Advance(TimeSpan.FromSeconds(30));
        await watcher.WhenQueueHandledAsync();
        Periodic().ShouldBe(1);

        // While recovering, the directory is not listed every minute; the listing after resuming covers it.
        watcher.OnWatcherError(new ErrorEventArgs(new IOException("gone")));
        await watcher.WhenQueueHandledAsync();
        for (var minute = 0; minute < 5; minute++)
        {
            _time.Advance(TimeSpan.FromMinutes(1));
            await watcher.WhenQueueHandledAsync();
        }

        Periodic().ShouldBe(1);
        errors.ShouldBe(1);

        int Periodic() => Messages().Count(message => message.Contains("(Periodic)", StringComparison.Ordinal));
    }

    [Fact]
    public async Task TheBacklogWarning_IsLoggedAgainForALaterBacklog()
    {
        await using var watcher = Simulated(new FileWatcher(Options(o => o.DuplicateEventWindow = TimeSpan.Zero), _time, _logger));
        using var release = new SemaphoreSlim(0);
        var blocking = true;
        watcher.Created += (_, e) =>
        {
            if (blocking && e.Name?.StartsWith("block", StringComparison.Ordinal) == true)
            {
                release.Wait(TimeSpan.FromSeconds(30));
            }
        };
        watcher.Start();

        for (var burst = 0; burst < 2; burst++)
        {
            // A new name each time: a second Created for the same file would be dropped as a repeat.
            watcher.OnWatcherEvent(Event(WatcherChangeTypes.Created, $"block{burst}.txt"));
            for (var index = 0; index < 11_000; index++)
            {
                watcher.OnWatcherEvent(Event(WatcherChangeTypes.Created, $"{burst}-{index}.txt"));
            }

            release.Release();
            await watcher.WhenQueueHandledAsync();
        }

        blocking = false;
        Messages().Count(message => message.Contains("waiting for the handlers", StringComparison.Ordinal)).ShouldBe(2);
    }

    [Fact]
    public async Task PeriodicListings_SkipFilesThatCreatedAndRenamedEventsReported()
    {
        await using var watcher = Simulated(new FileWatcher(Options(o =>
        {
            o.ReportExistingFiles = ExistingFilesReport.OneByOne;
            o.PeriodicRescanInterval = TimeSpan.FromMinutes(1);
        }), _time, _logger));
        var existing = new List<string>();
        watcher.ExistingFilesFound += (_, e) => existing.Add(Path.GetFileName(e.Paths[0]));
        watcher.Start();
        await watcher.WhenQueueHandledAsync();

        _folder.File("created.csv", "1");
        watcher.OnWatcherEvent(Event(WatcherChangeTypes.Created, "created.csv"));
        _folder.File("renamed.csv", "2");
        watcher.OnWatcherEvent(new RenamedEventArgs(WatcherChangeTypes.Renamed, _folder.Path, "renamed.csv", "renamed.tmp"));
        _folder.File("missed.csv", "3");
        await watcher.WhenQueueHandledAsync();
        _time.Advance(TimeSpan.FromMinutes(1));
        await watcher.WhenQueueHandledAsync();

        existing.ShouldBe(["missed.csv"]);
    }

    [Fact]
    public async Task Subscribers_ReceiveDeletedAsDeleted()
    {
        await using var watcher = Simulated(new FileWatcher(Options(), _time, _logger));
        var kinds = new List<FileChangeKind>();
        using var subscription = watcher.Subscribe((change, _) =>
        {
            kinds.Add(change.Kind);
            return Task.CompletedTask;
        });
        watcher.Start();

        watcher.OnWatcherEvent(Event(WatcherChangeTypes.Created, "a.txt"));
        watcher.OnWatcherEvent(Event(WatcherChangeTypes.Changed, "a.txt"));
        watcher.OnWatcherEvent(Event(WatcherChangeTypes.Deleted, "a.txt"));
        await watcher.WhenQueueHandledAsync();

        kinds.ShouldBe([FileChangeKind.Created, FileChangeKind.Changed, FileChangeKind.Deleted]);
    }

    [Fact]
    public async Task Listings_IncludeHiddenFiles_AndUseTheSameWildcardsAsTheSystemWatcher()
    {
        var hidden = _folder.File("hidden.txt");
        File.SetAttributes(hidden, FileAttributes.Hidden);
        _folder.File("a.txt");
        _folder.File("ab.txt");
        await using var watcher = Simulated(new FileWatcher(Options(o =>
        {
            o.Filters.Add("a?.txt");
            o.Filters.Add("hidden.txt");
            o.ReportExistingFiles = ExistingFilesReport.Together;
        }), _time, _logger));
        IReadOnlyList<string>? found = null;
        watcher.ExistingFilesFound += (_, e) => found = e.Paths;

        watcher.Start();
        await watcher.WhenQueueHandledAsync();

        // Win32 wildcards would also let "a?.txt" match "a.txt"; the system watcher does not.
        found.ShouldNotBeNull().Select(Path.GetFileName).Order().ShouldBe(["ab.txt", "hidden.txt"]);
    }

    [Fact]
    public async Task AListingThatFails_RaisesError()
    {
        var directory = Path.Combine(_folder.Path, "inbox");
        Directory.CreateDirectory(directory);
        await using var watcher = Simulated(new FileWatcher(
            new FileWatcherOptions { Path = directory, ReportExistingFiles = ExistingFilesReport.Together }, _time, _logger));
        var errors = new List<Exception>();
        using var release = new SemaphoreSlim(0);
        watcher.Error += (_, e) => errors.Add(e.GetException());
        watcher.Created += (_, _) => release.Wait(TimeSpan.FromSeconds(30));
        watcher.Start();
        await watcher.WhenQueueHandledAsync();

        watcher.OnWatcherEvent(new FileSystemEventArgs(WatcherChangeTypes.Created, directory, "a.txt"));
        watcher.OnWatcherError(new ErrorEventArgs(new InternalBufferOverflowException()));
        Directory.Delete(directory, recursive: true);
        release.Release();
        await watcher.WhenQueueHandledAsync();
        // Where the directory is gone (Linux), the failed listing queues its error as a lost directory; the first
        // barrier may already be queued ahead of it.
        await watcher.WhenQueueHandledAsync();

        errors.Count.ShouldBe(2);
        // Windows keeps the directory, pending deletion, while the system watcher holds it: access is denied.
        (errors[1] is IOException or UnauthorizedAccessException).ShouldBeTrue(errors[1].GetType().Name);
    }

    [Fact]
    public async Task Subscribers_GetNoExistingFiles_WhenOnlyReadyFilesAreReported()
    {
        _folder.File("a.csv");
        await using var watcher = Simulated(new FileWatcher(Options(o => o.ReportReadyFiles = true), _time, _logger));
        var kinds = new List<FileChangeKind>();
        using var subscription = watcher.Subscribe((change, _) =>
        {
            kinds.Add(change.Kind);
            return Task.CompletedTask;
        });

        watcher.Start();
        await watcher.WhenQueueHandledAsync();
        _time.Advance(TimeSpan.FromSeconds(1));
        await watcher.WhenQueueHandledAsync();

        kinds.ShouldBe([FileChangeKind.Ready]);
    }

    [Fact]
    public async Task AHandlerCancelingItsOwnWork_IsReportedAsAFailure_AndTheNextHandlerStillRuns()
    {
        await using var watcher = Simulated(new FileWatcher(Options(), _time, _logger));
        var failures = new List<FileWatcherHandlerFailedEventArgs>();
        var secondCalled = false;
        watcher.HandlerFailed += (_, e) => failures.Add(e);
        using var first = watcher.Subscribe((_, _) => throw new OperationCanceledException("its own timeout"));
        using var second = watcher.Subscribe((_, _) =>
        {
            secondCalled = true;
            return Task.CompletedTask;
        });
        watcher.Start();

        watcher.OnWatcherEvent(Event(WatcherChangeTypes.Created, "a.txt"));
        await watcher.WhenQueueHandledAsync();

        failures.ShouldHaveSingleItem().Exception.ShouldBeOfType<OperationCanceledException>();
        secondCalled.ShouldBeTrue();
    }

    [Theory]
    [InlineData(4096)]
    [InlineData(65536)]
    public async Task TheInternalBufferSize_AcceptsItsLimits(int size)
    {
        await using var watcher = Simulated(new FileWatcher(Options(o => o.InternalBufferSize = size), _time, _logger));

        watcher.IsRunning.ShouldBeFalse();
    }

    [Fact]
    public async Task APeriodicTick_DoesNotQueueAListing_WhileOneAfterEventLossIsWaiting()
    {
        _folder.File("a.txt");
        await using var watcher = Simulated(new FileWatcher(Options(o =>
        {
            o.ReportExistingFiles = ExistingFilesReport.Together;
            o.PeriodicRescanInterval = TimeSpan.FromMinutes(1);
        }), _time, _logger));
        using var release = new SemaphoreSlim(0);
        watcher.Created += (_, _) => release.Wait(TimeSpan.FromSeconds(30));
        watcher.Start();
        await watcher.WhenQueueHandledAsync();

        watcher.OnWatcherEvent(Event(WatcherChangeTypes.Created, "busy.txt"));
        watcher.OnWatcherError(new ErrorEventArgs(new InternalBufferOverflowException()));
        _time.Advance(TimeSpan.FromMinutes(1));
        release.Release();
        await watcher.WhenQueueHandledAsync();

        Messages().Count(message => message.Contains("(EventLoss)", StringComparison.Ordinal)).ShouldBe(1);
        Messages().Count(message => message.Contains("(Periodic)", StringComparison.Ordinal)).ShouldBe(0);
    }

    [Fact]
    public async Task FileReady_IsRaisedForAFileDeletedAndCreatedAgainIdentical()
    {
        var path = _folder.File("a.csv", "same");
        var written = File.GetLastWriteTimeUtc(path);
        await using var watcher = Simulated(new FileWatcher(Options(o => o.ReportReadyFiles = true), _time, _logger));
        var ready = 0;
        watcher.FileReady += (_, _) => ready++;
        watcher.Start();
        await watcher.WhenQueueHandledAsync();
        _time.Advance(TimeSpan.FromSeconds(1));
        await watcher.WhenQueueHandledAsync();

        // A new delivery of the same file, copied with its original time.
        File.Delete(path);
        watcher.OnWatcherEvent(Event(WatcherChangeTypes.Deleted, "a.csv"));
        await watcher.WhenQueueHandledAsync();
        File.WriteAllText(path, "same");
        File.SetLastWriteTimeUtc(path, written);
        watcher.OnWatcherEvent(Event(WatcherChangeTypes.Created, "a.csv"));
        _time.Advance(TimeSpan.FromSeconds(1));
        await watcher.WhenQueueHandledAsync();

        ready.ShouldBe(2);
    }

    [Fact]
    public async Task Start_OnADirectoryReplacedByAFile_ThrowsWithoutRaisingErrorsOrRecovering()
    {
        var directory = Path.Combine(_folder.Path, "inbox");
        Directory.CreateDirectory(directory);
        await using var watcher = new FileWatcher(new FileWatcherOptions { Path = directory }, _time, _logger);
        var errors = 0;
        watcher.Error += (_, _) => errors++;
        Directory.Delete(directory);
        File.WriteAllText(directory, "a file where the directory was");

        Should.Throw<FileNotFoundException>(watcher.Start);
        _time.Advance(TimeSpan.FromMinutes(1));
        await watcher.WhenQueueHandledAsync();

        watcher.IsRunning.ShouldBeFalse();
        errors.ShouldBe(0);
        Messages().ShouldNotContain(message => message.Contains("trying to resume", StringComparison.Ordinal));
    }

    private List<string> Messages() => [.. _logger.Collector.GetSnapshot().Select(record => record.Message)];

    private static FileWatcher Simulated(FileWatcher watcher)
    {
        watcher.IgnoreSystemEvents = true;
        return watcher;
    }

    private FileWatcherOptions Options(Action<FileWatcherOptions>? configure = null)
    {
        var options = new FileWatcherOptions { Path = _folder.Path };
        configure?.Invoke(options);
        return options;
    }

    private FileSystemEventArgs Event(WatcherChangeTypes type, string name) => new(type, _folder.Path, name);
}
