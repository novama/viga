using System.Text;
using Viga.IO.FileSystem;

namespace Viga.IO.Tests.FileSystem;

public sealed class AtomicFileTests : IDisposable
{
    private readonly TemporaryDirectory _folder = new();

    public void Dispose() => _folder.Dispose();

    [Fact]
    public async Task WriteAllBytesAsync_CreatesTheFile_AndLeavesNoTemporaryFile()
    {
        var path = Path.Combine(_folder.Path, "data.bin");

        await AtomicFile.WriteAllBytesAsync(path, new byte[] { 1, 2, 3 }, TestContext.Current.CancellationToken);

        (await File.ReadAllBytesAsync(path, TestContext.Current.CancellationToken)).ShouldBe([1, 2, 3]);
        Directory.GetFileSystemEntries(_folder.Path).Select(Path.GetFileName).ShouldBe(["data.bin"]);
    }

    [Fact]
    public async Task WriteAllTextAsync_ReplacesAnExistingFile_WithTheGivenEncoding()
    {
        var path = _folder.File("data.csv", "old");

        await AtomicFile.WriteAllTextAsync(path, "nuevo", Encoding.Unicode, TestContext.Current.CancellationToken);

        (await File.ReadAllBytesAsync(path, TestContext.Current.CancellationToken)).ShouldBe(Encoding.Unicode.GetPreamble()
            .Concat(Encoding.Unicode.GetBytes("nuevo")).ToArray());
        Directory.GetFileSystemEntries(_folder.Path).Length.ShouldBe(1);
    }

    [Fact]
    public async Task WriteAsync_GivesTheCallerAStream()
    {
        var path = Path.Combine(_folder.Path, "data.txt");

        await AtomicFile.WriteAsync(path, async (stream, cancellationToken) =>
        {
            await stream.WriteAsync("abc"u8.ToArray(), cancellationToken);
            await stream.WriteAsync("def"u8.ToArray(), cancellationToken);
        }, TestContext.Current.CancellationToken);

        (await File.ReadAllTextAsync(path, TestContext.Current.CancellationToken)).ShouldBe("abcdef");
    }

    [Fact]
    public async Task AFailingWrite_LeavesTheOldFileAndNoTemporaryFile()
    {
        var path = _folder.File("data.csv", "old");

        var exception = await Should.ThrowAsync<InvalidOperationException>(() => AtomicFile.WriteAsync(path, async (stream, cancellationToken) =>
        {
            await stream.WriteAsync("half"u8.ToArray(), cancellationToken);
            throw new InvalidOperationException("broken");
        }, TestContext.Current.CancellationToken));

        exception.Message.ShouldBe("broken");
        (await File.ReadAllTextAsync(path, TestContext.Current.CancellationToken)).ShouldBe("old");
        Directory.GetFileSystemEntries(_folder.Path).Select(Path.GetFileName).ShouldBe(["data.csv"]);
    }

    [Fact]
    public async Task ACanceledWrite_LeavesTheOldFileAndNoTemporaryFile()
    {
        var path = _folder.File("data.csv", "old");
        using var cancellation = new CancellationTokenSource();

        await Should.ThrowAsync<OperationCanceledException>(() => AtomicFile.WriteAsync(path, async (stream, cancellationToken) =>
        {
            await stream.WriteAsync("new"u8.ToArray(), cancellationToken);
            await cancellation.CancelAsync();
        }, cancellation.Token));

        (await File.ReadAllTextAsync(path, TestContext.Current.CancellationToken)).ShouldBe("old");
        Directory.GetFileSystemEntries(_folder.Path).Length.ShouldBe(1);
    }

    [Fact]
    public async Task AnAlreadyCanceledToken_WritesNothing()
    {
        var path = Path.Combine(_folder.Path, "data.csv");

        await Should.ThrowAsync<OperationCanceledException>(() =>
            AtomicFile.WriteAllBytesAsync(path, new byte[] { 1 }, new CancellationToken(canceled: true)));

        Directory.GetFileSystemEntries(_folder.Path).ShouldBeEmpty();
    }

    [Fact]
    public async Task TheTemporaryFile_IsHidden_AndDoesNotMatchTheExtensionOfTheTarget()
    {
        var path = Path.Combine(_folder.Path, "data.csv");
        string? temporary = null;

        await AtomicFile.WriteAsync(path, (_, _) =>
        {
            temporary = Directory.GetFiles(_folder.Path).ShouldHaveSingleItem();
            return Task.CompletedTask;
        }, TestContext.Current.CancellationToken);

        var name = Path.GetFileName(temporary).ShouldNotBeNull();
        name.ShouldStartWith(".data.csv.");
        name.ShouldEndWith(".tmp");
        System.IO.Enumeration.FileSystemName.MatchesSimpleExpression("*.csv", name).ShouldBeFalse();
    }

    [Fact]
    public async Task AMissingDirectory_Throws()
    {
        var path = Path.Combine(_folder.Path, "missing", "data.csv");

        await Should.ThrowAsync<DirectoryNotFoundException>(() =>
            AtomicFile.WriteAllBytesAsync(path, new byte[] { 1 }, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ReplacingAFileThatIsOpen_ThrowsOnWindows_AndKeepsTheOldContent()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Elsewhere a rename replaces a file that is open.");
        var path = _folder.File("data.csv", "old");

        using (new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            await Should.ThrowAsync<UnauthorizedAccessException>(() =>
                AtomicFile.WriteAllBytesAsync(path, "new"u8.ToArray(), TestContext.Current.CancellationToken));
        }

        (await File.ReadAllTextAsync(path, TestContext.Current.CancellationToken)).ShouldBe("old");
        Directory.GetFileSystemEntries(_folder.Path).Length.ShouldBe(1);
    }

    [Fact]
    public async Task ReadersNeverSeeAHalfWrittenFile()
    {
        var path = _folder.File("data.txt", new string('a', 100_000));
        using var stop = new CancellationTokenSource();
        var torn = 0;
        var reads = 0;
        var reader = Task.Run(() =>
        {
            while (!stop.IsCancellationRequested)
            {
                try
                {
                    var content = File.ReadAllText(path);
                    Interlocked.Increment(ref reads);
                    if (content.Length != 100_000 || content.Distinct().Count() != 1)
                    {
                        Interlocked.Increment(ref torn);
                    }
                }
                catch (IOException)
                {
                    // On Windows the file can be in the middle of being replaced.
                }
                catch (UnauthorizedAccessException)
                {
                }
            }
        }, TestContext.Current.CancellationToken);

        for (var round = 0; round < 200; round++)
        {
            try
            {
                await AtomicFile.WriteAllTextAsync(path, new string(round % 2 == 0 ? 'b' : 'a', 100_000), Encoding.UTF8,
                    TestContext.Current.CancellationToken);
            }
            catch (UnauthorizedAccessException)
            {
                // On Windows the reader can hold the file while it is replaced.
            }
        }

        await stop.CancelAsync();
        await reader;
        torn.ShouldBe(0);
        reads.ShouldBeGreaterThan(0);
        Directory.GetFileSystemEntries(_folder.Path).Length.ShouldBe(1);
    }

    [Fact]
    public async Task Arguments_AreValidated()
    {
        var path = Path.Combine(_folder.Path, "a.txt");

        (await Should.ThrowAsync<ArgumentNullException>(() =>
            AtomicFile.WriteAllBytesAsync(null!, new byte[] { 1 }, TestContext.Current.CancellationToken))).ParamName.ShouldBe("path");
        (await Should.ThrowAsync<ArgumentException>(() =>
            AtomicFile.WriteAllBytesAsync(" ", new byte[] { 1 }, TestContext.Current.CancellationToken))).ParamName.ShouldBe("path");
        (await Should.ThrowAsync<ArgumentNullException>(() =>
            AtomicFile.WriteAllTextAsync(path, null!, Encoding.UTF8, TestContext.Current.CancellationToken))).ParamName.ShouldBe("contents");
        (await Should.ThrowAsync<ArgumentNullException>(() =>
            AtomicFile.WriteAllTextAsync(path, "x", null!, TestContext.Current.CancellationToken))).ParamName.ShouldBe("encoding");
        (await Should.ThrowAsync<ArgumentNullException>(() =>
            AtomicFile.WriteAsync(path, null!, TestContext.Current.CancellationToken))).ParamName.ShouldBe("write");
        (await Should.ThrowAsync<ArgumentException>(() =>
            AtomicFile.WriteAllBytesAsync(_folder.Path + Path.DirectorySeparatorChar, new byte[] { 1 },
                TestContext.Current.CancellationToken))).ParamName.ShouldBe("path");
    }
}
