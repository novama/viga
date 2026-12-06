using System.Collections;
using System.Diagnostics;
using System.Reflection;
using Microsoft.Extensions.Logging.Testing;
using Microsoft.Extensions.Time.Testing;
using Viga.IO.FileSystem;

namespace Viga.IO.Tests.FileSystem;

// Review: each test states the behavior the documentation promises; a failing test is a defect.
public sealed class FileWatcherReviewTests : IDisposable
{
    private static readonly AsyncLocal<string?> Ambient = new();

    private readonly TemporaryDirectory _folder = new();
    private readonly FakeTimeProvider _time = new();
    private readonly FakeLogger<FileWatcher> _logger = new();

    public void Dispose() => _folder.Dispose();

    [Fact]
    public async Task R01_DuplicateFilter_KeepsACreatedThatFollowsADelete()
    {
        await using var watcher = Simulated(new FileWatcher(Options(), _time, _logger));
        var raised = new List<string>();
        watcher.Created += (_, e) => raised.Add("Created " + e.Name);
        watcher.Deleted += (_, e) => raised.Add("Deleted " + e.Name);
        watcher.Start();

        // Within 100 ms: the file is created, deleted and created again; it exists at the end.
        watcher.OnWatcherEvent(Event(WatcherChangeTypes.Created, "a.txt"));
        watcher.OnWatcherEvent(Event(WatcherChangeTypes.Deleted, "a.txt"));
        watcher.OnWatcherEvent(Event(WatcherChangeTypes.Created, "a.txt"));
        await watcher.WhenQueueHandledAsync();

        raised.ShouldBe(["Created a.txt", "Deleted a.txt", "Created a.txt"]);
    }

    [Fact]
    public async Task R02_DuplicateFilter_KeepsTwoRenamesFromDifferentFiles()
    {
        await using var watcher = Simulated(new FileWatcher(Options(), _time, _logger));
        var raised = new List<string>();
        watcher.Renamed += (_, e) => raised.Add($"{e.OldName}->{e.Name}");
        watcher.Start();

        // Two atomic replacements of x.csv within 100 ms.
        watcher.OnWatcherEvent(new RenamedEventArgs(WatcherChangeTypes.Renamed, _folder.Path, "x.csv", "1.tmp"));
        watcher.OnWatcherEvent(new RenamedEventArgs(WatcherChangeTypes.Renamed, _folder.Path, "x.csv", "2.tmp"));
        await watcher.WhenQueueHandledAsync();

        raised.ShouldBe(["1.tmp->x.csv", "2.tmp->x.csv"]);
    }

    [Fact]
    public async Task R03_FileReady_IsNotRaisedForAFileRenamedOutOfTheFilters()
    {
        await using var watcher = Simulated(new FileWatcher(Options(o =>
        {
            o.Filters.Add("*.csv");
            o.ReportReadyFiles = true;
        }), _time, _logger));
        var ready = new List<string>();
        watcher.FileReady += (_, e) => ready.Add(Path.GetFileName(e.FullPath));
        watcher.Start();
        await watcher.WhenQueueHandledAsync();

        // The system raises Renamed when the old or the new name matches a filter.
        _folder.File("x.bak");
        watcher.OnWatcherEvent(new RenamedEventArgs(WatcherChangeTypes.Renamed, _folder.Path, "x.bak", "x.csv"));
        _time.Advance(TimeSpan.FromSeconds(1));
        await watcher.WhenQueueHandledAsync();

        ready.ShouldBeEmpty();
    }

    [Fact]
    public async Task R04_Stop_DoesNotWaitForTheCancellationPathOfTheRunningHandler()
    {
        await using var watcher = Simulated(new FileWatcher(Options(), _time, _logger));
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var cleanupThread = 0;
        var callerThread = 0;
        var stopReturned = 0;
        var cleanupInsideStop = false;
        using var subscription = watcher.Subscribe(async (_, cancellationToken) =>
        {
            started.TrySetResult();
            try
            {
                // Waiting for something with Task.WaitAsync, or a TaskCompletionSource canceled through the token.
                await new TaskCompletionSource().Task.WaitAsync(cancellationToken);
            }
            catch (OperationCanceledException)
            {
                cleanupThread = Environment.CurrentManagedThreadId;
                cleanupInsideStop = cleanupThread == Volatile.Read(ref callerThread) && Volatile.Read(ref stopReturned) == 0;
                Thread.Sleep(1_000); // Synchronous cleanup, such as deleting a partial output file.
            }
        });
        watcher.Start();
        watcher.OnWatcherEvent(Event(WatcherChangeTypes.Created, "a.txt"));
        await started.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);

        // Called from a thread without a SynchronizationContext, as in a console app, a service or ASP.NET Core.
        var elapsed = await Task.Run(() =>
        {
            Volatile.Write(ref callerThread, Environment.CurrentManagedThreadId);
            var stopwatch = Stopwatch.StartNew();
            watcher.Stop();
            Volatile.Write(ref stopReturned, 1);
            return stopwatch.Elapsed;
        }, TestContext.Current.CancellationToken);
        await Task.Delay(100, TestContext.Current.CancellationToken);

        // The cleanup may run on the same pool thread later, once Stop has returned; never inside Stop.
        cleanupInsideStop.ShouldBeFalse("the handler continued on the thread that called Stop, inside Stop");
        elapsed.ShouldBeLessThan(TimeSpan.FromMilliseconds(500));
    }

    [Fact]
    public async Task R05_Stop_DoesNotDeadlockWhenTheCallerHoldsAGateTheHandlerNeedsOnCancellation()
    {
        await using var watcher = Simulated(new FileWatcher(Options(), _time, _logger));
        using var gate = new SemaphoreSlim(1, 1);
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var subscription = watcher.Subscribe(async (_, cancellationToken) =>
        {
            started.TrySetResult();
            try
            {
                // Waiting for something with Task.WaitAsync, or a TaskCompletionSource canceled through the token.
                await new TaskCompletionSource().Task.WaitAsync(cancellationToken);
            }
            catch (OperationCanceledException)
            {
                gate.Wait(CancellationToken.None); // Record "canceled" in shared state.
                gate.Release();
            }
        });
        watcher.Start();
        watcher.OnWatcherEvent(Event(WatcherChangeTypes.Created, "a.txt"));
        await started.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);

        using var stopped = new ManualResetEventSlim();
        var thread = new Thread(() =>
        {
            try
            {
                gate.Wait();
                watcher.Stop();
                gate.Release();
            }
            catch (Exception)
            {
                // Only the timing matters.
            }

            stopped.Set();
        });
        thread.Start();
        var finished = stopped.Wait(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        if (!finished)
        {
            gate.Release(); // Unblock the deadlock so the test ends.
        }

        finished.ShouldBeTrue("Stop() never returned: the handler ran inline on the Stop caller and waited for the caller's gate");
    }

    [Fact]
    public async Task R06_Stop_DoesNotThrowWhenAHandlerTokenCallbackThrows()
    {
        await using var watcher = Simulated(new FileWatcher(Options(), _time, _logger));
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var subscription = watcher.Subscribe(async (change, cancellationToken) =>
        {
            // Such as cancellationToken.Register(() => process.Kill()) where Kill throws.
            _ = cancellationToken.Register(() => throw new InvalidOperationException("callback"));
            started.TrySetResult();
            await Task.Delay(TimeSpan.FromSeconds(1), CancellationToken.None);
        });
        watcher.Start();
        watcher.OnWatcherEvent(Event(WatcherChangeTypes.Created, "a.txt"));
        await started.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);

        Should.NotThrow(watcher.Stop);
    }

    [Fact]
    public async Task R07_Dispose_DisposesEvenWhenAHandlerTokenCallbackThrows()
    {
        var watcher = Simulated(new FileWatcher(Options(), _time, _logger));
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var subscription = watcher.Subscribe(async (change, cancellationToken) =>
        {
            _ = cancellationToken.Register(() => throw new InvalidOperationException("callback"));
            started.TrySetResult();
            await Task.Delay(TimeSpan.FromSeconds(1), CancellationToken.None);
        });
        watcher.Start();
        watcher.OnWatcherEvent(Event(WatcherChangeTypes.Created, "a.txt"));
        await started.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);

        var thrown = Record.Exception(watcher.Dispose);

        Should.Throw<ObjectDisposedException>(watcher.Start, $"Dispose threw {thrown?.GetType().Name} and left the watcher undisposed");
        watcher.Dispose();
    }

    [Fact]
    public async Task R08_Handlers_DoNotInheritTheAmbientContextOfTheConstructorCaller()
    {
        Ambient.Value = "request-42";
        using var activity = new Activity("http-request").Start();
        var watcher = Simulated(new FileWatcher(Options(), _time, _logger));
        activity.Stop();
        Ambient.Value = null;
        await using var _ = watcher;
        string? seenAmbient = null;
        string? seenActivity = null;
        watcher.Created += (_, _) =>
        {
            seenAmbient = Ambient.Value;
            seenActivity = Activity.Current?.OperationName;
        };
        watcher.Start();

        watcher.OnWatcherEvent(Event(WatcherChangeTypes.Created, "a.txt"));
        await watcher.WhenQueueHandledAsync();

        $"{seenAmbient}|{seenActivity}".ShouldBe("|");
    }

    [Fact]
    public async Task R09_PeriodicRescans_DoNotPileUpWhileHandlersAreBusy()
    {
        await using var watcher = Simulated(new FileWatcher(Options(o =>
        {
            o.ReportExistingFiles = ExistingFilesReport.Together;
            o.PeriodicRescanInterval = TimeSpan.FromMinutes(1);
        }), _time, _logger));
        using var release = new ManualResetEventSlim();
        var busy = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        watcher.Created += (_, _) =>
        {
            busy.TrySetResult();
            release.Wait(TimeSpan.FromSeconds(30));
        };
        watcher.Start();
        await watcher.WhenQueueHandledAsync();
        watcher.OnWatcherEvent(Event(WatcherChangeTypes.Created, "slow.txt"));
        await busy.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);

        for (var minute = 0; minute < 30; minute++)
        {
            _time.Advance(TimeSpan.FromMinutes(1));
        }

        release.Set();
        await watcher.WhenQueueHandledAsync();

        _logger.Collector.GetSnapshot().Count(record => record.Message.Contains("(Periodic)", StringComparison.Ordinal))
            .ShouldBeLessThanOrEqualTo(2);
    }

    [Fact]
    public async Task R10_FileReady_IsRaisedOnceForAFileThatDidNotChangeBetweenTwoReports()
    {
        var path = _folder.File("data.csv", "content");
        await using var watcher = Simulated(new FileWatcher(Options(o => o.ReportReadyFiles = true), _time, _logger));
        var ready = new List<string>();
        using var release = new ManualResetEventSlim();
        var busy = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        watcher.FileReady += (_, e) => ready.Add(Path.GetFileName(e.FullPath));
        watcher.Created += (_, _) =>
        {
            busy.TrySetResult();
            release.Wait(TimeSpan.FromSeconds(30));
        };
        watcher.Start();
        await watcher.WhenQueueHandledAsync();
        _time.Advance(TimeSpan.FromSeconds(1));
        await watcher.WhenQueueHandledAsync();
        ready.Clear();

        // A slow handler keeps the queue busy while the file is written twice, a second apart.
        watcher.OnWatcherEvent(Event(WatcherChangeTypes.Created, "other.txt"));
        await busy.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        File.AppendAllText(path, " more");
        watcher.OnWatcherEvent(Event(WatcherChangeTypes.Changed, "data.csv"));
        _time.Advance(TimeSpan.FromSeconds(1));
        File.AppendAllText(path, " and more");
        watcher.OnWatcherEvent(Event(WatcherChangeTypes.Changed, "data.csv"));
        _time.Advance(TimeSpan.FromSeconds(1));
        release.Set();
        await watcher.WhenQueueHandledAsync();

        ready.ShouldBe(["data.csv"]);
        File.Exists(path).ShouldBeTrue();
    }

    [Fact]
    public async Task R11_TheListingSnapshot_IsNotKeptWhenPeriodicRescansAreOff()
    {
        for (var index = 0; index < 2_000; index++)
        {
            _folder.File($"{index}.txt");
        }

        await using var watcher = Simulated(new FileWatcher(Options(o => o.ReportExistingFiles = ExistingFilesReport.Together), _time, _logger));
        watcher.Start();
        await watcher.WhenQueueHandledAsync();

        var snapshot = (IDictionary)typeof(FileWatcher).GetField("_snapshot", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(watcher)!;
        snapshot.Count.ShouldBe(0);
    }

    // R12, R13 and S09: an interval a timer cannot take made Start throw half-way or every change be dropped; such
    // intervals are now refused when the watcher is created.
    [Fact]
    public void R12_Constructor_RejectsIntervalsTheTimersCannotTake()
    {
        foreach (var configure in new Action<FileWatcherOptions>[]
                 {
                     o => o.PeriodicRescanInterval = TimeSpan.FromDays(60),
                     o => o.ReadyQuietPeriod = TimeSpan.FromDays(60),
                     o => o.RecoveryInterval = TimeSpan.FromDays(60),
                 })
        {
            Should.Throw<ArgumentException>(() => Simulated(new FileWatcher(Options(o =>
            {
                o.ReportExistingFiles = ExistingFilesReport.Together;
                o.ReportReadyFiles = true;
                configure(o);
            }), TimeProvider.System, _logger)).Dispose()).ParamName.ShouldBe("options");
        }

        Should.NotThrow(() => Simulated(new FileWatcher(Options(o =>
        {
            o.ReportExistingFiles = ExistingFilesReport.Together;
            o.PeriodicRescanInterval = TimeSpan.FromDays(49);
        }), TimeProvider.System, _logger)).Dispose());
    }

    [Fact]
    public async Task R14_DisposeRacingWithStart_NeverLeavesARunningDisposedWatcher()
    {
        var leaks = 0;
        var budget = Stopwatch.StartNew();
        for (var attempt = 0; attempt < 300 && !Exhausted(budget, attempt); attempt++)
        {
            var watcher = Simulated(new FileWatcher(Options(o =>
            {
                o.ReportExistingFiles = ExistingFilesReport.Together;
                o.PeriodicRescanInterval = TimeSpan.FromMinutes(1);
            }), TimeProvider.System, _logger));
            watcher.Start();
            var disposed = 0;
            var starter = Task.Run(() =>
            {
                while (Volatile.Read(ref disposed) == 0)
                {
                    try
                    {
                        watcher.Start();
                    }
                    catch (ObjectDisposedException)
                    {
                        return;
                    }
                }
            }, TestContext.Current.CancellationToken);
            Thread.Sleep(1);
            watcher.Dispose();
            Volatile.Write(ref disposed, 1);
            await starter;
            if (watcher.IsRunning)
            {
                leaks++;
            }
        }

        leaks.ShouldBe(0);
    }

    [Fact]
    public async Task R15_AnItemOfAnEarlierRun_NeverGetsTheLiveTokenOfALaterRun()
    {
        await using var watcher = Simulated(new FileWatcher(Options(o => o.DuplicateEventWindow = TimeSpan.Zero), _time, _logger));
        // Stop cancels on a thread-pool thread, so a handler of a stopped run can see its own token uncanceled for a
        // moment. The defect is a token of another run: each token must belong to the items of one run only.
        var tokenRuns = new System.Collections.Concurrent.ConcurrentDictionary<CancellationToken, int>();
        var violations = 0;
        var delivered = 0;
        using var subscription = watcher.Subscribe((change, cancellationToken) =>
        {
            var itemRun = int.Parse(Path.GetFileNameWithoutExtension(change.FullPath).Split('-')[0], System.Globalization.CultureInfo.InvariantCulture);
            Interlocked.Increment(ref delivered);
            if (tokenRuns.GetOrAdd(cancellationToken, itemRun) != itemRun)
            {
                Interlocked.Increment(ref violations);
            }

            return Task.CompletedTask;
        });

        var budget = Stopwatch.StartNew();
        for (var current = 1; current <= 20_000 && !Exhausted(budget, current); current++)
        {
            watcher.Start();
            for (var index = 0; index < 3; index++)
            {
                watcher.OnWatcherEvent(Event(WatcherChangeTypes.Created, $"{current}-{index}.txt"));
            }

            watcher.Stop();
        }

        await watcher.WhenQueueHandledAsync();
        violations.ShouldBe(0, $"delivered {delivered}");
    }

    // R16 found that DisposeAsync does not wait when called from work a handler started. Waiting there never ends
    // if the handler waits for that work, and the watcher cannot tell, so the behavior stays and is documented;
    // this test pins it down: no deadlock, even when the handler awaits the disposal.
    [Fact]
    public async Task R16_DisposeAsync_FromWorkAHandlerAwaits_DoesNotDeadlock()
    {
        var watcher = Simulated(new FileWatcher(Options(), _time, _logger));
        var finished = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var subscription = watcher.Subscribe(async (_, _) =>
        {
            await Task.Run(async () => await watcher.DisposeAsync(), CancellationToken.None);
            finished.TrySetResult();
        });
        watcher.Start();
        watcher.OnWatcherEvent(Event(WatcherChangeTypes.Created, "a.txt"));

        await finished.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        watcher.IsRunning.ShouldBeFalse();
    }

    [Fact]
    public void R17_Constructor_RejectsAnUndefinedNotifyFilterLikeTheOtherSettings()
    {
        var exception = Should.Throw<ArgumentException>(() => Simulated(new FileWatcher(Options(o => o.NotifyFilter = (NotifyFilters)0x10000), _time, _logger)).Dispose());
        exception.ParamName.ShouldBe("options", $"{exception.GetType().Name}: {exception.Message}");
    }

    [Fact]
    public async Task R18_FileReady_IsNotRaisedAfterStop_WhenStopLandsDuringTheStartListing()
    {
        for (var index = 0; index < 3_000; index++)
        {
            _folder.File($"{index}.csv");
        }

        await using var watcher = Simulated(new FileWatcher(Options(o =>
        {
            o.ReportReadyFiles = true;
            o.ReadyQuietPeriod = TimeSpan.FromMilliseconds(20);
        }), TimeProvider.System, _logger));
        var stopped = 0;
        var raisedWhileStopped = 0;
        watcher.FileReady += (_, _) =>
        {
            if (Volatile.Read(ref stopped) == 1)
            {
                Interlocked.Increment(ref raisedWhileStopped);
            }
        };

        var random = new Random(1);
        for (var attempt = 0; attempt < 20; attempt++)
        {
            Volatile.Write(ref stopped, 0);
            watcher.Start();
            Thread.Sleep(random.Next(0, 8));
            watcher.Stop();
            Volatile.Write(ref stopped, 1);
            await Task.Delay(300, TestContext.Current.CancellationToken);
            await watcher.WhenQueueHandledAsync();
        }

        raisedWhileStopped.ShouldBe(0);
    }

    [Fact]
    public async Task R19_RepeatedOverflows_WhileHandlersAreBusy_ListTheDirectoryOnce()
    {
        for (var index = 0; index < 100; index++)
        {
            _folder.File($"{index}.txt");
        }

        await using var watcher = Simulated(new FileWatcher(Options(o => o.ReportExistingFiles = ExistingFilesReport.OneByOne), _time, _logger));
        var existing = 0;
        using var release = new ManualResetEventSlim();
        var busy = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        watcher.Created += (_, _) =>
        {
            busy.TrySetResult();
            release.Wait(TimeSpan.FromSeconds(30));
        };
        using var subscription = watcher.Subscribe((change, _) =>
        {
            if (change.Kind == FileChangeKind.Existing)
            {
                existing++;
            }

            return Task.CompletedTask;
        });
        watcher.Start();
        await watcher.WhenQueueHandledAsync();
        existing = 0;

        watcher.OnWatcherEvent(Event(WatcherChangeTypes.Created, "burst.txt"));
        await busy.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        for (var overflow = 0; overflow < 10; overflow++)
        {
            watcher.OnWatcherError(new ErrorEventArgs(new InternalBufferOverflowException()));
        }

        release.Set();
        await watcher.WhenQueueHandledAsync();

        existing.ShouldBe(100);
    }

    // Loops that start and stop the system watcher many times end after a time budget, once they have run a minimum.
    // On macOS enabling a FileSystemWatcher takes about 0.1 s, against 0.05 ms on Windows, so the full count would
    // take over an hour there; where a start is cheap the full count fits in the budget.
    private static bool Exhausted(Stopwatch budget, int done) => done >= 20 && budget.Elapsed > TimeSpan.FromSeconds(15);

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
