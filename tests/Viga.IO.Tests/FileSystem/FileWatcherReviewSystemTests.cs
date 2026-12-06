using System.Collections.Concurrent;
using System.Diagnostics;
using Microsoft.Extensions.Logging.Testing;
using Viga.IO.FileSystem;

namespace Viga.IO.Tests.FileSystem;

// Review against the real file system; a failing test is a defect.
public sealed class FileWatcherReviewSystemTests : IDisposable
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(20);

    private readonly TemporaryDirectory _folder = new();
    private readonly FakeLogger<FileWatcher> _logger = new();

    public void Dispose() => _folder.Dispose();

    [Fact]
    public async Task S01_Recovery_DoesNotGiveUpWhileTheDirectoryIsReplacedByAFile()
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

        Directory.Delete(directory);
        await error.Task.WaitAsync(Patience, TestContext.Current.CancellationToken);
        await RetryAsync(() => File.WriteAllText(directory, "a file where the directory was"));
        await Task.Delay(1_000, TestContext.Current.CancellationToken);
        File.Delete(directory);
        await RetryAsync(() => Directory.CreateDirectory(directory));
        var path = Path.Combine(directory, "after.txt");
        await RetryAsync(() => File.WriteAllText(path, "x"));

        var outcome = await Task.WhenAny(found.Task, Task.Delay(Patience, TestContext.Current.CancellationToken));
        var messages = string.Join(" | ", _logger.Collector.GetSnapshot().Select(record => $"{record.Level} {record.Message} {record.Exception?.GetType().Name}:{record.Exception?.Message}").Distinct());
        (outcome == found.Task).ShouldBeTrue($"IsRunning={watcher.IsRunning}; log: {messages}");
    }

    [Fact]
    public async Task S02_Start_ThrowsWhenTheDirectoryWasReplacedByAFile()
    {
        var directory = Path.Combine(_folder.Path, "inbox");
        Directory.CreateDirectory(directory);
        await using var watcher = new FileWatcher(new FileWatcherOptions { Path = directory }, TimeProvider.System, _logger);
        var errors = 0;
        watcher.Error += (_, _) => errors++;
        Directory.Delete(directory);
        File.WriteAllText(directory, "a file where the directory was");

        var thrown = Record.Exception(watcher.Start);
        await Task.Delay(500, TestContext.Current.CancellationToken);

        // Put the directory back: a working watcher reports the new file, or at least resumes.
        File.Delete(directory);
        Directory.CreateDirectory(directory);
        var created = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        watcher.Created += (_, _) => created.TrySetResult();
        File.WriteAllText(Path.Combine(directory, "after.txt"), "x");
        var reported = await Task.WhenAny(created.Task, Task.Delay(5_000, TestContext.Current.CancellationToken)) == created.Task;

        $"thrown={thrown?.GetType().Name}, IsRunning={watcher.IsRunning}, errors={errors}, reported after restore={reported}, log={string.Join(" | ", _logger.Collector.GetSnapshot().Select(r => r.Message))}"
            .ShouldStartWith("thrown=FileNotFoundException");
    }

    [Fact]
    public async Task S03_FileReady_CoversFilesInADirectoryMovedIntoTheWatchedTree()
    {
        var watched = Path.Combine(_folder.Path, "watched");
        var outside = Path.Combine(_folder.Path, "outside", "batch");
        Directory.CreateDirectory(watched);
        Directory.CreateDirectory(outside);
        foreach (var name in new[] { "1.csv", "2.csv", "3.csv" })
        {
            File.WriteAllText(Path.Combine(outside, name), "data");
        }

        await using var watcher = new FileWatcher(new FileWatcherOptions
        {
            Path = watched,
            IncludeSubdirectories = true,
            ReportReadyFiles = true,
            ReadyQuietPeriod = TimeSpan.FromMilliseconds(200),
        }, TimeProvider.System, _logger);
        var ready = new ConcurrentBag<string>();
        var events = new ConcurrentQueue<string>();
        watcher.FileReady += (_, e) => ready.Add(Path.GetFileName(e.FullPath));
        using var subscription = watcher.Subscribe((change, _) =>
        {
            events.Enqueue($"{change.Kind} {Path.GetRelativePath(watched, change.FullPath)}");
            return Task.CompletedTask;
        });
        watcher.Start();
        await Task.Delay(300, TestContext.Current.CancellationToken);

        Directory.Move(outside, Path.Combine(watched, "batch"));
        await Task.Delay(2_000, TestContext.Current.CancellationToken);

        string.Join(",", ready.Order()).ShouldBe("1.csv,2.csv,3.csv", "events: " + string.Join(", ", events));
    }

    [Fact]
    public async Task S04_FileReady_IsNotRaisedForAFileRenamedOutOfTheFilters()
    {
        await using var watcher = new FileWatcher(new FileWatcherOptions
        {
            Path = _folder.Path,
            Filters = { "*.csv" },
            ReportReadyFiles = true,
            ReadyQuietPeriod = TimeSpan.FromMilliseconds(200),
        }, TimeProvider.System, _logger);
        var ready = new ConcurrentQueue<string>();
        var first = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        watcher.FileReady += (_, e) =>
        {
            ready.Enqueue(Path.GetFileName(e.FullPath));
            first.TrySetResult();
        };
        watcher.Start();

        var path = _folder.File("x.csv", "data");
        await first.Task.WaitAsync(Patience, TestContext.Current.CancellationToken);
        File.Move(path, Path.Combine(_folder.Path, "x.bak"));
        await Task.Delay(1_000, TestContext.Current.CancellationToken);

        ready.ShouldBe(["x.csv"]);
    }

    [Fact]
    public async Task S05_ARecreatedFile_IsNotLastReportedAsDeleted()
    {
        await using var watcher = new FileWatcher(new FileWatcherOptions { Path = _folder.Path }, TimeProvider.System, _logger);
        var last = new ConcurrentDictionary<string, string>();
        watcher.Created += (_, e) => last[e.Name!] = "Created";
        watcher.Deleted += (_, e) => last[e.Name!] = "Deleted";
        watcher.Start();

        const int files = 20;
        for (var index = 0; index < files; index++)
        {
            var path = Path.Combine(_folder.Path, $"{index}.txt");
            File.WriteAllText(path, "1");
            File.Delete(path);
            File.WriteAllText(path, "2");
        }

        await Task.Delay(2_000, TestContext.Current.CancellationToken);

        var wrong = last.Where(entry => entry.Value != "Created").Select(entry => entry.Key).Order().ToList();
        wrong.ShouldBeEmpty($"{wrong.Count} of {files} files exist but their last reported change is Deleted");
    }

    [Fact]
    public async Task S06_TwoQuickAtomicReplacements_AreBothReported()
    {
        var target = _folder.File("x.csv", "0");
        await using var watcher = new FileWatcher(new FileWatcherOptions { Path = _folder.Path }, TimeProvider.System, _logger);
        var raised = new ConcurrentQueue<string>();
        watcher.Created += (_, e) => raised.Enqueue("Created " + e.Name);
        watcher.Deleted += (_, e) => raised.Enqueue("Deleted " + e.Name);
        watcher.Renamed += (_, e) => raised.Enqueue($"Renamed {e.OldName}->{e.Name}");
        watcher.Start();
        await Task.Delay(200, TestContext.Current.CancellationToken);

        for (var version = 1; version <= 2; version++)
        {
            var temporary = _folder.File($"{version}.tmp", version.ToString(System.Globalization.CultureInfo.InvariantCulture));
            File.Move(temporary, target, overwrite: true);
        }

        await Task.Delay(1_000, TestContext.Current.CancellationToken);

        // macOS can report a rename as its two halves: the old name deleted and the new one created.
        var all = "all: " + string.Join(", ", raised);
        for (var version = 1; version <= 2; version++)
        {
            (raised.Contains($"Renamed {version}.tmp->x.csv")
                || (OperatingSystem.IsMacOS() && raised.Contains($"Deleted {version}.tmp"))).ShouldBeTrue(all);
        }

        raised.Count(e => e.EndsWith("->x.csv", StringComparison.Ordinal) || e == "Created x.csv").ShouldBeGreaterThanOrEqualTo(2, all);
    }

    [Fact]
    public async Task S07_ABurstInNestedDirectories_IsReportedCompletelyOrAnErrorIsRaised()
    {
        const int directories = 10;
        const int filesPerDirectory = 500;
        await using var watcher = new FileWatcher(new FileWatcherOptions
        {
            Path = _folder.Path,
            IncludeSubdirectories = true,
            NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName,
            InternalBufferSize = 65536,
        }, TimeProvider.System, _logger);
        var state = new HashSet<string>(StringComparer.Ordinal);
        var errors = 0;
        var handled = 0;
        watcher.Error += (_, _) => errors++;
        watcher.Created += (_, e) => { state.Add(e.FullPath); handled++; };
        watcher.Deleted += (_, e) => { state.Remove(e.FullPath); handled++; };
        watcher.Renamed += (_, e) => { state.Remove(e.OldFullPath); state.Add(e.FullPath); handled++; };
        watcher.Start();

        string[] odd = ["ñandú-", "日本語-", "emoji-😀-", new string('l', 200) + "-"];
        for (var d = 0; d < directories; d++)
        {
            var directory = Path.Combine(_folder.Path, $"d{d}", "nested");
            Directory.CreateDirectory(directory);
            for (var f = 0; f < filesPerDirectory; f++)
            {
                File.WriteAllText(Path.Combine(directory, $"{odd[f % odd.Length]}{f}.tmp"), "x");
            }
        }

        for (var d = 0; d < directories; d++)
        {
            var directory = Path.Combine(_folder.Path, $"d{d}", "nested");
            for (var f = 0; f < filesPerDirectory; f++)
            {
                var path = Path.Combine(directory, $"{odd[f % odd.Length]}{f}.tmp");
                if (f % 3 == 0)
                {
                    File.Delete(path);
                }
                else if (f % 3 == 1)
                {
                    File.Move(path, Path.ChangeExtension(path, ".csv"));
                }
            }
        }

        await Task.Delay(5_000, TestContext.Current.CancellationToken);

        var actual = Directory.EnumerateFileSystemEntries(_folder.Path, "*", SearchOption.AllDirectories).ToHashSet(StringComparer.Ordinal);
        var missing = actual.Except(state).ToList();
        var extra = state.Except(actual).ToList();
        var sample = string.Join(" | ", missing.Concat(extra).Take(5).Select(path => Path.GetRelativePath(_folder.Path, path)));
        $"errors={errors}, missing={missing.Count}, extra={extra.Count}, handled={handled}"
            .ShouldBe($"errors={errors}, missing=0, extra=0, handled={handled}", sample);
    }

    [Fact]
    public async Task S11_DirectoriesAndFilesCreatedAtOnceInANewDirectory_AreAllReported()
    {
        const int rounds = 20;
        await using var watcher = new FileWatcher(new FileWatcherOptions
        {
            Path = _folder.Path,
            IncludeSubdirectories = true,
            NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName,
        }, TimeProvider.System, _logger);
        var created = new ConcurrentDictionary<string, int>(StringComparer.Ordinal);
        watcher.Created += (_, e) => created.AddOrUpdate(e.FullPath, 1, (_, count) => count + 1);
        watcher.Start();

        for (var round = 0; round < rounds; round++)
        {
            var deeper = Directory.CreateDirectory(Path.Combine(_folder.Path, $"r{round}", "nested", "deeper")).FullName;
            File.WriteAllText(Path.Combine(deeper, "f.txt"), "x");
            File.WriteAllText(Path.Combine(_folder.Path, $"r{round}", "nested", "g.txt"), "x");
        }

        var expected = Directory.EnumerateFileSystemEntries(_folder.Path, "*", SearchOption.AllDirectories).ToList();
        await WaitUntilAsync(() => expected.All(created.ContainsKey));

        var missing = expected.Where(path => !created.ContainsKey(path)).ToList();

        // macOS itself reports some of these files as created twice, 7 to 9 of the 60 entries on macOS 15; the watcher
        // drops those repeats, and the ones Linux reports after the listing of a new directory.
        var twice = created.Where(pair => pair.Value > 1).Select(pair => pair.Key).ToList();
        var sample = string.Join(" | ", missing.Concat(twice).Take(5).Select(path => Path.GetRelativePath(_folder.Path, path)));
        $"missing={missing.Count}, twice={twice.Count}".ShouldBe("missing=0, twice=0", sample);
    }

    [Fact]
    public async Task S12_ADirectoryMovedIn_IsReported_WithItsContentOnLinux()
    {
        using var outside = new TemporaryDirectory();
        var source = Directory.CreateDirectory(Path.Combine(outside.Path, "batch", "inner")).FullName;
        File.WriteAllText(Path.Combine(source, "f.txt"), "x");
        await using var watcher = new FileWatcher(new FileWatcherOptions
        {
            Path = _folder.Path,
            IncludeSubdirectories = true,
        }, TimeProvider.System, _logger);
        var created = new ConcurrentDictionary<string, int>(StringComparer.Ordinal);
        watcher.Created += (_, e) => created.AddOrUpdate(e.FullPath, 1, (_, count) => count + 1);
        watcher.Start();

        var target = Path.Combine(_folder.Path, "batch");
        Directory.Move(Path.Combine(outside.Path, "batch"), target);
        string[] expected = OperatingSystem.IsLinux()
            ? [target, Path.Combine(target, "inner"), Path.Combine(target, "inner", "f.txt")]
            : [target];
        await WaitUntilAsync(() => expected.All(created.ContainsKey));

        created.Keys.Order().ShouldBe(expected.Order(), string.Join(" | ", created));
        created.Values.ShouldAllBe(count => count == 1);
    }

    [Fact]
    public async Task S08_FileReady_IsRaisedOncePerFile_WithPeriodicRescans()
    {
        await using var watcher = new FileWatcher(new FileWatcherOptions
        {
            Path = _folder.Path,
            ReportReadyFiles = true,
            ReadyQuietPeriod = TimeSpan.FromMilliseconds(300),
            PeriodicRescanInterval = TimeSpan.FromMilliseconds(400),
        }, TimeProvider.System, _logger);
        var ready = new ConcurrentDictionary<string, int>();
        var errors = 0;
        watcher.Error += (_, _) => errors++;
        watcher.FileReady += (_, e) => ready.AddOrUpdate(e.FullPath, 1, (_, count) => count + 1);
        watcher.Start();

        const int files = 200;
        var writers = Enumerable.Range(0, files).Select(async index =>
        {
            await using var stream = new FileStream(Path.Combine(_folder.Path, $"{index}.bin"), FileMode.CreateNew, FileAccess.Write, FileShare.Read);
            for (var chunk = 0; chunk < 5; chunk++)
            {
                await stream.WriteAsync(new byte[4096], TestContext.Current.CancellationToken);
                await stream.FlushAsync(TestContext.Current.CancellationToken);
                await Task.Delay(100, TestContext.Current.CancellationToken);
            }
        });
        await Task.WhenAll(writers);
        await Task.Delay(4_000, TestContext.Current.CancellationToken);

        var twice = ready.Where(entry => entry.Value > 1).ToList();
        $"errors={errors}, ready={ready.Count}, more than once={twice.Count}".ShouldBe($"errors=0, ready={files}, more than once=0");
    }

    [Fact]
    public async Task S10_RapidRewrites_AndTempThenRename_GiveOneFileReadyEach()
    {
        await using var watcher = new FileWatcher(new FileWatcherOptions
        {
            Path = _folder.Path,
            Filters = { "*.csv" },
            ReportReadyFiles = true,
            ReadyQuietPeriod = TimeSpan.FromMilliseconds(300),
        }, TimeProvider.System, _logger);
        var ready = new ConcurrentQueue<string>();
        watcher.FileReady += (_, e) => ready.Enqueue(Path.GetFileName(e.FullPath));
        watcher.Start();

        // A pause between writes as long as the quiet period, which a loaded machine can cause, rightly makes the file
        // ready in between; only those pauses allow another FileReady.
        var rewritten = Path.Combine(_folder.Path, "rewritten.csv");
        var longPauses = 0;
        var longest = TimeSpan.Zero;
        var previous = 0L;
        for (var index = 0; index < 50; index++)
        {
            File.WriteAllText(rewritten, new string('x', index * 100));
            var now = Stopwatch.GetTimestamp();
            if (index > 0)
            {
                var pause = Stopwatch.GetElapsedTime(previous, now);
                longest = pause > longest ? pause : longest;
                longPauses += pause >= TimeSpan.FromMilliseconds(300) ? 1 : 0;
            }

            previous = now;
            await Task.Delay(10, TestContext.Current.CancellationToken);
        }

        var temporary = _folder.File("renamed.tmp", "data");
        File.Move(temporary, Path.Combine(_folder.Path, "renamed.csv"));
        await Task.Delay(2_000, TestContext.Current.CancellationToken);

        var reported = ready.ToList();
        var detail = $"ready: {string.Join(",", reported)}; longest pause {longest.TotalMilliseconds:F0} ms, {longPauses} as long as the quiet period";
        reported.Count(name => name == "renamed.csv").ShouldBe(1, detail);
        reported.Count(name => name == "rewritten.csv").ShouldBeInRange(1, 1 + longPauses, detail);
        reported.Count.ShouldBe(reported.Count(name => name is "renamed.csv" or "rewritten.csv"), detail);
    }

    // Waits until the condition holds or the patience runs out, then a little longer so repeats have time to arrive.
    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        var budget = Stopwatch.StartNew();
        while (!condition() && budget.Elapsed < Patience)
        {
            await Task.Delay(50, TestContext.Current.CancellationToken);
        }

        await Task.Delay(500, TestContext.Current.CancellationToken);
    }

    // Windows removes a deleted directory only once every handle to it is closed.
    private static async Task RetryAsync(Action action)
    {
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                action();
                return;
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException && attempt < 100)
            {
                await Task.Delay(100, TestContext.Current.CancellationToken);
            }
        }
    }
}
