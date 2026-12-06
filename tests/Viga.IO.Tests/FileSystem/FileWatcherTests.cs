using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Testing;
using Microsoft.Extensions.Time.Testing;
using Viga.IO.FileSystem;

namespace Viga.IO.Tests.FileSystem;

// Behavior of FileWatcher with the system events simulated through its internal hooks and a fake clock.
// FileWatcherSystemTests checks the same watcher against real file system changes.
public sealed class FileWatcherTests : IDisposable
{
    private readonly TemporaryDirectory _folder = new();
    private readonly FakeTimeProvider _time = new();
    private readonly FakeLogger<FileWatcher> _logger = new();

    public void Dispose() => _folder.Dispose();

    [Fact]
    public void Constructor_RejectsMissingAndInvalidSettings()
    {
        Should.Throw<ArgumentNullException>(() => Simulated(new FileWatcher(null!, _time, _logger))).ParamName.ShouldBe("options");
        Should.Throw<ArgumentNullException>(() => new FileWatcher(Options(), null!, _logger)).ParamName.ShouldBe("timeProvider");
        Should.Throw<ArgumentNullException>(() => new FileWatcher(Options(), _time, null!)).ParamName.ShouldBe("logger");

        foreach (var options in new[]
                 {
                     new FileWatcherOptions(),
                     new FileWatcherOptions { Path = " " },
                     Options(o => o.Filters.Add("")),
                     Options(o => o.DuplicateEventWindow = TimeSpan.FromTicks(-1)),
                     Options(o => o.ReadyQuietPeriod = TimeSpan.Zero),
                     Options(o => o.RecoveryInterval = TimeSpan.Zero),
                     Options(o => o.PeriodicRescanInterval = TimeSpan.FromTicks(-1)),
                     Options(o => o.PeriodicRescanInterval = TimeSpan.FromMinutes(1)),
                     Options(o => o.ReportExistingFiles = (ExistingFilesReport)7),
                     Options(o => o.InternalBufferSize = 4095),
                     Options(o => o.InternalBufferSize = 65537),
                 })
        {
            Should.Throw<ArgumentException>(() => Simulated(new FileWatcher(options, _time, _logger))).ParamName.ShouldBe("options");
        }

        Should.Throw<DirectoryNotFoundException>(() =>
            Simulated(new FileWatcher(new FileWatcherOptions { Path = Path.Combine(_folder.Path, "none") }, _time, _logger)));
    }

    [Fact]
    public async Task Constructor_CopiesTheSettings()
    {
        var options = Options(o => o.Name = "inbox");
        await using var watcher = Simulated(new FileWatcher(options, _time, _logger));
        options.Name = "changed";
        options.Path = "elsewhere";

        watcher.Name.ShouldBe("inbox");
        watcher.Path.ShouldBe(_folder.Path);
        watcher.IsRunning.ShouldBeFalse();

        await using var unnamed = Simulated(new FileWatcher(Options(), _time, _logger));
        unnamed.Name.ShouldBe(_folder.Path);
    }

    [Fact]
    public async Task Events_AreRaisedOnlyWhileRunning_InOrder_AndRepeatsAreDropped()
    {
        await using var watcher = Simulated(new FileWatcher(Options(), _time, _logger));
        var raised = new List<string>();
        watcher.Created += (_, e) => raised.Add("Created " + e.Name);
        watcher.Changed += (_, e) => raised.Add("Changed " + e.Name);
        watcher.Deleted += (_, e) => raised.Add("Deleted " + e.Name);
        watcher.Renamed += (_, e) => raised.Add($"Renamed {e.OldName} {e.Name}");

        watcher.OnWatcherEvent(Event(WatcherChangeTypes.Created, "before.txt"));
        watcher.Start();
        watcher.OnWatcherEvent(Event(WatcherChangeTypes.Created, "a.txt"));
        watcher.OnWatcherEvent(Event(WatcherChangeTypes.Changed, "a.txt"));
        watcher.OnWatcherEvent(Event(WatcherChangeTypes.Changed, "a.txt"));
        watcher.OnWatcherEvent(new RenamedEventArgs(WatcherChangeTypes.Renamed, _folder.Path, "b.txt", "a.txt"));
        watcher.OnWatcherEvent(Event(WatcherChangeTypes.Deleted, "b.txt"));
        _time.Advance(TimeSpan.FromMilliseconds(100));
        watcher.OnWatcherEvent(Event(WatcherChangeTypes.Changed, "a.txt"));
        await watcher.WhenQueueHandledAsync();
        watcher.Stop();
        watcher.OnWatcherEvent(Event(WatcherChangeTypes.Created, "after.txt"));
        await watcher.WhenQueueHandledAsync();

        raised.ShouldBe(["Created a.txt", "Changed a.txt", "Renamed a.txt b.txt", "Deleted b.txt", "Changed a.txt"]);
    }

    [Fact]
    public async Task Events_WithAZeroWindow_AreAllRaised()
    {
        await using var watcher = Simulated(new FileWatcher(Options(o => o.DuplicateEventWindow = TimeSpan.Zero), _time, _logger));
        var changes = 0;
        watcher.Changed += (_, _) => changes++;
        watcher.Start();

        watcher.OnWatcherEvent(Event(WatcherChangeTypes.Changed, "a.txt"));
        watcher.OnWatcherEvent(Event(WatcherChangeTypes.Changed, "a.txt"));
        await watcher.WhenQueueHandledAsync();

        changes.ShouldBe(2);
    }

    [Fact]
    public async Task Handlers_RunOneAtATime_EvenWhenTheSystemReportsFromSeveralThreads()
    {
        await using var watcher = Simulated(new FileWatcher(Options(o => o.DuplicateEventWindow = TimeSpan.Zero), _time, _logger));
        var running = 0;
        var overlaps = 0;
        var handled = 0;
        watcher.Created += (_, _) =>
        {
            if (Interlocked.Increment(ref running) > 1)
            {
                Interlocked.Increment(ref overlaps);
            }

            Thread.SpinWait(1_000);
            Interlocked.Decrement(ref running);
            handled++;
        };
        watcher.Start();

        Parallel.For(0, 2_000, index => watcher.OnWatcherEvent(Event(WatcherChangeTypes.Created, $"{index}.txt")));
        await watcher.WhenQueueHandledAsync();

        handled.ShouldBe(2_000);
        overlaps.ShouldBe(0);
    }

    [Fact]
    public async Task Subscribe_ReceivesEveryKindOfChange_AfterTheEvents_AndCanBeRemoved()
    {
        _folder.File("old.txt");
        await using var watcher = Simulated(new FileWatcher(Options(o => o.ReportExistingFiles = ExistingFilesReport.Together), _time, _logger));
        var log = new List<string>();
        watcher.Created += (_, e) => log.Add("event " + e.Name);
        var subscription = watcher.Subscribe(async (change, _) =>
        {
            await Task.Yield();
            log.Add($"async {change.Kind} {Path.GetFileName(change.FullPath)} {Path.GetFileName(change.OldFullPath)}".TrimEnd());
        });

        watcher.Start();
        watcher.OnWatcherEvent(Event(WatcherChangeTypes.Created, "a.txt"));
        watcher.OnWatcherEvent(new RenamedEventArgs(WatcherChangeTypes.Renamed, _folder.Path, "b.txt", "a.txt"));
        await watcher.WhenQueueHandledAsync();
        subscription.Dispose();
        subscription.Dispose();
        watcher.OnWatcherEvent(Event(WatcherChangeTypes.Created, "c.txt"));
        await watcher.WhenQueueHandledAsync();

        log.ShouldBe(["async Existing old.txt", "event a.txt", "async Created a.txt", "async Renamed b.txt a.txt", "event c.txt"]);
    }

    [Fact]
    public async Task Subscribe_ReportsFailures_AndCancelsTheTokenOnStop()
    {
        await using var watcher = Simulated(new FileWatcher(Options(), _time, _logger));
        var failures = new List<FileWatcherHandlerFailedEventArgs>();
        var waiting = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var canceled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        watcher.HandlerFailed += (_, e) => failures.Add(e);
        using var failing = watcher.Subscribe((change, _) =>
            change.FullPath.EndsWith("bad.txt", StringComparison.Ordinal)
                ? throw new InvalidOperationException("async bug")
                : Task.CompletedTask);
        using var slow = watcher.Subscribe(async (change, cancellationToken) =>
        {
            if (!change.FullPath.EndsWith("slow.txt", StringComparison.Ordinal))
            {
                return;
            }

            waiting.SetResult();
            try
            {
                await Task.Delay(Timeout.Infinite, cancellationToken);
            }
            finally
            {
                canceled.SetResult();
            }
        });
        watcher.Start();

        watcher.OnWatcherEvent(Event(WatcherChangeTypes.Created, "bad.txt"));
        await watcher.WhenQueueHandledAsync();
        failures.ShouldHaveSingleItem().EventName.ShouldBe("Subscribe");

        watcher.OnWatcherEvent(Event(WatcherChangeTypes.Created, "slow.txt"));
        await waiting.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        watcher.Stop();
        await canceled.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        await watcher.WhenQueueHandledAsync();

        failures.Count.ShouldBe(1);
    }

    [Fact]
    public async Task Stop_DiscardsChangesThatWereNotReportedYet()
    {
        await using var watcher = Simulated(new FileWatcher(Options(), _time, _logger));
        var release = new ManualResetEventSlim();
        var created = new List<string>();
        watcher.Created += (_, e) =>
        {
            created.Add(e.Name!);
            release.Wait(TimeSpan.FromSeconds(10));
        };
        watcher.Start();

        watcher.OnWatcherEvent(Event(WatcherChangeTypes.Created, "first.txt"));
        watcher.OnWatcherEvent(Event(WatcherChangeTypes.Created, "second.txt"));
        watcher.Stop();
        release.Set();
        watcher.Start();
        watcher.OnWatcherEvent(Event(WatcherChangeTypes.Created, "third.txt"));
        await watcher.WhenQueueHandledAsync();

        created.ShouldNotContain("second.txt");
        created.ShouldContain("third.txt");
    }

    [Fact]
    public async Task DisposeAsync_WaitsForTheRunningHandler_ButNotFromInsideOne()
    {
        var watcher = Simulated(new FileWatcher(Options(), _time, _logger));
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var subscription = watcher.Subscribe(async (_, _) =>
        {
            started.SetResult();
            await release.Task;
        });
        watcher.Start();
        watcher.OnWatcherEvent(Event(WatcherChangeTypes.Created, "a.txt"));
        await started.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);

        var disposing = watcher.DisposeAsync().AsTask();
        await Task.Delay(50, TestContext.Current.CancellationToken);
        disposing.IsCompleted.ShouldBeFalse();
        release.SetResult();
        await disposing.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);

        var selfDisposing = Simulated(new FileWatcher(Options(), _time, _logger));
        var disposedInside = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var inside = selfDisposing.Subscribe(async (_, _) =>
        {
            await selfDisposing.DisposeAsync();
            disposedInside.SetResult();
        });
        selfDisposing.Start();
        selfDisposing.OnWatcherEvent(Event(WatcherChangeTypes.Created, "a.txt"));
        await disposedInside.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        selfDisposing.IsRunning.ShouldBeFalse();
    }

    [Fact]
    public async Task AThrowingHandler_IsReportedAndLogged_AndDoesNotStopOtherEvents()
    {
        await using var watcher = Simulated(new FileWatcher(Options(), _time, _logger));
        var failures = new List<FileWatcherHandlerFailedEventArgs>();
        var deleted = 0;
        watcher.Created += (_, _) => throw new InvalidOperationException("handler bug");
        watcher.Deleted += (_, _) => deleted++;
        watcher.HandlerFailed += (_, e) => failures.Add(e);
        watcher.Start();

        watcher.OnWatcherEvent(Event(WatcherChangeTypes.Created, "a.txt"));
        watcher.OnWatcherEvent(Event(WatcherChangeTypes.Deleted, "a.txt"));
        await watcher.WhenQueueHandledAsync();

        failures.ShouldHaveSingleItem().EventName.ShouldBe("Created");
        failures[0].Exception.Message.ShouldBe("handler bug");
        deleted.ShouldBe(1);
        _logger.Collector.GetSnapshot().ShouldContain(record => record.Level == LogLevel.Error && record.Exception != null);
    }

    [Fact]
    public async Task AThrowingHandlerFailedHandler_IsSwallowedAndLogged()
    {
        await using var watcher = Simulated(new FileWatcher(Options(), _time, _logger));
        watcher.Created += (_, _) => throw new InvalidOperationException("first");
        watcher.HandlerFailed += (_, _) => throw new InvalidOperationException("second");
        watcher.Start();

        watcher.OnWatcherEvent(Event(WatcherChangeTypes.Created, "a.txt"));
        await watcher.WhenQueueHandledAsync();

        _logger.Collector.GetSnapshot().Count(record => record.Level == LogLevel.Error).ShouldBe(2);
    }

    [Fact]
    public async Task Overflow_IsReported_AndTheDirectoryIsListedAgain()
    {
        _folder.File("a.txt");
        await using var watcher = Simulated(new FileWatcher(Options(o => o.ReportExistingFiles = ExistingFilesReport.Together), _time, _logger));
        var errors = new List<Exception>();
        var listings = 0;
        watcher.Error += (_, e) => errors.Add(e.GetException());
        watcher.ExistingFilesFound += (_, _) => listings++;
        watcher.Start();
        await watcher.WhenQueueHandledAsync();

        watcher.OnWatcherError(new ErrorEventArgs(new InternalBufferOverflowException()));
        await watcher.WhenQueueHandledAsync();

        errors.ShouldHaveSingleItem().ShouldBeOfType<InternalBufferOverflowException>();
        listings.ShouldBe(2);
        _logger.Collector.GetSnapshot().ShouldNotContain(record => record.Message.Contains("trying to resume", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Overflow_WithoutRescan_OnlyReportsTheError()
    {
        _folder.File("a.txt");
        await using var watcher = Simulated(new FileWatcher(Options(o =>
        {
            o.ReportExistingFiles = ExistingFilesReport.Together;
            o.RescanAfterEventLoss = false;
        }), _time, _logger));
        var listings = 0;
        watcher.ExistingFilesFound += (_, _) => listings++;
        watcher.Start();

        watcher.OnWatcherError(new ErrorEventArgs(new InternalBufferOverflowException()));
        await watcher.WhenQueueHandledAsync();

        listings.ShouldBe(1);
    }

    [Fact]
    public async Task AStoppedWatcher_ResumesOnceTheDirectoryIsBack_AndListsItAgain()
    {
        var directory = Path.Combine(_folder.Path, "inbox");
        Directory.CreateDirectory(directory);
        File.WriteAllText(Path.Combine(directory, "a.txt"), "");
        var options = new FileWatcherOptions
        {
            Path = directory,
            ReportExistingFiles = ExistingFilesReport.Together,
            RecoveryInterval = TimeSpan.FromSeconds(5),
        };
        await using var watcher = Simulated(new FileWatcher(options, _time, _logger));
        var listings = 0;
        var errors = 0;
        watcher.ExistingFilesFound += (_, _) => listings++;
        watcher.Error += (_, _) => errors++;
        watcher.Start();
        await watcher.WhenQueueHandledAsync();

        watcher.OnWatcherError(new ErrorEventArgs(new IOException("The network name is no longer available.")));
        Directory.Delete(directory, recursive: true);
        _time.Advance(TimeSpan.FromSeconds(5));
        await watcher.WhenQueueHandledAsync();

        errors.ShouldBe(1);
        listings.ShouldBe(1);
        watcher.IsRunning.ShouldBeTrue();

        Directory.CreateDirectory(directory);
        File.WriteAllText(Path.Combine(directory, "b.txt"), "");
        _time.Advance(TimeSpan.FromSeconds(5));
        await watcher.WhenQueueHandledAsync();

        listings.ShouldBe(2);
        _logger.Collector.GetSnapshot().Select(record => record.Message).ShouldContain($"File watcher {directory} resumed");
    }

    [Fact]
    public async Task Recovery_StopsWhenTheWatcherStops()
    {
        await using var watcher = Simulated(new FileWatcher(Options(o => o.ReportExistingFiles = ExistingFilesReport.Together), _time, _logger));
        watcher.Start();
        watcher.OnWatcherError(new ErrorEventArgs(new IOException("gone")));

        watcher.Stop();
        _time.Advance(TimeSpan.FromMinutes(1));
        await watcher.WhenQueueHandledAsync();

        _logger.Collector.GetSnapshot().ShouldNotContain(record => record.Message.EndsWith("resumed", StringComparison.Ordinal));
    }

    [Fact]
    public async Task FileReady_IsRaisedOnceAFileStopsChangingAndCanBeOpenedExclusively()
    {
        var path = _folder.File("data.csv", "partial");
        await using var watcher = Simulated(new FileWatcher(Options(o =>
        {
            o.ReportReadyFiles = true;
            o.ReadyQuietPeriod = TimeSpan.FromSeconds(1);
        }), _time, _logger));
        var ready = new List<string>();
        watcher.FileReady += (_, e) => ready.Add(e.FullPath);
        watcher.Start();
        await watcher.WhenQueueHandledAsync();
        ready.Clear();

        var writer = new FileStream(path, FileMode.Open, FileAccess.Write, FileShare.Read);
        watcher.OnWatcherEvent(Event(WatcherChangeTypes.Changed, "data.csv"));
        _time.Advance(TimeSpan.FromMilliseconds(600));
        watcher.OnWatcherEvent(Event(WatcherChangeTypes.Changed, "data.csv"));
        _time.Advance(TimeSpan.FromMilliseconds(600));
        await watcher.WhenQueueHandledAsync();
        ready.ShouldBeEmpty("the second change restarted the quiet period");

        _time.Advance(TimeSpan.FromMilliseconds(400));
        await watcher.WhenQueueHandledAsync();
        ready.ShouldBeEmpty("the writer still has the file open");

        // The file was still open at the first check; the next check comes one quiet period later.
        await writer.DisposeAsync();
        _time.Advance(TimeSpan.FromSeconds(1));
        await watcher.WhenQueueHandledAsync();
        ready.ShouldBe([path]);

        _time.Advance(TimeSpan.FromSeconds(10));
        await watcher.WhenQueueHandledAsync();
        ready.Count.ShouldBe(1);
    }

    [Fact]
    public async Task FileReady_IsNotRaisedAgainForAFileThatDidNotChange()
    {
        var path = _folder.File("done.csv", "complete");
        await using var watcher = Simulated(new FileWatcher(Options(o => o.ReportReadyFiles = true), _time, _logger));
        var ready = 0;
        watcher.FileReady += (_, _) => ready++;
        watcher.Start();
        await watcher.WhenQueueHandledAsync();
        _time.Advance(TimeSpan.FromSeconds(1));
        await watcher.WhenQueueHandledAsync();
        ready.ShouldBe(1);

        // A late notification, such as the change the system reports when the writer closes the file.
        watcher.OnWatcherEvent(Event(WatcherChangeTypes.Changed, "done.csv"));
        _time.Advance(TimeSpan.FromSeconds(1));
        await watcher.WhenQueueHandledAsync();
        ready.ShouldBe(1);

        File.AppendAllText(path, " and more");
        watcher.OnWatcherEvent(Event(WatcherChangeTypes.Changed, "done.csv"));
        _time.Advance(TimeSpan.FromSeconds(1));
        await watcher.WhenQueueHandledAsync();
        ready.ShouldBe(2);
    }

    [Fact]
    public async Task FileReady_RetriesALockedFileAtTheQuietPeriod_ThenBacksOff()
    {
        var path = _folder.File("held.log", "x");
        await using var watcher = Simulated(new FileWatcher(Options(o => o.ReportReadyFiles = true), _time, _logger));
        var ready = 0;
        watcher.FileReady += (_, _) => ready++;
        using var holder = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        watcher.Start();
        await watcher.WhenQueueHandledAsync();

        // Checks at 1, 2, 3 and 4 s, then at 6, 10, 18 s...: 7 checks in 20 s instead of 20.
        for (var second = 0; second < 20; second++)
        {
            _time.Advance(TimeSpan.FromSeconds(1));
            await watcher.WhenQueueHandledAsync();
        }

        ready.ShouldBe(0);
        _logger.Collector.GetSnapshot().Count(record => record.Message.Contains("held.log is still in use", StringComparison.Ordinal))
            .ShouldBe(7);
    }

    [Fact]
    public async Task FileReady_CoversExistingFilesAndRenames_AndSkipsDeletedFilesAndDirectories()
    {
        var existing = _folder.File("existing.csv");
        Directory.CreateDirectory(Path.Combine(_folder.Path, "folder"));
        await using var watcher = Simulated(new FileWatcher(Options(o => o.ReportReadyFiles = true), _time, _logger));
        var ready = new List<string>();
        using var subscription = watcher.Subscribe((change, _) =>
        {
            if (change.Kind == FileChangeKind.Ready)
            {
                ready.Add(Path.GetFileName(change.FullPath));
            }

            return Task.CompletedTask;
        });
        watcher.Start();
        await watcher.WhenQueueHandledAsync();

        _folder.File("renamed.csv");
        watcher.OnWatcherEvent(new RenamedEventArgs(WatcherChangeTypes.Renamed, _folder.Path, "renamed.csv", "renamed.tmp"));
        _folder.File("deleted.csv");
        watcher.OnWatcherEvent(Event(WatcherChangeTypes.Created, "deleted.csv"));
        File.Delete(Path.Combine(_folder.Path, "deleted.csv"));
        watcher.OnWatcherEvent(Event(WatcherChangeTypes.Deleted, "deleted.csv"));
        watcher.OnWatcherEvent(Event(WatcherChangeTypes.Created, "folder"));
        _time.Advance(TimeSpan.FromSeconds(1));
        await watcher.WhenQueueHandledAsync();

        ready.Order().ShouldBe([Path.GetFileName(existing), "renamed.csv"]);
    }

    [Fact]
    public async Task PeriodicRescan_ReportsOnlyNewAndChangedFiles()
    {
        var first = _folder.File("a.txt", "1");
        await using var watcher = Simulated(new FileWatcher(Options(o =>
        {
            o.ReportExistingFiles = ExistingFilesReport.Together;
            o.PeriodicRescanInterval = TimeSpan.FromMinutes(1);
        }), _time, _logger));
        var listings = new List<string[]>();
        watcher.ExistingFilesFound += (_, e) => listings.Add([.. e.Paths.Select(System.IO.Path.GetFileName).Order()!]);
        watcher.Start();
        await watcher.WhenQueueHandledAsync();

        _time.Advance(TimeSpan.FromMinutes(1));
        await watcher.WhenQueueHandledAsync();

        _folder.File("b.txt", "2");
        _time.Advance(TimeSpan.FromMinutes(1));
        await watcher.WhenQueueHandledAsync();

        File.AppendAllText(first, "more");
        _time.Advance(TimeSpan.FromMinutes(1));
        await watcher.WhenQueueHandledAsync();

        watcher.Stop();
        _folder.File("c.txt", "3");
        _time.Advance(TimeSpan.FromMinutes(5));
        await watcher.WhenQueueHandledAsync();

        listings.Select(names => string.Join(",", names)).ShouldBe(["a.txt", "b.txt", "a.txt"]);
    }

    [Fact]
    public async Task PeriodicRescan_FeedsFileReady()
    {
        await using var watcher = Simulated(new FileWatcher(Options(o =>
        {
            o.ReportReadyFiles = true;
            o.PeriodicRescanInterval = TimeSpan.FromMinutes(1);
        }), _time, _logger));
        var ready = new List<string>();
        watcher.FileReady += (_, e) => ready.Add(System.IO.Path.GetFileName(e.FullPath));
        watcher.Start();
        await watcher.WhenQueueHandledAsync();

        // A file the system did not report, as on a network share that stopped sending notifications.
        _folder.File("missed.csv");
        _time.Advance(TimeSpan.FromMinutes(1));
        await watcher.WhenQueueHandledAsync();
        _time.Advance(TimeSpan.FromSeconds(1));
        await watcher.WhenQueueHandledAsync();

        ready.ShouldBe(["missed.csv"]);
    }

    [Fact]
    public async Task PeriodicRescan_SkipsFilesThatEventsAlreadyReported()
    {
        await using var watcher = Simulated(new FileWatcher(Options(o =>
        {
            o.ReportReadyFiles = true;
            o.ReportExistingFiles = ExistingFilesReport.OneByOne;
            o.PeriodicRescanInterval = TimeSpan.FromMinutes(1);
        }), _time, _logger));
        var reported = new List<string>();
        using var subscription = watcher.Subscribe((change, _) =>
        {
            reported.Add($"{change.Kind} {System.IO.Path.GetFileName(change.FullPath)}");
            return Task.CompletedTask;
        });
        watcher.Start();
        await watcher.WhenQueueHandledAsync();

        _folder.File("seen.csv", "data");
        watcher.OnWatcherEvent(Event(WatcherChangeTypes.Created, "seen.csv"));
        await watcher.WhenQueueHandledAsync();
        _time.Advance(TimeSpan.FromSeconds(1));
        await watcher.WhenQueueHandledAsync();
        _time.Advance(TimeSpan.FromMinutes(1));
        await watcher.WhenQueueHandledAsync();
        _time.Advance(TimeSpan.FromSeconds(1));
        await watcher.WhenQueueHandledAsync();

        reported.ShouldBe(["Created seen.csv", "Ready seen.csv"]);
    }

    [Fact]
    public async Task Backlog_IsLoggedOnceWhenHandlersFallBehind()
    {
        await using var watcher = Simulated(new FileWatcher(Options(o => o.DuplicateEventWindow = TimeSpan.Zero), _time, _logger));
        var release = new ManualResetEventSlim();
        watcher.Created += (_, _) => release.Wait(TimeSpan.FromSeconds(30));
        watcher.Start();

        for (var index = 0; index < 12_000; index++)
        {
            watcher.OnWatcherEvent(Event(WatcherChangeTypes.Created, $"{index}.txt"));
        }

        release.Set();
        await watcher.WhenQueueHandledAsync();

        _logger.Collector.GetSnapshot().Count(record => record.Message.Contains("waiting for the handlers", StringComparison.Ordinal))
            .ShouldBe(1);
    }

    [Fact]
    public async Task StartAndStop_CanBeRepeated_AndAreLogged()
    {
        await using var watcher = Simulated(new FileWatcher(Options(o => o.Name = "inbox"), _time, _logger));

        watcher.Start();
        watcher.Start();
        watcher.IsRunning.ShouldBeTrue();
        watcher.Stop();
        watcher.Stop();
        watcher.IsRunning.ShouldBeFalse();
        watcher.Start();
        watcher.IsRunning.ShouldBeTrue();

        var messages = _logger.Collector.GetSnapshot().Select(record => record.Message).ToList();
        messages.Count(message => message.StartsWith("File watcher inbox started", StringComparison.Ordinal)).ShouldBe(2);
        messages.Count(message => message == "File watcher inbox stopped").ShouldBe(1);
    }

    [Fact]
    public async Task Dispose_StopsTheWatcher_AndStartThenThrows()
    {
        var watcher = Simulated(new FileWatcher(Options(), _time, _logger));
        watcher.Start();

        watcher.Dispose();
        watcher.Dispose();
        await watcher.DisposeAsync();

        watcher.IsRunning.ShouldBeFalse();
        Should.NotThrow(watcher.Stop);
        Should.Throw<ObjectDisposedException>(watcher.Start);
        watcher.OnWatcherEvent(Event(WatcherChangeTypes.Created, "late.txt"));
        await watcher.WhenQueueHandledAsync();
    }

    [Fact]
    public async Task Start_ThrowsWhenTheDirectoryWasDeleted_AndStaysStopped()
    {
        var directory = Path.Combine(_folder.Path, "gone");
        Directory.CreateDirectory(directory);
        await using var watcher = Simulated(new FileWatcher(new FileWatcherOptions { Path = directory }, _time, _logger));
        Directory.Delete(directory);

        Should.Throw<FileNotFoundException>(watcher.Start);

        watcher.IsRunning.ShouldBeFalse();
    }

    [Theory]
    [InlineData(ExistingFilesReport.Together, 1)]
    [InlineData(ExistingFilesReport.OneByOne, 3)]
    [InlineData(ExistingFilesReport.None, 0)]
    public async Task Start_ReportsTheMatchingFilesThatExist(ExistingFilesReport report, int expectedEvents)
    {
        _folder.File("a.csv");
        _folder.File("b.csv");
        _folder.File("notes.txt");
        Directory.CreateDirectory(Path.Combine(_folder.Path, "sub"));
        _folder.File(Path.Combine("sub", "c.csv"));
        var options = Options(o =>
        {
            o.Filters.Add("*.csv");
            o.Filters.Add("a*");
            o.IncludeSubdirectories = true;
            o.ReportExistingFiles = report;
        });
        await using var watcher = Simulated(new FileWatcher(options, _time, _logger));
        var events = new List<IReadOnlyList<string>>();
        watcher.ExistingFilesFound += (_, e) => events.Add(e.Paths);

        watcher.Start();
        await watcher.WhenQueueHandledAsync();

        events.Count.ShouldBe(expectedEvents);
        events.SelectMany(paths => paths).Select(path => Path.GetRelativePath(_folder.Path, path)).Order()
            .ShouldBe(expectedEvents == 0 ? [] : ["a.csv", "b.csv", Path.Combine("sub", "c.csv")]);
    }

    [Fact]
    public async Task Start_ReportsOnlyTheTopDirectory_UnlessSubdirectoriesAreIncluded()
    {
        _folder.File("top.csv");
        Directory.CreateDirectory(Path.Combine(_folder.Path, "sub"));
        _folder.File(Path.Combine("sub", "nested.csv"));
        await using var watcher = Simulated(new FileWatcher(Options(o => o.ReportExistingFiles = ExistingFilesReport.Together), _time, _logger));
        IReadOnlyList<string>? found = null;
        watcher.ExistingFilesFound += (_, e) => found = e.Paths;

        watcher.Start();
        await watcher.WhenQueueHandledAsync();

        found.ShouldNotBeNull().Select(Path.GetFileName).ShouldBe(["top.csv"]);
    }

    [Fact]
    public async Task Start_StopsReportingExistingFilesOnceStopped()
    {
        _folder.File("1.txt");
        _folder.File("2.txt");
        _folder.File("3.txt");
        await using var watcher = Simulated(new FileWatcher(Options(o => o.ReportExistingFiles = ExistingFilesReport.OneByOne), _time, _logger));
        var reported = 0;
        watcher.ExistingFilesFound += (sender, _) =>
        {
            reported++;
            ((FileWatcher)sender!).Stop();
        };

        watcher.Start();
        await watcher.WhenQueueHandledAsync();

        reported.ShouldBe(1);
    }

    [Fact]
    public void Options_BindFromConfiguration()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Watchers:0:Name"] = "inbox",
            ["Watchers:0:Path"] = _folder.Path,
            ["Watchers:0:Filters:0"] = "*.csv",
            ["Watchers:0:Filters:1"] = "*.xml",
            ["Watchers:0:IncludeSubdirectories"] = "true",
            ["Watchers:0:DuplicateEventWindow"] = "00:00:00.250",
            ["Watchers:0:ReportExistingFiles"] = "OneByOne",
            ["Watchers:0:ReportReadyFiles"] = "true",
            ["Watchers:0:ReadyQuietPeriod"] = "00:00:02",
            ["Watchers:0:RecoveryInterval"] = "00:00:30",
            ["Watchers:0:RescanAfterEventLoss"] = "false",
            ["Watchers:0:NotifyFilter"] = "FileName, Size",
            ["Watchers:0:MaxPendingChanges"] = "5000",
            ["Watchers:1:Path"] = _folder.Path,
        }).Build();

        var options = configuration.GetSection("Watchers").Get<List<FileWatcherOptions>>().ShouldNotBeNull();

        options.Count.ShouldBe(2);
        options[0].Name.ShouldBe("inbox");
        options[0].Filters.ShouldBe(["*.csv", "*.xml"]);
        options[0].IncludeSubdirectories.ShouldBeTrue();
        options[0].DuplicateEventWindow.ShouldBe(TimeSpan.FromMilliseconds(250));
        options[0].ReportExistingFiles.ShouldBe(ExistingFilesReport.OneByOne);
        options[0].ReportReadyFiles.ShouldBeTrue();
        options[0].ReadyQuietPeriod.ShouldBe(TimeSpan.FromSeconds(2));
        options[0].RecoveryInterval.ShouldBe(TimeSpan.FromSeconds(30));
        options[0].RescanAfterEventLoss.ShouldBeFalse();
        options[0].NotifyFilter.ShouldBe(NotifyFilters.FileName | NotifyFilters.Size);
        options[0].MaxPendingChanges.ShouldBe(5000);
        options[1].Filters.ShouldBeEmpty();
        options[1].MaxPendingChanges.ShouldBe(100_000);
        options[1].DuplicateEventWindow.ShouldBe(TimeSpan.FromMilliseconds(100));
        options[1].RescanAfterEventLoss.ShouldBeTrue();
        using var watcher = Simulated(new FileWatcher(options[0], _time, _logger));
    }

    // Only the simulated events of each test reach the watcher, so results do not depend on timing.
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
