using Microsoft.Extensions.Time.Testing;
using Viga.IO.FileSystem;

namespace Viga.IO.Tests.FileSystem;

public class FileAvailabilityTests
{
    private static readonly TimeSpan Poll = TimeSpan.FromMilliseconds(250);

    [Fact]
    public void Checks_AreTrueForAFileNoOneHasOpen_EvenWhenItIsEmpty()
    {
        using var folder = new TemporaryDirectory();
        var path = folder.File("empty.txt");

        // Novutils 1.x reported an empty file as not ready for an exclusive read.
        FileAvailability.CanRead(path).ShouldBeTrue();
        FileAvailability.CanReadExclusively(path).ShouldBeTrue();
        FileAvailability.CanWrite(path).ShouldBeTrue();
        FileAvailability.CanOpen(path, FileAccess.ReadWrite, FileShare.None).ShouldBeTrue();
    }

    [Fact]
    public void Checks_AreFalseWhileAnotherHandleWrites()
    {
        using var folder = new TemporaryDirectory();
        var path = folder.File("busy.txt", "data");

        using (new FileStream(path, FileMode.Open, FileAccess.Write, FileShare.Read))
        {
            FileAvailability.CanReadExclusively(path).ShouldBeFalse();
            FileAvailability.CanWrite(path).ShouldBeFalse();
            FileAvailability.CanOpen(path, FileAccess.Read, FileShare.ReadWrite).ShouldBeTrue();

            // Elsewhere .NET locks are advisory and only exclusive access is told apart from shared access.
            FileAvailability.CanRead(path).ShouldBe(!OperatingSystem.IsWindows());
        }

        FileAvailability.CanReadExclusively(path).ShouldBeTrue();
    }

    [Fact]
    public void CanRead_IsTrueWhileAnotherHandleOnlyReads()
    {
        using var folder = new TemporaryDirectory();
        var path = folder.File("shared.txt", "data");

        using (File.OpenRead(path))
        {
            FileAvailability.CanRead(path).ShouldBeTrue();
            FileAvailability.CanReadExclusively(path).ShouldBeFalse();
        }
    }

    [Fact]
    public void CanWrite_DoesNotCreateOrChangeTheFile()
    {
        using var folder = new TemporaryDirectory();
        var path = folder.File("keep.txt", "content");
        var missing = Path.Combine(folder.Path, "missing.txt");

        FileAvailability.CanWrite(path).ShouldBeTrue();
        File.ReadAllText(path).ShouldBe("content");

        Should.Throw<FileNotFoundException>(() => FileAvailability.CanWrite(missing)).FileName.ShouldBe(missing);
        File.Exists(missing).ShouldBeFalse();
    }

    [Fact]
    public void Checks_ThrowForMissingFilesDirectoriesAndBadArguments()
    {
        using var folder = new TemporaryDirectory();
        var path = folder.File("a.txt");

        Should.Throw<FileNotFoundException>(() => FileAvailability.CanRead(Path.Combine(folder.Path, "none.txt")));
        Should.Throw<FileNotFoundException>(() => FileAvailability.CanRead(folder.Path));
        Should.Throw<ArgumentNullException>(() => FileAvailability.CanRead(null!)).ParamName.ShouldBe("path");
        Should.Throw<ArgumentException>(() => FileAvailability.CanRead("")).ParamName.ShouldBe("path");
        Should.Throw<ArgumentOutOfRangeException>(() => FileAvailability.CanOpen(path, 0, FileShare.None))
            .ParamName.ShouldBe("access");
        Should.Throw<ArgumentOutOfRangeException>(() => FileAvailability.CanOpen(path, FileAccess.Read, (FileShare)0x40))
            .ParamName.ShouldBe("share");
    }

    [Fact]
    public async Task WaitUntilCanOpenAsync_ReturnsTrueAtOnceForAFreeFile()
    {
        using var folder = new TemporaryDirectory();
        var path = folder.File("free.txt");

        var task = FileAvailability.WaitUntilCanOpenAsync(path, FileAccess.Read, FileShare.None, TimeSpan.Zero,
            new FakeTimeProvider(), TestContext.Current.CancellationToken);

        task.IsCompletedSuccessfully.ShouldBeTrue();
        (await task).ShouldBeTrue();
    }

    [Fact]
    public async Task WaitUntilCanOpenAsync_ReturnsTrueOnceTheOtherHandleCloses()
    {
        using var folder = new TemporaryDirectory();
        var path = folder.File("written.txt");
        var time = new FakeTimeProvider();
        var writer = new FileStream(path, FileMode.Open, FileAccess.Write, FileShare.None);

        var task = FileAvailability.WaitUntilCanOpenAsync(path, FileAccess.Read, FileShare.None, TimeSpan.FromMinutes(1),
            time, TestContext.Current.CancellationToken);
        for (var step = 0; step < 4; step++)
        {
            await AdvanceAsync(time, task);
        }

        task.IsCompleted.ShouldBeFalse();
        await writer.DisposeAsync();
        await AdvanceUntilCompletedAsync(time, task);

        (await task).ShouldBeTrue();
    }

    [Fact]
    public async Task WaitUntilCanOpenAsync_ReturnsFalseWhenTheTimeoutPasses()
    {
        using var folder = new TemporaryDirectory();
        var path = folder.File("locked.txt");
        var time = new FakeTimeProvider();
        using var writer = new FileStream(path, FileMode.Open, FileAccess.Write, FileShare.None);

        var immediate = FileAvailability.WaitUntilCanOpenAsync(path, FileAccess.Read, FileShare.None, TimeSpan.Zero, time,
            TestContext.Current.CancellationToken);
        immediate.IsCompletedSuccessfully.ShouldBeTrue();
        (await immediate).ShouldBeFalse();

        var start = time.GetTimestamp();
        var task = FileAvailability.WaitUntilCanOpenAsync(path, FileAccess.Read, FileShare.None, TimeSpan.FromMilliseconds(600),
            time, TestContext.Current.CancellationToken);
        await AdvanceUntilCompletedAsync(time, task);

        (await task).ShouldBeFalse();
        time.GetElapsedTime(start).ShouldBeGreaterThanOrEqualTo(TimeSpan.FromMilliseconds(600));
    }

    [Fact]
    public async Task WaitUntilCanOpenAsync_StopsWhenCanceled()
    {
        using var folder = new TemporaryDirectory();
        var path = folder.File("locked.txt");
        using var writer = new FileStream(path, FileMode.Open, FileAccess.Write, FileShare.None);
        using var cancellation = new CancellationTokenSource();

        var task = FileAvailability.WaitUntilCanOpenAsync(path, FileAccess.Read, FileShare.None, TimeSpan.FromMinutes(1),
            new FakeTimeProvider(), cancellation.Token);
        await cancellation.CancelAsync();

        var exception = await Record.ExceptionAsync(() => task);
        exception.ShouldNotBeNull().ShouldBeAssignableTo<OperationCanceledException>();
    }

    [Fact]
    public async Task WaitUntilCanOpenAsync_ThrowsWhenTheFileIsDeletedWhileWaiting()
    {
        using var folder = new TemporaryDirectory();
        var path = folder.File("temporary.txt");
        var time = new FakeTimeProvider();
        var writer = new FileStream(path, FileMode.Open, FileAccess.Write, FileShare.Delete);

        var task = FileAvailability.WaitUntilCanOpenAsync(path, FileAccess.Read, FileShare.None, TimeSpan.FromMinutes(1),
            time, TestContext.Current.CancellationToken);
        File.Delete(path);
        await writer.DisposeAsync();
        await AdvanceUntilCompletedAsync(time, task);

        await Should.ThrowAsync<FileNotFoundException>(() => task);
    }

    [Fact]
    public void WaitUntilCanOpenAsync_ChecksArgumentsBeforeReturningATask()
    {
        using var folder = new TemporaryDirectory();
        var path = folder.File("a.txt");
        var time = new FakeTimeProvider();
        var token = TestContext.Current.CancellationToken;

        Should.Throw<ArgumentOutOfRangeException>(() =>
        {
            _ = FileAvailability.WaitUntilCanOpenAsync(path, FileAccess.Read, FileShare.None, TimeSpan.FromTicks(-1), time, token);
        }).ParamName.ShouldBe("timeout");
        Should.Throw<ArgumentNullException>(() =>
        {
            _ = FileAvailability.WaitUntilCanOpenAsync(path, FileAccess.Read, FileShare.None, TimeSpan.Zero, null!, token);
        }).ParamName.ShouldBe("timeProvider");
    }

    [Fact]
    public async Task WaitUntilCanOpenAsync_FailsTheTaskForAMissingFile()
    {
        using var folder = new TemporaryDirectory();

        // A missing file is a run-time condition, not a bad argument, so it fails the task.
        var task = FileAvailability.WaitUntilCanOpenAsync(Path.Combine(folder.Path, "none"), FileAccess.Read,
            FileShare.None, TimeSpan.Zero, new FakeTimeProvider(), TestContext.Current.CancellationToken);

        await Should.ThrowAsync<FileNotFoundException>(() => task);
    }

    [Fact]
    public async Task WaitUntilCanOpenAsync_EndsExactlyAtTheTimeout()
    {
        using var folder = new TemporaryDirectory();
        var path = folder.File("locked.txt");
        var time = new FakeTimeProvider();
        using var writer = new FileStream(path, FileMode.Open, FileAccess.Write, FileShare.None);

        // Checks at 0, 250 and 500 ms; the last wait is shortened to the 100 ms left.
        var task = FileAvailability.WaitUntilCanOpenAsync(path, FileAccess.Read, FileShare.None, TimeSpan.FromMilliseconds(600),
            time, TestContext.Current.CancellationToken);
        foreach (var step in new[] { 250, 250, 100 })
        {
            await Task.WhenAny(task, Task.Delay(50, TestContext.Current.CancellationToken));
            time.Advance(TimeSpan.FromMilliseconds(step));
        }

        await Task.WhenAny(task, Task.Delay(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken));
        task.IsCompleted.ShouldBeTrue("the wait went past the timeout");
        (await task).ShouldBeFalse();
    }

    [Fact]
    public async Task WaitUntilCanOpenAsync_WithACanceledToken_ThrowsEvenForAFreeFile()
    {
        using var folder = new TemporaryDirectory();
        var path = folder.File("free.txt");
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();

        var exception = await Record.ExceptionAsync(() => FileAvailability.WaitUntilCanOpenAsync(path, FileAccess.Read,
            FileShare.None, TimeSpan.FromSeconds(1), new FakeTimeProvider(), cancellation.Token));

        exception.ShouldNotBeNull().ShouldBeAssignableTo<OperationCanceledException>();
    }

    // The wait loop starts its next delay on a thread-pool thread, so give it a moment before moving the clock.
    private static async Task AdvanceAsync(FakeTimeProvider time, Task task)
    {
        await Task.WhenAny(task, Task.Delay(20, TestContext.Current.CancellationToken));
        time.Advance(Poll);
    }

    private static async Task AdvanceUntilCompletedAsync(FakeTimeProvider time, Task task)
    {
        for (var step = 0; step < 500 && !task.IsCompleted; step++)
        {
            await AdvanceAsync(time, task);
        }

        await Task.WhenAny(task, Task.Delay(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken));
        task.IsCompleted.ShouldBeTrue();
    }
}
