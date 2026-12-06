using Microsoft.Extensions.Logging.Testing;
using Viga.IO.FileSystem;

namespace Viga.IO.Tests.FileSystem;

// FileWatcher against real file system changes. These tests take a few seconds each.
public sealed class FileWatcherSystemTests : IDisposable
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);

    private readonly TemporaryDirectory _folder = new();
    private readonly FakeLogger<FileWatcher> _logger = new();

    public void Dispose() => _folder.Dispose();

    [Fact]
    public async Task CreatedAndDeletedFiles_AreReported()
    {
        await using var watcher = new FileWatcher(Options(o => o.Filters.Add("*.txt")), TimeProvider.System, _logger);
        var created = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        var deleted = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        watcher.Created += (_, e) => created.TrySetResult(e.FullPath);
        watcher.Deleted += (_, e) => deleted.TrySetResult(e.FullPath);
        watcher.Start();

        var path = _folder.File("real.txt", "content");
        _folder.File("ignored.log");
        (await created.Task.WaitAsync(Patience, TestContext.Current.CancellationToken)).ShouldBe(path);

        File.Delete(path);
        (await deleted.Task.WaitAsync(Patience, TestContext.Current.CancellationToken)).ShouldBe(path);
    }

    [Fact]
    public async Task ASlowHandler_DoesNotLoseChanges()
    {
        // A bare FileSystemWatcher with a 20 ms handler reported 60 of 1500 files in this situation, because the
        // handler kept the system buffer from being emptied.
        // The largest buffer still holds only about 680 of these events on Windows, so a handler on the system thread
        // would still lose files here. With the default 8 KB, the system lost events when every CPU was busy, even
        // though handlers ran on their own task (2 of 2 probe runs), which made the test fail under load.
        // On a GitHub-hosted Windows runner the system overflowed even the largest buffer during the burst (110 of
        // 1000 files, one watcher error), which says nothing about the handlers; 2 local CPUs passed 3 of 3.
        Assert.SkipWhen(
            Environment.GetEnvironmentVariable("GITHUB_ACTIONS") == "true",
            "Measures the system's buffer during a burst; hosted CI runners overflow it on their own (docs/platform-notes.md).");
        const int files = 1_000;
        await using var watcher = new FileWatcher(Options(o =>
        {
            o.NotifyFilter = NotifyFilters.FileName;
            o.InternalBufferSize = 64 * 1024;
        }), TimeProvider.System, _logger);
        var seen = new HashSet<string>();
        var all = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var errors = 0;
        var handled = 0;
        var sleeping = new System.Diagnostics.Stopwatch();
        watcher.Error += (_, _) => Interlocked.Increment(ref errors);
        watcher.Created += (_, e) =>
        {
            sleeping.Start();
            Thread.Sleep(5);
            sleeping.Stop();
            Volatile.Write(ref handled, handled + 1);
            if (seen.Add(e.FullPath) && seen.Count == files)
            {
                all.TrySetResult();
            }
        };
        watcher.Start();

        for (var index = 0; index < files; index++)
        {
            File.WriteAllText(Path.Combine(_folder.Path, $"file-with-a-reasonably-long-name-{index:D5}.txt"), "x");
        }

        try
        {
            await all.Task.WaitAsync(Patience, TestContext.Current.CancellationToken);
        }
        catch (TimeoutException)
        {
            var count = Volatile.Read(ref handled);
            var log = string.Join(Environment.NewLine, _logger.Collector.GetSnapshot().Select(entry => $"{entry.Level}: {entry.Message}"));
            throw new TimeoutException($"{count} of {files} files reported after {Patience} ({sleeping.Elapsed} of it in the handler's 5 ms sleeps), {errors} errors. Log:{Environment.NewLine}{log}");
        }

        errors.ShouldBe(0);
    }

    [Fact]
    public async Task FileReady_WaitsUntilTheWriterHasFinished()
    {
        await using var watcher = new FileWatcher(Options(o =>
        {
            o.ReportReadyFiles = true;
            o.ReadyQuietPeriod = TimeSpan.FromMilliseconds(200);
        }), TimeProvider.System, _logger);
        var ready = new List<(string Path, long Length)>();
        var first = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        watcher.FileReady += (_, e) =>
        {
            lock (ready)
            {
                ready.Add((e.FullPath, new FileInfo(e.FullPath).Length));
            }

            first.TrySetResult();
        };
        watcher.Start();

        var path = Path.Combine(_folder.Path, "upload.bin");
        await using (var writer = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.Read))
        {
            for (var chunk = 0; chunk < 10; chunk++)
            {
                await writer.WriteAsync(new byte[1000], TestContext.Current.CancellationToken);
                await writer.FlushAsync(TestContext.Current.CancellationToken);
                await Task.Delay(100, TestContext.Current.CancellationToken);
            }

            // The file has been quiet for longer than the quiet period, but it is still open.
            await Task.Delay(500, TestContext.Current.CancellationToken);
            first.Task.IsCompleted.ShouldBeFalse();
        }

        await first.Task.WaitAsync(Patience, TestContext.Current.CancellationToken);
        await Task.Delay(500, TestContext.Current.CancellationToken);
        lock (ready)
        {
            ready.ShouldBe([(path, 10_000L)]);
        }
    }

    [Fact]
    public async Task TheWatcher_ResumesAfterItsDirectoryIsDeletedAndCreatedAgain()
    {
        var directory = Path.Combine(_folder.Path, "inbox");
        Directory.CreateDirectory(directory);
        var options = new FileWatcherOptions
        {
            Path = directory,
            RecoveryInterval = TimeSpan.FromMilliseconds(100),
            ReportExistingFiles = ExistingFilesReport.OneByOne,
        };
        await using var watcher = new FileWatcher(options, TimeProvider.System, _logger);
        var error = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var found = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        watcher.Error += (_, _) => error.TrySetResult();
        watcher.Created += (_, e) => found.TrySetResult(e.FullPath);
        watcher.ExistingFilesFound += (_, e) => found.TrySetResult(e.Paths[0]);
        watcher.Start();

        Directory.Delete(directory);
        await error.Task.WaitAsync(Patience, TestContext.Current.CancellationToken);
        await RetryAsync(() => Directory.CreateDirectory(directory));
        var path = Path.Combine(directory, "after.txt");
        await RetryAsync(() => File.WriteAllText(path, "x"));

        // Reported as created if the watcher resumed first, or as existing when it lists the directory again.
        (await found.Task.WaitAsync(Patience, TestContext.Current.CancellationToken)).ShouldBe(path);
        watcher.IsRunning.ShouldBeTrue();
    }

    [Fact]
    public async Task AFailingLogger_DoesNotStopTheWatcher()
    {
        await using var watcher = new FileWatcher(Options(), TimeProvider.System, new ThrowingLogger());
        var created = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        watcher.Created += (_, e) =>
        {
            if (e.Name == "second.txt")
            {
                created.TrySetResult(e.FullPath);
            }
            else
            {
                throw new InvalidOperationException("handler bug, logged through the failing logger");
            }
        };
        watcher.Start();

        _folder.File("first.txt");
        var path = _folder.File("second.txt");

        (await created.Task.WaitAsync(Patience, TestContext.Current.CancellationToken)).ShouldBe(path);
    }

    [Fact]
    public async Task ARunningWatcherThatNothingReferences_KeepsReportingAfterAGarbageCollection()
    {
        var created = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        StartUnreferencedWatcher(_folder.Path, created);

        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        var path = _folder.File("after-gc.txt");

        (await created.Task.WaitAsync(Patience, TestContext.Current.CancellationToken)).ShouldBe(path);
    }

    // Not inlined, so no local variable of the test keeps the watcher reachable.
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static void StartUnreferencedWatcher(string directory, TaskCompletionSource<string> created)
    {
        var watcher = new FileWatcher(new FileWatcherOptions { Path = directory }, TimeProvider.System,
            Microsoft.Extensions.Logging.Abstractions.NullLogger<FileWatcher>.Instance);
        watcher.Created += (_, e) => created.TrySetResult(e.FullPath);
        watcher.Start();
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

    private FileWatcherOptions Options(Action<FileWatcherOptions>? configure = null)
    {
        var options = new FileWatcherOptions { Path = _folder.Path };
        configure?.Invoke(options);
        return options;
    }

    private sealed class ThrowingLogger : Microsoft.Extensions.Logging.ILogger<FileWatcher>
    {
        public IDisposable BeginScope<TState>(TState state)
            where TState : notnull => throw new InvalidOperationException("logger failure");

        public bool IsEnabled(Microsoft.Extensions.Logging.LogLevel logLevel) => true;

        public void Log<TState>(Microsoft.Extensions.Logging.LogLevel logLevel, Microsoft.Extensions.Logging.EventId eventId,
            TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            throw new InvalidOperationException("logger failure");
    }
}
