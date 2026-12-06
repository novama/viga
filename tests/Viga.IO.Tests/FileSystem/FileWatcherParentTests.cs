using Microsoft.Extensions.Logging.Testing;
using Microsoft.Extensions.Time.Testing;
using Viga.IO.FileSystem;

namespace Viga.IO.Tests.FileSystem;

// The watched directory deleted, moved or replaced: Linux reports nothing for it, and Windows nothing for a move, so the
// watcher also watches the parent directory.
public sealed class FileWatcherParentTests : IDisposable
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(20);

    private readonly TemporaryDirectory _folder = new();
    private readonly FakeTimeProvider _time = new();
    private readonly FakeLogger<FileWatcher> _logger = new();

    public void Dispose() => _folder.Dispose();

    [Theory]
    [InlineData(WatcherChangeTypes.Deleted)]
    [InlineData(WatcherChangeTypes.Created)]
    public async Task TheDirectoryDeletedOrCreatedInItsParent_StartsRecovery(WatcherChangeTypes change)
    {
        await using var watcher = Simulated(new FileWatcher(Options(), _time, _logger));
        var errors = new List<Exception>();
        watcher.Error += (_, e) => errors.Add(e.GetException());
        watcher.Start();

        watcher.OnParentEvent(new FileSystemEventArgs(change, Parent, Name));
        await watcher.WhenQueueHandledAsync();

        errors.ShouldHaveSingleItem().ShouldBeOfType<DirectoryNotFoundException>();
        Messages().ShouldContain(message => message.Contains("trying to resume", StringComparison.Ordinal));
        _time.Advance(TimeSpan.FromSeconds(5));
        await watcher.WhenQueueHandledAsync();
        Messages().ShouldContain(message => message.EndsWith(" resumed", StringComparison.Ordinal));
        Messages().Count(message => message.Contains("(EventLoss)", StringComparison.Ordinal)).ShouldBe(1);
    }

    [Fact]
    public async Task TheDirectoryMovedAway_StartsRecovery()
    {
        await using var watcher = Simulated(new FileWatcher(Options(), _time, _logger));
        var errors = 0;
        watcher.Error += (_, _) => errors++;
        watcher.Start();

        watcher.OnParentEvent(new RenamedEventArgs(WatcherChangeTypes.Renamed, Parent, "elsewhere", Name));
        await watcher.WhenQueueHandledAsync();

        errors.ShouldBe(1);
    }

    [Fact]
    public async Task AnotherDirectoryMovedOntoItsPath_StartsRecovery()
    {
        await using var watcher = Simulated(new FileWatcher(Options(), _time, _logger));
        var errors = 0;
        watcher.Error += (_, _) => errors++;
        watcher.Start();

        watcher.OnParentEvent(new RenamedEventArgs(WatcherChangeTypes.Renamed, Parent, Name, "other"));
        await watcher.WhenQueueHandledAsync();

        errors.ShouldBe(1);
    }

    [Fact]
    public async Task ChangesToOtherDirectoriesInTheParent_AreIgnored()
    {
        await using var watcher = Simulated(new FileWatcher(Options(), _time, _logger));
        var errors = 0;
        watcher.Error += (_, _) => errors++;
        watcher.Start();

        watcher.OnParentEvent(new FileSystemEventArgs(WatcherChangeTypes.Deleted, Parent, Name + "x"));
        watcher.OnParentEvent(new RenamedEventArgs(WatcherChangeTypes.Renamed, Parent, "a", "b"));
        watcher.OnParentEvent(new FileSystemEventArgs(WatcherChangeTypes.Changed, Parent, Name));
        await watcher.WhenQueueHandledAsync();

        errors.ShouldBe(0);
        Messages().ShouldNotContain(message => message.Contains("trying to resume", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ThePathIsComparedWithTheCaseRulesOfTheSystem()
    {
        await using var watcher = Simulated(new FileWatcher(Options(), _time, _logger));
        var errors = 0;
        watcher.Error += (_, _) => errors++;
        watcher.Start();

        watcher.OnParentEvent(new FileSystemEventArgs(WatcherChangeTypes.Deleted, Parent, Name.ToUpperInvariant()));
        await watcher.WhenQueueHandledAsync();

        errors.ShouldBe(OperatingSystem.IsWindows() || OperatingSystem.IsMacOS() ? 1 : 0);
    }

    [Fact]
    public async Task ALossIsReportedOnce_EvenWhenTheSystemAlsoReportsAnError()
    {
        await using var watcher = Simulated(new FileWatcher(Options(), _time, _logger));
        var errors = 0;
        watcher.Error += (_, _) => errors++;
        watcher.Start();

        watcher.OnParentEvent(new FileSystemEventArgs(WatcherChangeTypes.Deleted, Parent, Name));
        watcher.OnWatcherError(new ErrorEventArgs(new IOException("Access is denied.")));
        watcher.OnParentEvent(new FileSystemEventArgs(WatcherChangeTypes.Created, Parent, Name));
        await watcher.WhenQueueHandledAsync();

        errors.ShouldBe(1);
        Messages().Count(message => message.Contains("trying to resume", StringComparison.Ordinal)).ShouldBe(1);
    }

    [Fact]
    public async Task ABufferOverflowWhileRecovering_IsStillReported()
    {
        await using var watcher = Simulated(new FileWatcher(Options(), _time, _logger));
        var errors = new List<Exception>();
        watcher.Error += (_, e) => errors.Add(e.GetException());
        watcher.Start();

        watcher.OnParentEvent(new FileSystemEventArgs(WatcherChangeTypes.Deleted, Parent, Name));
        watcher.OnWatcherError(new ErrorEventArgs(new InternalBufferOverflowException()));
        await watcher.WhenQueueHandledAsync();

        errors.Count.ShouldBe(2);
        errors[1].ShouldBeOfType<InternalBufferOverflowException>();
    }

    [Fact]
    public async Task APathWithATrailingSeparator_IsStillRecognizedInItsParent()
    {
        await using var watcher = Simulated(new FileWatcher(
            new FileWatcherOptions { Path = _folder.Path + Path.DirectorySeparatorChar }, _time, _logger));
        var errors = 0;
        watcher.Error += (_, _) => errors++;
        watcher.Start();

        watcher.OnParentEvent(new FileSystemEventArgs(WatcherChangeTypes.Deleted, Parent, Name));
        await watcher.WhenQueueHandledAsync();

        errors.ShouldBe(1);
    }

    [Fact]
    public async Task AParentError_StartsRecoveryOnlyWhenTheDirectoryIsGone()
    {
        var directory = Path.Combine(_folder.Path, "inbox");
        Directory.CreateDirectory(directory);
        await using var watcher = Simulated(new FileWatcher(new FileWatcherOptions { Path = directory }, _time, _logger));
        var errors = 0;
        watcher.Error += (_, _) => errors++;
        watcher.Start();

        watcher.OnParentError(new ErrorEventArgs(new InternalBufferOverflowException()));
        await watcher.WhenQueueHandledAsync();
        errors.ShouldBe(0);

        Directory.Delete(directory);
        watcher.OnParentError(new ErrorEventArgs(new InternalBufferOverflowException()));
        await watcher.WhenQueueHandledAsync();
        errors.ShouldBe(1);
    }

    [Fact]
    public async Task AfterTheParentIsDeletedAndMadeAgain_AMoveIsStillNoticed()
    {
        var parent = Path.Combine(_folder.Path, "parent");
        var directory = Path.Combine(parent, "inbox");
        Directory.CreateDirectory(directory);
        await using var watcher = new FileWatcher(new FileWatcherOptions
        {
            Path = directory,
            RecoveryInterval = TimeSpan.FromMilliseconds(100),
            ReportExistingFiles = ExistingFilesReport.OneByOne,
        }, TimeProvider.System, _logger);
        var errors = 0;
        var firstError = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var secondError = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var found = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        watcher.Error += (_, _) =>
        {
            (Interlocked.Increment(ref errors) == 1 ? firstError : secondError).TrySetResult();
        };
        watcher.Created += (_, e) => found.TrySetResult(e.FullPath);
        watcher.ExistingFilesFound += (_, e) => found.TrySetResult(e.Paths[0]);
        watcher.Start();

        Directory.Delete(parent, recursive: true);
        await Expect(firstError.Task, "error after the parent was deleted");
        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, "after.txt");
        File.WriteAllText(path, "x");
        await Expect(found.Task, "file found after the directory was made again");
        (await found.Task).ShouldBe(path);

        // Both the system watcher and the parent watcher can notice the first loss; it is reported once.
        await watcher.WhenQueueHandledAsync();
        Volatile.Read(ref errors).ShouldBe(1, Log());

        Directory.Move(directory, Path.Combine(parent, "moved"));
        await Expect(secondError.Task, "error after the directory was moved");
    }

    [Fact]
    public async Task ALossReportedFromManyThreadsAtOnce_RaisesErrorOnce()
    {
        for (var round = 0; round < 50; round++)
        {
            var logger = new FakeLogger<FileWatcher>();
            await using var watcher = Simulated(new FileWatcher(Options(), _time, logger));
            var errors = 0;
            watcher.Error += (_, _) => Interlocked.Increment(ref errors);
            watcher.Start();

            // One thread per participant: the barrier needs all 8 waiting at once, which Parallel.ForAsync only
            // gives on 8 or more processors (it deadlocked on 2- and 4-core CI runners).
            using var start = new Barrier(8);
            await Task.WhenAll(Enumerable.Range(0, 8).Select(index => Task.Factory.StartNew(() =>
            {
                start.SignalAndWait(TestContext.Current.CancellationToken);
                if (index % 2 == 0)
                {
                    watcher.OnWatcherError(new ErrorEventArgs(new IOException("gone")));
                }
                else
                {
                    watcher.OnParentEvent(new FileSystemEventArgs(WatcherChangeTypes.Deleted, Parent, Name));
                }
            }, TestContext.Current.CancellationToken, TaskCreationOptions.LongRunning, TaskScheduler.Default)));
            await watcher.WhenQueueHandledAsync();

            errors.ShouldBe(1, $"round {round}");
        }
    }

    [Fact]
    public async Task AListingOfADeletedDirectory_IsTheSameLoss_ReportedOnce()
    {
        var directory = Path.Combine(_folder.Path, "inbox");
        Directory.CreateDirectory(directory);
        await using var watcher = Simulated(new FileWatcher(new FileWatcherOptions
        {
            Path = directory,
            ReportExistingFiles = ExistingFilesReport.Together,
            PeriodicRescanInterval = TimeSpan.FromMinutes(1),
        }, _time, _logger));
        var errors = new List<Exception>();
        watcher.Error += (_, e) => errors.Add(e.GetException());
        watcher.Start();
        await watcher.WhenQueueHandledAsync();

        Directory.Delete(directory);
        _time.Advance(TimeSpan.FromMinutes(1));
        await watcher.WhenQueueHandledAsync();
        watcher.OnParentEvent(new FileSystemEventArgs(WatcherChangeTypes.Deleted, _folder.Path, "inbox"));
        await watcher.WhenQueueHandledAsync();

        errors.ShouldHaveSingleItem().ShouldBeOfType<DirectoryNotFoundException>();
        Messages().ShouldContain(message => message.Contains("trying to resume", StringComparison.Ordinal));

        // When the directory is back, the watcher resumes and lists it.
        Directory.CreateDirectory(directory);
        _time.Advance(TimeSpan.FromSeconds(5));
        await watcher.WhenQueueHandledAsync();
        Messages().ShouldContain(message => message.EndsWith(" resumed", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ALossAfterARecovery_IsReportedAgain()
    {
        await using var watcher = Simulated(new FileWatcher(Options(), _time, _logger));
        var errors = 0;
        watcher.Error += (_, _) => errors++;
        watcher.Start();

        watcher.OnParentEvent(new FileSystemEventArgs(WatcherChangeTypes.Deleted, Parent, Name));
        _time.Advance(TimeSpan.FromSeconds(5));
        await watcher.WhenQueueHandledAsync();
        watcher.OnParentEvent(new FileSystemEventArgs(WatcherChangeTypes.Deleted, Parent, Name));
        await watcher.WhenQueueHandledAsync();

        errors.ShouldBe(2);
    }

    [Fact]
    public async Task ALossInTheRunBeforeAStop_DoesNotHideALossInTheNextRun()
    {
        await using var watcher = Simulated(new FileWatcher(Options(), _time, _logger));
        var errors = 0;
        watcher.Error += (_, _) => errors++;
        watcher.Start();
        watcher.OnParentEvent(new FileSystemEventArgs(WatcherChangeTypes.Deleted, Parent, Name));
        await watcher.WhenQueueHandledAsync();
        errors.ShouldBe(1);
        watcher.Stop();
        watcher.Start();

        watcher.OnParentEvent(new FileSystemEventArgs(WatcherChangeTypes.Deleted, Parent, Name));
        await watcher.WhenQueueHandledAsync();

        errors.ShouldBe(2);
        Messages().Count(message => message.Contains("trying to resume", StringComparison.Ordinal)).ShouldBe(2);
    }

    [Fact]
    public async Task ParentEvents_AreIgnoredWhileStopped()
    {
        await using var watcher = Simulated(new FileWatcher(Options(), _time, _logger));
        var errors = 0;
        watcher.Error += (_, _) => errors++;
        watcher.Start();
        watcher.Stop();

        watcher.OnParentEvent(new FileSystemEventArgs(WatcherChangeTypes.Deleted, Parent, Name));
        await watcher.WhenQueueHandledAsync();

        errors.ShouldBe(0);
    }

    [Fact]
    public async Task ARealDirectoryMovedAway_IsReported_AndWatchedAgainWhenItComesBack()
    {
        var directory = Path.Combine(_folder.Path, "inbox");
        Directory.CreateDirectory(directory);
        await using var watcher = new FileWatcher(new FileWatcherOptions
        {
            Path = directory,
            RecoveryInterval = TimeSpan.FromMilliseconds(100),
            ReportExistingFiles = ExistingFilesReport.OneByOne,
        }, TimeProvider.System, _logger);
        var error = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var found = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        watcher.Error += (_, _) => error.TrySetResult();
        watcher.Created += (_, e) => found.TrySetResult(e.FullPath);
        watcher.ExistingFilesFound += (_, e) => found.TrySetResult(e.Paths[0]);
        watcher.Start();

        Directory.Move(directory, Path.Combine(_folder.Path, "moved"));
        await error.Task.WaitAsync(Patience, TestContext.Current.CancellationToken);
        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, "after.txt");
        File.WriteAllText(path, "x");

        (await found.Task.WaitAsync(Patience, TestContext.Current.CancellationToken)).ShouldBe(path);
    }

    [Fact]
    public async Task AWatcherOnARootDirectory_StartsWithoutWatchingAParent()
    {
        var root = Path.GetPathRoot(_folder.Path).ShouldNotBeNull();
        await using var watcher = Simulated(new FileWatcher(new FileWatcherOptions { Path = root }, _time, _logger));

        watcher.Start();

        watcher.IsRunning.ShouldBeTrue();
    }

    private string Parent => Path.GetDirectoryName(_folder.Path).ShouldNotBeNull();

    private string Name => Path.GetFileName(_folder.Path);

    private List<string> Messages() => [.. _logger.Collector.GetSnapshot().Select(record => record.Message)];

    // Waits like WaitAsync(Patience), and on timeout tells what was awaited and what the watcher logged.
    private async Task Expect(Task task, string what)
    {
        try
        {
            await task.WaitAsync(Patience, TestContext.Current.CancellationToken);
        }
        catch (TimeoutException exception)
        {
            throw new TimeoutException($"No {what} within {Patience.TotalSeconds} s. Log: {Log()}", exception);
        }
    }

    private string Log() => string.Join(" | ", _logger.Collector.GetSnapshot().Select(record =>
        $"{record.Timestamp:HH:mm:ss.fff} {record.Level} {record.Message} [{record.Exception?.GetType().Name}: {record.Exception?.Message}]"));

    private static FileWatcher Simulated(FileWatcher watcher)
    {
        watcher.IgnoreSystemEvents = true;
        return watcher;
    }

    private FileWatcherOptions Options() =>
        new() { Path = _folder.Path, ReportExistingFiles = ExistingFilesReport.Together };
}
