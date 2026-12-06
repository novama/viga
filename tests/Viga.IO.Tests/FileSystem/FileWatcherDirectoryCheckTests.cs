using Microsoft.Extensions.Logging.Testing;
using Microsoft.Extensions.Time.Testing;
using Viga.IO.FileSystem;

namespace Viga.IO.Tests.FileSystem;

// DirectoryCheckInterval: on macOS the system usually reports nothing when a parent of the watched directory is
// deleted or moved, and on Linux nothing when a parent is moved, so the watcher looks for the directory itself. Most
// tests simulate the system and the clock; the last ones use both for real.
public sealed class FileWatcherDirectoryCheckTests : IDisposable
{
    private static readonly TimeSpan CheckInterval = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan RecoveryInterval = TimeSpan.FromSeconds(5);

    private readonly TemporaryDirectory _folder = new();
    private readonly FakeTimeProvider _time = new();
    private readonly FakeLogger<FileWatcher> _logger = new();
    private readonly List<Exception> _errors = [];

    public FileWatcherDirectoryCheckTests() => Directory.CreateDirectory(Inbox);

    public void Dispose() => _folder.Dispose();

    private string Parent => Path.Combine(_folder.Path, "parent");

    private string Inbox => Path.Combine(Parent, "inbox");

    private FileWatcher Watcher(TimeSpan checkInterval, bool checksIdentity = false)
    {
        var watcher = new FileWatcher(new FileWatcherOptions
        {
            Path = Inbox,
            DirectoryCheckInterval = checkInterval,
            RecoveryInterval = RecoveryInterval,
            ReportExistingFiles = ExistingFilesReport.Together,
        }, _time, _logger)
        {
            IgnoreSystemEvents = true,
            ChecksDirectoryIdentity = checksIdentity,
        };
        watcher.Error += (_, e) => _errors.Add(e.GetException());
        return watcher;
    }

    private async Task Advance(FileWatcher watcher, TimeSpan by)
    {
        _time.Advance(by);
        await watcher.WhenQueueHandledAsync();
    }

    // A directory made again at once can keep the old creation time (Windows does); this makes it differ.
    private void MakeTheInboxAgain()
    {
        var before = Directory.GetCreationTimeUtc(Inbox);
        Directory.Delete(Inbox, recursive: true);
        Directory.CreateDirectory(Inbox);
        Directory.SetCreationTimeUtc(Inbox, before.AddMinutes(-1));
    }

    private List<string> Messages() => [.. _logger.Collector.GetSnapshot().Select(record => record.Message)];

    [Fact]
    public void TheDefault_ChecksEveryTwoSeconds()
    {
        new FileWatcherOptions().DirectoryCheckInterval.ShouldBe(TimeSpan.FromSeconds(2));
    }

    [Fact]
    public async Task ADeletedParent_IsFoundByTheNextCheck_AndTheWatcherResumesWhenItIsBack()
    {
        await using var watcher = Watcher(CheckInterval);
        watcher.Start();
        await watcher.WhenQueueHandledAsync();

        Directory.Delete(Parent, recursive: true);
        await Advance(watcher, CheckInterval - TimeSpan.FromTicks(1));
        _errors.ShouldBeEmpty();
        await Advance(watcher, TimeSpan.FromTicks(1));

        _errors.ShouldHaveSingleItem().ShouldBeOfType<DirectoryNotFoundException>().Message.ShouldContain(Inbox);
        Directory.CreateDirectory(Inbox);
        await Advance(watcher, RecoveryInterval);
        Messages().ShouldContain(message => message.EndsWith(" resumed", StringComparison.Ordinal));
        watcher.IsRunning.ShouldBeTrue();
    }

    [Fact]
    public async Task ADirectoryThatStays_IsNeverReported()
    {
        // On Linux the creation time .NET gives changes with the contents, which is why only macOS compares it.
        await using var watcher = Watcher(CheckInterval, checksIdentity: !OperatingSystem.IsLinux());
        watcher.Start();
        await watcher.WhenQueueHandledAsync();
        File.WriteAllText(Path.Combine(Inbox, "a.txt"), "x");

        for (var i = 0; i < 5; i++)
        {
            await Advance(watcher, CheckInterval);
        }

        _errors.ShouldBeEmpty();
    }

    [Fact]
    public async Task WithoutACheckInterval_ADeletedDirectoryIsNotLookedFor()
    {
        await using var watcher = Watcher(TimeSpan.Zero);
        watcher.Start();
        await watcher.WhenQueueHandledAsync();

        Directory.Delete(Parent, recursive: true);
        await Advance(watcher, TimeSpan.FromMinutes(10));

        _errors.ShouldBeEmpty();
    }

    [Fact]
    public async Task AReplacedDirectory_IsFound_WhenItsIdentityIsChecked()
    {
        await using var watcher = Watcher(CheckInterval, checksIdentity: true);
        watcher.Start();
        await watcher.WhenQueueHandledAsync();

        MakeTheInboxAgain();
        await Advance(watcher, CheckInterval);

        _errors.ShouldHaveSingleItem().ShouldBeOfType<DirectoryNotFoundException>();
    }

    [Fact]
    public async Task AReplacedDirectory_IsNotFound_WhenOnlyItsPathIsChecked()
    {
        await using var watcher = Watcher(CheckInterval, checksIdentity: false);
        watcher.Start();
        await watcher.WhenQueueHandledAsync();

        MakeTheInboxAgain();
        await Advance(watcher, CheckInterval);

        _errors.ShouldBeEmpty();
    }

    [Fact]
    public async Task ALoss_IsReportedOnce_WhileTheDirectoryStaysAway()
    {
        await using var watcher = Watcher(CheckInterval);
        watcher.Start();
        await watcher.WhenQueueHandledAsync();

        Directory.Delete(Parent, recursive: true);
        for (var i = 0; i < 5; i++)
        {
            await Advance(watcher, CheckInterval);
        }

        _errors.Count.ShouldBe(1);
    }

    [Fact]
    public async Task AfterResuming_TheNewDirectoryIsTheOneChecked()
    {
        await using var watcher = Watcher(CheckInterval, checksIdentity: true);
        watcher.Start();
        await watcher.WhenQueueHandledAsync();
        MakeTheInboxAgain();
        await Advance(watcher, CheckInterval);
        _errors.Count.ShouldBe(1);

        await Advance(watcher, RecoveryInterval);
        Messages().ShouldContain(message => message.EndsWith(" resumed", StringComparison.Ordinal));
        for (var i = 0; i < 3; i++)
        {
            await Advance(watcher, CheckInterval);
        }

        _errors.Count.ShouldBe(1);

        MakeTheInboxAgain();
        await Advance(watcher, CheckInterval);
        _errors.Count.ShouldBe(2);
    }

    [Fact]
    public async Task AStoppedWatcher_DoesNotCheck_AndChecksAgainWhenStarted()
    {
        await using var watcher = Watcher(CheckInterval);
        watcher.Start();
        await watcher.WhenQueueHandledAsync();
        watcher.Stop();

        Directory.Delete(Parent, recursive: true);
        await Advance(watcher, CheckInterval * 3);
        _errors.ShouldBeEmpty();

        Directory.CreateDirectory(Inbox);
        watcher.Start();
        await watcher.WhenQueueHandledAsync();
        Directory.Delete(Parent, recursive: true);
        await Advance(watcher, CheckInterval);
        _errors.ShouldHaveSingleItem();
    }

    // With the real system and the default settings: the start listing is done first, so only the system (or the
    // check) can notice the loss.
    [Theory]
    [InlineData("delete")]
    [InlineData("move")]
    public async Task TheParentDeletedOrMoved_IsNoticedWithTheDefaults(string action)
    {
        var lost = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var watcher = new FileWatcher(new FileWatcherOptions
        {
            Path = Inbox,
            ReportExistingFiles = ExistingFilesReport.Together,
        }, TimeProvider.System, _logger);
        watcher.Error += (_, _) => lost.TrySetResult();
        watcher.Start();
        await watcher.WhenQueueHandledAsync();

        if (action == "delete")
        {
            Directory.Delete(Parent, recursive: true);
        }
        else if (OperatingSystem.IsWindows())
        {
            // Windows refuses to move a parent of a directory that is being watched.
            Should.Throw<IOException>(() => Directory.Move(Parent, Parent + "-moved"));
            return;
        }
        else
        {
            Directory.Move(Parent, Parent + "-moved");
        }

        try
        {
            await lost.Task.WaitAsync(TimeSpan.FromSeconds(20), TestContext.Current.CancellationToken);
        }
        catch (TimeoutException exception)
        {
            throw new TimeoutException(
                $"No error within 20 s after the parent was {action}d. Log: {string.Join(" | ", Messages())}", exception);
        }
    }

    [Theory]
    [InlineData(-1.0)]
    [InlineData(50.0 * 24 * 60 * 60)]
    public void TheConstructor_RejectsANegativeOrHugeCheckInterval(double seconds)
    {
        Should.Throw<ArgumentException>(() => new FileWatcher(new FileWatcherOptions
        {
            Path = Inbox,
            DirectoryCheckInterval = TimeSpan.FromSeconds(seconds),
        }, _time, _logger)).Message.ShouldContain("directory check interval");
    }
}
