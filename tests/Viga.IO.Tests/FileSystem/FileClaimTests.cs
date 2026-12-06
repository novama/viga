using Viga.IO.FileSystem;

namespace Viga.IO.Tests.FileSystem;

public sealed class FileClaimTests : IDisposable
{
    private readonly TemporaryDirectory _folder = new();

    public void Dispose() => _folder.Dispose();

    private string Inbox => Directory.CreateDirectory(Path.Combine(_folder.Path, "inbox")).FullName;

    private string Processing => Path.Combine(_folder.Path, "processing");

    [Fact]
    public void TryClaim_MovesTheFileIntoTheClaimDirectory()
    {
        var path = InboxFile("movie.mkv", "data");

        FileClaim.TryClaim(path, Processing, out var claimed).ShouldBeTrue();

        claimed.ShouldBe(Path.Combine(Processing, "movie.mkv"));
        File.ReadAllText(claimed).ShouldBe("data");
        File.Exists(path).ShouldBeFalse();
    }

    [Fact]
    public void TryClaim_CreatesTheClaimDirectory()
    {
        var path = InboxFile("a.txt");
        var nested = Path.Combine(_folder.Path, "work", "processing");

        FileClaim.TryClaim(path, nested, out var claimed).ShouldBeTrue();

        claimed.ShouldBe(Path.Combine(nested, "a.txt"));
    }

    [Fact]
    public void TryClaim_ReturnsFalse_WhenTheFileIsGone()
    {
        FileClaim.TryClaim(Path.Combine(Inbox, "none.txt"), Processing, out var claimed).ShouldBeFalse();

        claimed.ShouldBeNull();
    }

    [Fact]
    public void TryClaim_ReturnsFalse_ForTheSecondOfTwoClaims()
    {
        var path = InboxFile("a.txt");

        FileClaim.TryClaim(path, Processing, out _).ShouldBeTrue();
        FileClaim.TryClaim(path, Processing, out var second).ShouldBeFalse();

        second.ShouldBeNull();
    }

    [Fact]
    public void TryClaim_NumbersTheName_WhenItIsTakenInTheClaimDirectory()
    {
        Directory.CreateDirectory(Processing);
        File.WriteAllText(Path.Combine(Processing, "report.pdf"), "old");
        File.WriteAllText(Path.Combine(Processing, "report (1).pdf"), "old");
        var path = InboxFile("report.pdf", "new");

        FileClaim.TryClaim(path, Processing, out var claimed).ShouldBeTrue();

        claimed.ShouldBe(Path.Combine(Processing, "report (2).pdf"));
        File.ReadAllText(claimed).ShouldBe("new");
        File.ReadAllText(Path.Combine(Processing, "report.pdf")).ShouldBe("old");
    }

    [Fact]
    public void TryClaim_NumbersTheName_WhenADirectoryHasIt()
    {
        Directory.CreateDirectory(Path.Combine(Processing, "a.txt"));
        var path = InboxFile("a.txt");

        FileClaim.TryClaim(path, Processing, out var claimed).ShouldBeTrue();

        claimed.ShouldBe(Path.Combine(Processing, "a (1).txt"));
    }

    [Fact]
    public void TryClaim_NumbersANameThatIsAllExtension_AtTheEnd()
    {
        Directory.CreateDirectory(Processing);
        File.WriteAllText(Path.Combine(Processing, ".env"), "old");
        var path = InboxFile(".env");

        FileClaim.TryClaim(path, Processing, out var claimed).ShouldBeTrue();

        claimed.ShouldBe(Path.Combine(Processing, ".env (1)"));
    }

    [Fact]
    public void TryClaim_LeavesNothingButTheItem_InTheClaimDirectory()
    {
        var path = InboxFile("a.txt");

        FileClaim.TryClaim(path, Processing, out _).ShouldBeTrue();

        Directory.GetFileSystemEntries(Processing).Select(Path.GetFileName).ShouldBe(["a.txt"]);
    }

    [Fact]
    public void TryClaim_AcceptsARelativeClaimDirectory_AndReturnsAFullPath()
    {
        var path = InboxFile("a.txt");
        var relative = Path.GetRelativePath(Environment.CurrentDirectory, Processing);

        FileClaim.TryClaim(path, relative, out var claimed).ShouldBeTrue();

        claimed.ShouldBe(Path.Combine(Processing, "a.txt"));
    }

    [Fact]
    public void TryClaim_ReturnsFalse_WhileAnotherClaimOfTheSameFileHoldsTheLock()
    {
        var path = InboxFile("a.txt");
        Directory.CreateDirectory(Processing);
        var lockPath = FileClaim.LockPath(Processing, path);

        using (new FileStream(lockPath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None))
        {
            FileClaim.TryClaim(path, Processing, out var claimed).ShouldBeFalse();
            claimed.ShouldBeNull();
        }

        File.Exists(path).ShouldBeTrue();
    }

    [Fact]
    public void TryClaim_TakesOverALockLeftByAClaimThatCrashed()
    {
        var path = InboxFile("a.txt");
        Directory.CreateDirectory(Processing);
        var lockPath = FileClaim.LockPath(Processing, path);
        File.WriteAllText(lockPath, string.Empty);

        FileClaim.TryClaim(path, Processing, out var claimed).ShouldBeTrue();

        claimed.ShouldBe(Path.Combine(Processing, "a.txt"));
        File.Exists(lockPath).ShouldBeFalse();
    }

    [Fact]
    public void TheLock_DependsOnTheWholeSourcePath()
    {
        var first = FileClaim.LockPath(Processing, Path.Combine(_folder.Path, "one", "a.txt"));
        var second = FileClaim.LockPath(Processing, Path.Combine(_folder.Path, "two", "a.txt"));

        first.ShouldNotBe(second);
        Path.GetDirectoryName(first).ShouldBe(Processing);
        Path.GetFileName(first).ShouldStartWith(".");
        Path.GetFileName(first).ShouldEndWith(".claim");
    }

    [Fact]
    public void TheLock_IgnoresCaseWhereTheSystemDoes()
    {
        var lower = FileClaim.LockPath(Processing, Path.Combine(_folder.Path, "a.txt"));
        var upper = FileClaim.LockPath(Processing, Path.Combine(_folder.Path, "A.TXT"));

        (lower == upper).ShouldBe(OperatingSystem.IsWindows() || OperatingSystem.IsMacOS());
    }

    [Fact]
    public async Task ConcurrentClaimsOfTheSameFile_HaveExactlyOneWinner()
    {
        for (var round = 0; round < 100; round++)
        {
            var inbox = Directory.CreateDirectory(Path.Combine(_folder.Path, $"race-{round}")).FullName;
            var path = Path.Combine(inbox, "item.mkv");
            File.WriteAllText(path, "x");
            var processing = Path.Combine(inbox, "processing");
            var winners = 0;
            using var start = new Barrier(8);

            await Task.WhenAll(Enumerable.Range(0, 8).Select(claimer => Task.Factory.StartNew(() =>
            {
                start.SignalAndWait(TestContext.Current.CancellationToken);
                if (FileClaim.TryClaim(path, processing, out _))
                {
                    Interlocked.Increment(ref winners);
                }
            }, TestContext.Current.CancellationToken, TaskCreationOptions.LongRunning, TaskScheduler.Default)));

            winners.ShouldBe(1, $"round {round}");
            Directory.GetFileSystemEntries(processing).Length.ShouldBe(1, $"round {round}");
        }
    }

    [Fact]
    public async Task ConcurrentClaimsOfTheSameDirectory_HaveExactlyOneWinner()
    {
        for (var round = 0; round < 100; round++)
        {
            var inbox = Directory.CreateDirectory(Path.Combine(_folder.Path, $"race-{round}")).FullName;
            var path = Directory.CreateDirectory(Path.Combine(inbox, "Dracula (1931)")).FullName;
            File.WriteAllText(Path.Combine(path, "movie.mkv"), "x");
            var processing = Path.Combine(inbox, "processing");
            var winners = 0;
            using var start = new Barrier(8);

            await Task.WhenAll(Enumerable.Range(0, 8).Select(claimer => Task.Factory.StartNew(() =>
            {
                start.SignalAndWait(TestContext.Current.CancellationToken);
                if (FileClaim.TryClaimDirectory(path, processing, out _))
                {
                    Interlocked.Increment(ref winners);
                }
            }, TestContext.Current.CancellationToken, TaskCreationOptions.LongRunning, TaskScheduler.Default)));

            winners.ShouldBe(1, $"round {round}");
            Directory.GetFileSystemEntries(processing).Length.ShouldBe(1, $"round {round}");
        }
    }

    [Fact]
    public void TryClaim_OfAFileStillBeingWritten_ThrowsOnWindows_AndMovesItElsewhere()
    {
        var path = InboxFile("busy.mkv");

        using (new FileStream(path, FileMode.Open, FileAccess.Write, FileShare.Read))
        {
            if (OperatingSystem.IsWindows())
            {
                Should.Throw<IOException>(() => FileClaim.TryClaim(path, Processing, out _));
                File.Exists(path).ShouldBeTrue();
            }
            else
            {
                // Locks are advisory: the system cannot tell that another program is still writing.
                FileClaim.TryClaim(path, Processing, out _).ShouldBeTrue();
            }
        }

        Directory.GetFiles(Processing, ".*.claim").ShouldBeEmpty();
    }

    [Fact]
    public void TryClaimDirectory_MovesTheDirectoryWithItsContent()
    {
        var path = Directory.CreateDirectory(Path.Combine(Inbox, "Dracula (1931)")).FullName;
        File.WriteAllText(Path.Combine(path, "movie.mkv"), "m");
        File.WriteAllText(Path.Combine(path, "movie.es.srt"), "s");

        FileClaim.TryClaimDirectory(path, Processing, out var claimed).ShouldBeTrue();

        claimed.ShouldBe(Path.Combine(Processing, "Dracula (1931)"));
        Directory.GetFiles(claimed).Select(Path.GetFileName).Order(StringComparer.Ordinal).ShouldBe(["movie.es.srt", "movie.mkv"]);
        Directory.Exists(path).ShouldBeFalse();
    }

    [Fact]
    public void TryClaimDirectory_NumbersTheWholeName_EvenWithDotsInIt()
    {
        Directory.CreateDirectory(Path.Combine(Processing, "Movie.2020.1080p"));
        var path = Directory.CreateDirectory(Path.Combine(Inbox, "Movie.2020.1080p")).FullName;

        FileClaim.TryClaimDirectory(path, Processing, out var claimed).ShouldBeTrue();

        claimed.ShouldBe(Path.Combine(Processing, "Movie.2020.1080p (1)"));
    }

    [Fact]
    public void TryClaimDirectory_AcceptsATrailingSeparator()
    {
        var path = Directory.CreateDirectory(Path.Combine(Inbox, "movie")).FullName;

        FileClaim.TryClaimDirectory(path + Path.DirectorySeparatorChar, Processing, out var claimed).ShouldBeTrue();

        claimed.ShouldBe(Path.Combine(Processing, "movie"));
    }

    [Fact]
    public void TryClaimDirectory_ReturnsFalse_WhenTheDirectoryIsGone() =>
        FileClaim.TryClaimDirectory(Path.Combine(Inbox, "none"), Processing, out _).ShouldBeFalse();

    [Fact]
    public void TryClaim_RejectsADirectory_AndTryClaimDirectoryRejectsAFile()
    {
        var directory = Directory.CreateDirectory(Path.Combine(Inbox, "movie")).FullName;
        var file = InboxFile("a.txt");

        Should.Throw<ArgumentException>(() => FileClaim.TryClaim(directory, Processing, out _)).ParamName.ShouldBe("path");
        Should.Throw<ArgumentException>(() => FileClaim.TryClaimDirectory(file, Processing, out _)).ParamName.ShouldBe("path");
    }

    [Fact]
    public void TheClaimDirectory_CannotBeTheDirectoryTheItemIsIn()
    {
        var path = InboxFile("a.txt");

        Should.Throw<ArgumentException>(() => FileClaim.TryClaim(path, Inbox, out _)).ParamName.ShouldBe("claimDirectory");
        Should.Throw<ArgumentException>(() => FileClaim.TryClaim(path, Inbox + Path.DirectorySeparatorChar, out _))
            .ParamName.ShouldBe("claimDirectory");
    }

    [Fact]
    public void ADirectoryCannotBeClaimedIntoItself()
    {
        var path = Directory.CreateDirectory(Path.Combine(Inbox, "movie")).FullName;

        Should.Throw<ArgumentException>(() => FileClaim.TryClaimDirectory(path, path, out _)).ParamName.ShouldBe("claimDirectory");
        Should.Throw<ArgumentException>(() => FileClaim.TryClaimDirectory(path, Path.Combine(path, "processing"), out _))
            .ParamName.ShouldBe("claimDirectory");
        Directory.Exists(path).ShouldBeTrue();
    }

    [Fact]
    public void ADirectoryNextToTheClaimedOne_WithALongerName_IsNotInsideIt()
    {
        var path = Directory.CreateDirectory(Path.Combine(Inbox, "movie")).FullName;

        FileClaim.TryClaimDirectory(path, Path.Combine(Inbox, "movie-processing"), out var claimed).ShouldBeTrue();

        claimed.ShouldBe(Path.Combine(Inbox, "movie-processing", "movie"));
    }

    [Fact]
    public void ARootCannotBeClaimed()
    {
        var root = Path.GetPathRoot(_folder.Path).ShouldNotBeNull();

        Should.Throw<ArgumentException>(() => FileClaim.TryClaimDirectory(root, Processing, out _)).ParamName.ShouldBe("path");
    }

    [Fact]
    public void AClaimDirectoryOnAnotherVolume_IsRejected_BeforeAnythingIsCreated()
    {
        var path = InboxFile("a.txt");
        var roots = Drives.Current().ConvertAll(drive => drive.Root);
        var source = Drives.VolumeOf(path, roots, Drives.IgnoreCase);
        var other = roots.FirstOrDefault(root =>
            Drives.VolumeOf(Path.Combine(root, "x"), roots, Drives.IgnoreCase) != source);
        Assert.SkipWhen(other is null, "The system lists a single volume.");
        var claimDirectory = Path.Combine(other!, $"viga-claim-{Guid.NewGuid():N}", "processing");

        Should.Throw<ArgumentException>(() => FileClaim.TryClaim(path, claimDirectory, out _)).ParamName.ShouldBe("claimDirectory");

        Directory.Exists(Path.GetDirectoryName(claimDirectory)).ShouldBeFalse();
        File.Exists(path).ShouldBeTrue();
    }

    [Fact]
    public void Arguments_AreValidated()
    {
        Should.Throw<ArgumentNullException>(() => FileClaim.TryClaim(null!, Processing, out _)).ParamName.ShouldBe("path");
        Should.Throw<ArgumentNullException>(() => FileClaim.TryClaim("a.txt", null!, out _)).ParamName.ShouldBe("claimDirectory");
        Should.Throw<ArgumentException>(() => FileClaim.TryClaim(" ", Processing, out _)).ParamName.ShouldBe("path");
        Should.Throw<ArgumentException>(() => FileClaim.TryClaimDirectory("a", "", out _)).ParamName.ShouldBe("claimDirectory");
    }

    [Theory]
    [InlineData(@"C:\inbox\a.txt", @"C:\processing", true)]
    [InlineData(@"C:\inbox\a.txt", @"D:\processing", false)]
    [InlineData(@"c:\inbox\a.txt", @"C:\processing", true)]
    [InlineData("/data/inbox/a.txt", "/data/processing", true)]
    [InlineData("/data/inbox/a.txt", "/media/usb1/processing", false)]
    [InlineData("/media/usb1/inbox/a.txt", "/media/usb1/processing", true)]
    [InlineData("/media/usb10/inbox/a.txt", "/media/usb1/processing", false)]
    public void TheVolumeOfAPath_IsTheDeepestDriveThatContainsIt(string source, string claimDirectory, bool same)
    {
        // Deepest first, so taking the last root that matches would give a wrong answer.
        string[] roots = ["/media/usb1", @"C:\", @"D:\", "/"];
        var ignoreCase = source.Contains('\\', StringComparison.Ordinal);

        (Drives.VolumeOf(source, roots, ignoreCase) == Drives.VolumeOf(claimDirectory, roots, ignoreCase)).ShouldBe(same);
    }

    [Fact]
    public void APathOnNoKnownDrive_UsesItsRoot()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "UNC shares are Windows paths.");
        string[] roots = [@"C:\"];

        Drives.VolumeOf(@"\\server\share\inbox", roots, ignoreCase: true)
            .ShouldBe(Drives.VolumeOf(@"\\SERVER\Share\processing", roots, ignoreCase: true));
        Drives.VolumeOf(@"\\server\share\inbox", roots, ignoreCase: true)
            .ShouldNotBe(Drives.VolumeOf(@"\\other\share\inbox", roots, ignoreCase: true));
    }

    private string InboxFile(string name, string content = "")
    {
        var path = Path.Combine(Inbox, name);
        File.WriteAllText(path, content);
        return path;
    }
}
