using System.Collections.Concurrent;
using Microsoft.Extensions.Logging.Testing;
using Microsoft.Extensions.Time.Testing;
using Viga.IO.FileSystem;

namespace Viga.IO.Tests.FileSystem;

// The limit on queued changes and the warning for network shares.
public sealed class FileWatcherLimitsTests : IDisposable
{
    private readonly TemporaryDirectory _folder = new();
    private readonly FakeTimeProvider _time = new();
    private readonly FakeLogger<FileWatcher> _logger = new();

    public void Dispose() => _folder.Dispose();

    [Fact]
    public void MaxPendingChanges_Defaults_ToOneHundredThousand() =>
        new FileWatcherOptions().MaxPendingChanges.ShouldBe(100_000);

    [Fact]
    public void ANegativeMaxPendingChanges_IsRejected() =>
        Should.Throw<ArgumentException>(() => new FileWatcher(Options(o => o.MaxPendingChanges = -1), _time, _logger));

    [Fact]
    public async Task AFullQueue_DropsNewChanges_ThenRaisesErrorAndListsTheDirectory()
    {
        await using var watcher = Simulated(new FileWatcher(Options(o =>
        {
            o.MaxPendingChanges = 3;
            o.ReportExistingFiles = ExistingFilesReport.Together;
        }), _time, _logger));
        using var blocker = new Blocker(watcher);
        var errors = new List<Exception>();
        watcher.Error += (_, e) => errors.Add(e.GetException());
        watcher.Start();
        await watcher.WhenQueueHandledAsync();

        await blocker.BlockAsync();
        for (var index = 0; index < 10; index++)
        {
            watcher.OnWatcherEvent(Event(WatcherChangeTypes.Created, $"{index}.txt"));
        }

        blocker.Release();
        await watcher.WhenQueueHandledAsync();

        // The three queued before the limit are reported; the other seven are covered by the listing.
        blocker.Created.ShouldBe(["block.txt", "0.txt", "1.txt", "2.txt"]);
        errors.ShouldHaveSingleItem().ShouldBeOfType<InternalBufferOverflowException>();
        Messages().ShouldContain(message => message.Contains("dropped 7 changes", StringComparison.Ordinal));
        Messages().Count(message => message.Contains("(EventLoss)", StringComparison.Ordinal)).ShouldBe(1);

        // Once the queue has room again, changes are queued again.
        watcher.OnWatcherEvent(Event(WatcherChangeTypes.Created, "after.txt"));
        await watcher.WhenQueueHandledAsync();
        blocker.Created[^1].ShouldBe("after.txt");
        errors.Count.ShouldBe(1);
    }

    [Fact]
    public async Task AFullQueue_IsLoggedOnce_WhileChangesAreDropped()
    {
        await using var watcher = Simulated(new FileWatcher(Options(o => o.MaxPendingChanges = 2), _time, _logger));
        using var blocker = new Blocker(watcher);
        watcher.Start();

        await blocker.BlockAsync();
        for (var index = 0; index < 20; index++)
        {
            watcher.OnWatcherEvent(Event(WatcherChangeTypes.Created, $"{index}.txt"));
        }

        Messages().Count(message => message.Contains("new changes are dropped", StringComparison.Ordinal)).ShouldBe(1);
        blocker.Release();
        await watcher.WhenQueueHandledAsync();
    }

    [Fact]
    public async Task WithoutReportOptions_AFullQueue_RaisesErrorWithoutListing()
    {
        await using var watcher = Simulated(new FileWatcher(Options(o => o.MaxPendingChanges = 2), _time, _logger));
        using var blocker = new Blocker(watcher);
        var errors = 0;
        watcher.Error += (_, _) => errors++;
        watcher.Start();

        await blocker.BlockAsync();
        for (var index = 0; index < 5; index++)
        {
            watcher.OnWatcherEvent(Event(WatcherChangeTypes.Created, $"{index}.txt"));
        }

        blocker.Release();
        await watcher.WhenQueueHandledAsync();

        errors.ShouldBe(1);
        Messages().ShouldNotContain(message => message.Contains("listed", StringComparison.Ordinal));
        blocker.Created.Count.ShouldBe(3);
    }

    [Fact]
    public async Task WithoutRescanAfterEventLoss_AFullQueue_RaisesErrorWithoutListing()
    {
        await using var watcher = Simulated(new FileWatcher(Options(o =>
        {
            o.MaxPendingChanges = 2;
            o.ReportExistingFiles = ExistingFilesReport.Together;
            o.RescanAfterEventLoss = false;
        }), _time, _logger));
        using var blocker = new Blocker(watcher);
        var errors = 0;
        watcher.Error += (_, _) => errors++;
        watcher.Start();
        await watcher.WhenQueueHandledAsync();

        await blocker.BlockAsync();
        for (var index = 0; index < 5; index++)
        {
            watcher.OnWatcherEvent(Event(WatcherChangeTypes.Created, $"{index}.txt"));
        }

        blocker.Release();
        await watcher.WhenQueueHandledAsync();

        errors.ShouldBe(1);
        Messages().ShouldNotContain(message => message.Contains("(EventLoss)", StringComparison.Ordinal));
    }

    [Fact]
    public async Task AZeroMaxPendingChanges_NeverDropsChanges()
    {
        await using var watcher = Simulated(new FileWatcher(Options(o => o.MaxPendingChanges = 0), _time, _logger));
        using var blocker = new Blocker(watcher);
        var errors = 0;
        watcher.Error += (_, _) => errors++;
        watcher.Start();

        await blocker.BlockAsync();
        for (var index = 0; index < 50; index++)
        {
            watcher.OnWatcherEvent(Event(WatcherChangeTypes.Created, $"{index}.txt"));
        }

        blocker.Release();
        await watcher.WhenQueueHandledAsync();

        blocker.Created.Count.ShouldBe(51);
        errors.ShouldBe(0);
    }

    [Fact]
    public async Task AStopWhileDropping_DoesNotKeepDroppingInTheNextRun()
    {
        await using var watcher = Simulated(new FileWatcher(Options(o => o.MaxPendingChanges = 2), _time, _logger));
        using var blocker = new Blocker(watcher);
        var errors = 0;
        watcher.Error += (_, _) => errors++;
        watcher.Start();

        await blocker.BlockAsync();
        for (var index = 0; index < 5; index++)
        {
            watcher.OnWatcherEvent(Event(WatcherChangeTypes.Created, $"{index}.txt"));
        }

        watcher.Stop();
        blocker.Release();
        await watcher.WhenQueueHandledAsync();
        watcher.Start();
        watcher.OnWatcherEvent(Event(WatcherChangeTypes.Created, "next.txt"));
        await watcher.WhenQueueHandledAsync();

        blocker.Created[^1].ShouldBe("next.txt");
        errors.ShouldBe(0);

        // The changes dropped in the stopped run do not count in the next one.
        await blocker.BlockAsync();
        for (var index = 0; index < 4; index++)
        {
            watcher.OnWatcherEvent(Event(WatcherChangeTypes.Created, $"again-{index}.txt"));
        }

        blocker.Release();
        await watcher.WhenQueueHandledAsync();
        errors.ShouldBe(1);
        Messages().ShouldContain(message => message.Contains("dropped 2 changes", StringComparison.Ordinal));
    }

    [Fact]
    public async Task AQueueThatFillsUpAsTheRunStops_DoesNotMakeTheNextRunDropChanges()
    {
        await using var watcher = Simulated(new FileWatcher(Options(o => o.MaxPendingChanges = 1), _time, _logger));
        using var blocker = new Blocker(watcher);
        var errors = 0;
        watcher.Error += (_, _) => errors++;
        watcher.Start();
        await blocker.BlockAsync();
        watcher.OnWatcherEvent(Event(WatcherChangeTypes.Created, "queued.txt"));

        // This change fills the queue, but the run stops and a new one starts after its generation was read.
        watcher.AfterGenerationRead = () =>
        {
            watcher.AfterGenerationRead = null;
            watcher.Stop();
            watcher.Start();
        };
        watcher.OnWatcherEvent(Event(WatcherChangeTypes.Created, "late.txt"));
        blocker.Release();
        await watcher.WhenQueueHandledAsync();

        watcher.OnWatcherEvent(Event(WatcherChangeTypes.Created, "next.txt"));
        await watcher.WhenQueueHandledAsync();

        blocker.Created[^1].ShouldBe("next.txt");
        errors.ShouldBe(0);
    }

    [Fact]
    public async Task AfterOverflowsFromManyThreads_TheQueueAcceptsChangesAgain()
    {
        const int max = 8;
        await using var watcher = Simulated(new FileWatcher(Options(o => o.MaxPendingChanges = max), _time, _logger));
        using var blocker = new Blocker(watcher);
        var errors = 0;
        watcher.Error += (_, _) => Interlocked.Increment(ref errors);
        watcher.Start();

        for (var round = 0; round < 20; round++)
        {
            await blocker.BlockAsync();
            await Parallel.ForAsync(0, 200, (index, _) =>
            {
                watcher.OnWatcherEvent(Event(WatcherChangeTypes.Changed, $"{round}-{index}.txt"));
                return ValueTask.CompletedTask;
            });
            blocker.Release();
            await watcher.WhenQueueHandledAsync();
        }

        errors.ShouldBe(20);

        // The counters are back to zero: a full queue's worth of changes is accepted without a loss.
        await blocker.BlockAsync();
        for (var index = 0; index < max; index++)
        {
            watcher.OnWatcherEvent(Event(WatcherChangeTypes.Created, $"last-{index}.txt"));
        }

        blocker.Release();
        await watcher.WhenQueueHandledAsync();
        blocker.Created.Count(name => name.StartsWith("last-", StringComparison.Ordinal)).ShouldBe(max);
        errors.ShouldBe(20);
    }

    [Fact]
    public async Task WithSlowHandlersAndASmallLimit_EveryRealFileIsStillReported()
    {
        const int count = 1500;
        var reported = new ConcurrentDictionary<string, byte>(StringComparer.OrdinalIgnoreCase);
        await using var watcher = new FileWatcher(Options(o =>
        {
            o.MaxPendingChanges = 20;
            o.ReportExistingFiles = ExistingFilesReport.OneByOne;
            o.InternalBufferSize = 65536;
        }), TimeProvider.System, _logger);
        watcher.Created += (_, e) =>
        {
            reported.TryAdd(e.FullPath, 0);
            Thread.Sleep(1);
        };
        watcher.ExistingFilesFound += (_, e) =>
        {
            foreach (var path in e.Paths)
            {
                reported.TryAdd(path, 0);
            }
        };
        watcher.Start();
        await watcher.WhenQueueHandledAsync();

        for (var index = 0; index < count; index++)
        {
            await File.WriteAllTextAsync(Path.Combine(_folder.Path, $"{index}.txt"), "x", TestContext.Current.CancellationToken);
        }

        var deadline = DateTime.UtcNow.AddSeconds(60);
        while (reported.Count < count && DateTime.UtcNow < deadline)
        {
            await watcher.WhenQueueHandledAsync();
            await Task.Delay(50, TestContext.Current.CancellationToken);
        }

        reported.Count.ShouldBe(count);
        Messages().ShouldContain(message => message.Contains("new changes are dropped", StringComparison.Ordinal));
    }

    [Fact]
    public async Task AWatcherOnANetworkShare_WarnsOncePerRun_WhenNoPeriodicListingIsSet()
    {
        await using var watcher = Simulated(new FileWatcher(Options(), _time, _logger));
        watcher.IsNetworkPath = _ => true;

        watcher.Start();
        watcher.Stop();
        watcher.Start();

        Messages().Count(message => message.Contains("network share", StringComparison.Ordinal)).ShouldBe(2);
    }

    [Fact]
    public async Task AWatcherOnANetworkShare_DoesNotWarn_WithPeriodicListings()
    {
        await using var watcher = Simulated(new FileWatcher(Options(o =>
        {
            o.ReportExistingFiles = ExistingFilesReport.Together;
            o.PeriodicRescanInterval = TimeSpan.FromMinutes(5);
        }), _time, _logger));
        watcher.IsNetworkPath = _ => true;

        watcher.Start();
        await watcher.WhenQueueHandledAsync();

        Messages().ShouldNotContain(message => message.Contains("network share", StringComparison.Ordinal));
    }

    [Fact]
    public async Task AWatcherOnALocalDirectory_DoesNotWarn()
    {
        await using var watcher = Simulated(new FileWatcher(Options(), _time, _logger));

        watcher.Start();

        Messages().ShouldNotContain(message => message.Contains("network share", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(@"\\server\share\inbox", true)]
    [InlineData(@"\\?\UNC\server\share\inbox", true)]
    [InlineData(@"\\.\UNC\server\share\inbox", true)]
    [InlineData(@"\\?\Z:\inbox", true)]
    [InlineData(@"Z:\inbox", true)]
    [InlineData(@"z:\inbox", true)]
    [InlineData(@"C:\inbox", false)]
    [InlineData("/mnt/share", true)]
    [InlineData("/mnt/share/inbox", true)]
    [InlineData("/mnt/shared/inbox", false)]
    [InlineData("/home/user", false)]
    [InlineData("/mnt/share/local/inbox", false)]
    public void IsOnNetworkDrive_UsesTheDeepestDriveThatContainsThePath(string path, bool expected)
    {
        // Deepest first, so taking the last drive that matches would give a wrong answer.
        (string Root, DriveType Type)[] drives =
        [
            ("/mnt/share/local/", DriveType.Fixed),
            ("/mnt/share", DriveType.Network),
            ("/", DriveType.Fixed),
            (@"Z:\", DriveType.Network),
            (@"C:\", DriveType.Fixed),
        ];

        FileWatcher.IsOnNetworkDrive(path, drives, ignoreCase: path.Contains('\\', StringComparison.Ordinal))
            .ShouldBe(expected);
    }

    private List<string> Messages() => [.. _logger.Collector.GetSnapshot().Select(record => record.Message)];

    private static FileWatcher Simulated(FileWatcher watcher)
    {
        watcher.IgnoreSystemEvents = true;
        return watcher;
    }

    private FileWatcherOptions Options(Action<FileWatcherOptions>? configure = null)
    {
        var options = new FileWatcherOptions { Path = _folder.Path, DuplicateEventWindow = TimeSpan.Zero };
        configure?.Invoke(options);
        return options;
    }

    private FileSystemEventArgs Event(WatcherChangeTypes type, string name) => new(type, _folder.Path, name);

    // Holds the queue in a Created handler for "block.txt", so changes pile up behind it. Each block after the first
    // uses a new name, "block1.txt" and so on: a second Created for the same file would be dropped as a repeat.
    private sealed class Blocker : IDisposable
    {
        private readonly FileWatcher _watcher;
        private readonly SemaphoreSlim _entered = new(0);
        private readonly SemaphoreSlim _release = new(0);
        private int _blocks;

        public Blocker(FileWatcher watcher)
        {
            _watcher = watcher;
            watcher.Created += (_, e) =>
            {
                lock (Created)
                {
                    Created.Add(e.Name ?? string.Empty);
                }

                if (e.Name?.StartsWith("block", StringComparison.Ordinal) == true)
                {
                    _entered.Release();
                    _release.Wait(TimeSpan.FromSeconds(30));
                }
            };
        }

        public List<string> Created { get; } = [];

        // Returns once the handler is holding the queue, so the next changes are all queued behind it.
        public async Task BlockAsync()
        {
            var name = _blocks++ == 0 ? "block.txt" : $"block{_blocks - 1}.txt";
            _watcher.OnWatcherEvent(new FileSystemEventArgs(WatcherChangeTypes.Created, _watcher.Path, name));
            (await _entered.WaitAsync(TimeSpan.FromSeconds(30))).ShouldBeTrue();
        }

        public void Release() => _release.Release();

        public void Dispose()
        {
            _release.Release();
            _entered.Dispose();
            _release.Dispose();
        }
    }
}
