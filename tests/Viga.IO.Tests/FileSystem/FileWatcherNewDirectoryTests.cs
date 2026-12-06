using Microsoft.Extensions.Logging.Testing;
using Microsoft.Extensions.Time.Testing;
using Viga.IO.FileSystem;

namespace Viga.IO.Tests.FileSystem;

// Linux watches a new directory only after it reports it, so what is created in it at once goes unreported; the
// watcher lists the new directory and reports what it finds. These tests simulate the system and turn the listing on
// whatever the system, so they run everywhere.
public sealed class FileWatcherNewDirectoryTests : IDisposable
{
    private readonly TemporaryDirectory _folder = new();
    private readonly FakeTimeProvider _time = new();
    private readonly FakeLogger<FileWatcher> _logger = new();
    private readonly List<string> _raised = [];

    public void Dispose() => _folder.Dispose();

    [Fact]
    public void NewDirectories_AreListedOnLinuxOnly()
    {
        using var watcher = new FileWatcher(new FileWatcherOptions { Path = _folder.Path }, _time, _logger);

        watcher.ListsNewDirectories.ShouldBe(OperatingSystem.IsLinux());
    }

    [Fact]
    public async Task ANewDirectory_IsListed_AndWhatIsInsideIsReportedAsCreated_ParentsFirst()
    {
        Make("d0/g.txt", "d0/nested/f.txt", "d0/nested/deeper/h.txt");
        await using var watcher = Listing(Options());
        watcher.Start();

        watcher.OnWatcherEvent(Created("d0"));
        await watcher.WhenQueueHandledAsync();

        _raised.ShouldBe(
            Names("Created d0", "Created d0/g.txt", "Created d0/nested", "Created d0/nested/f.txt",
                "Created d0/nested/deeper", "Created d0/nested/deeper/h.txt"),
            ignoreOrder: true);
        _raised[0].ShouldBe(Name("Created d0"));
        foreach (var entry in _raised.Skip(1))
        {
            var parent = Path.GetDirectoryName(entry["Created ".Length..]).ShouldNotBeNull();
            _raised.IndexOf("Created " + parent).ShouldBeLessThan(_raised.IndexOf(entry), entry);
        }
    }

    [Fact]
    public async Task TheSystemReportingAListedEntryAfterwards_DoesNotReportItTwice()
    {
        Make("d0/nested/f.txt");
        await using var watcher = Listing(Options());
        watcher.Start();
        watcher.OnWatcherEvent(Created("d0"));

        watcher.OnWatcherEvent(Created("d0/nested"));
        watcher.OnWatcherEvent(Created("d0/nested/f.txt"));
        await watcher.WhenQueueHandledAsync();

        _raised.ShouldBe(Names("Created d0", "Created d0/nested", "Created d0/nested/f.txt"));
    }

    [Fact]
    public async Task ARepeatedDirectory_IsListedAgain_ForWhatWasCreatedInItSinceTheFirstListing()
    {
        // Linux may start watching the inner directory only when it reports it, after the first listing.
        Make("d0/nested/f.txt");
        await using var watcher = Listing(Options());
        watcher.Start();
        watcher.OnWatcherEvent(Created("d0"));
        Make("d0/nested/late.txt");

        watcher.OnWatcherEvent(Created("d0/nested"));
        watcher.OnWatcherEvent(Created("d0/nested/late.txt"));
        await watcher.WhenQueueHandledAsync();

        _raised.ShouldBe(Names("Created d0", "Created d0/nested", "Created d0/nested/f.txt", "Created d0/nested/late.txt"));
    }

    [Fact]
    public async Task AListedEntryDeletedAndCreatedAgain_IsReportedAgain()
    {
        Make("d0/f.txt");
        await using var watcher = Listing(Options());
        watcher.Start();
        watcher.OnWatcherEvent(Created("d0"));

        watcher.OnWatcherEvent(new FileSystemEventArgs(WatcherChangeTypes.Deleted, _folder.Path, Name("d0/f.txt")));
        watcher.OnWatcherEvent(Created("d0/f.txt"));
        await watcher.WhenQueueHandledAsync();

        _raised.ShouldBe(Names("Created d0", "Created d0/f.txt", "Deleted d0/f.txt", "Created d0/f.txt"));
    }

    [Fact]
    public async Task OnlyEntriesThatMatchTheFilters_AreReported_FromEverySubdirectory()
    {
        Make("new/a.csv", "new/b.txt", "new/sub/c.csv", "new/sub.csv/d.txt");
        var options = Options();
        options.Filters.Add("*.csv");
        options.Filters.Add("new");
        await using var watcher = Listing(options);
        watcher.Start();

        watcher.OnWatcherEvent(Created("new"));
        await watcher.WhenQueueHandledAsync();

        _raised.ShouldBe(Names("Created new", "Created new/a.csv", "Created new/sub/c.csv", "Created new/sub.csv"),
            ignoreOrder: true);
    }

    [Theory]
    [InlineData(NotifyFilters.FileName, "Created d0/f.txt")]
    [InlineData(NotifyFilters.DirectoryName, "Created d0/nested")]
    public async Task TheNotifyFilter_DecidesWhetherFilesOrDirectoriesAreReported(NotifyFilters filter, string expected)
    {
        Make("d0/f.txt", "d0/nested/");
        var options = Options();
        options.NotifyFilter = filter;
        await using var watcher = Listing(options);
        watcher.Start();

        watcher.OnWatcherEvent(Created("d0"));
        await watcher.WhenQueueHandledAsync();

        _raised.ShouldBe(Names("Created d0", expected));
    }

    [Fact]
    public async Task OnlyACreatedDirectory_IsListed()
    {
        // Its content is already watched; listing it again would report that content again.
        Make("d0/f.txt");
        await using var watcher = Listing(Options());
        watcher.Start();

        watcher.OnWatcherEvent(new FileSystemEventArgs(WatcherChangeTypes.Changed, _folder.Path, "d0"));
        watcher.OnWatcherEvent(new RenamedEventArgs(WatcherChangeTypes.Renamed, _folder.Path, "d0", "old"));
        await watcher.WhenQueueHandledAsync();

        _raised.ShouldBeEmpty();
    }

    [Fact]
    public async Task WithoutSubdirectories_NothingIsListed()
    {
        Make("d0/f.txt");
        var options = Options();
        options.IncludeSubdirectories = false;
        await using var watcher = Listing(options);
        watcher.Start();

        watcher.OnWatcherEvent(Created("d0"));
        await watcher.WhenQueueHandledAsync();

        _raised.ShouldBe(Names("Created d0"));
    }

    [Fact]
    public async Task AFileOrAnEntryAlreadyGone_IsNotListed()
    {
        Make("f.txt");
        await using var watcher = Listing(Options());
        watcher.Start();

        watcher.OnWatcherEvent(Created("f.txt"));
        watcher.OnWatcherEvent(Created("gone"));
        await watcher.WhenQueueHandledAsync();

        _raised.ShouldBe(Names("Created f.txt", "Created gone"));
    }

    [Fact]
    public async Task ASubdirectoryDeletedDuringTheListing_IsSkipped_AndTheRestIsListed()
    {
        Make("d0/a/f.txt", "d0/b/g.txt");
        await using var watcher = Listing(Options());
        watcher.BeforeListing = directory =>
        {
            if (Path.GetFileName(directory) == "a")
            {
                Directory.Delete(directory, recursive: true);
            }
        };
        watcher.Start();

        watcher.OnWatcherEvent(Created("d0"));
        await watcher.WhenQueueHandledAsync();

        _raised.ShouldBe(Names("Created d0", "Created d0/a", "Created d0/b", "Created d0/b/g.txt"), ignoreOrder: true);
    }

    [Fact]
    public async Task ALinkToADirectory_IsReported_ButNotFollowed()
    {
        using var outside = new TemporaryDirectory();
        File.WriteAllText(Path.Combine(outside.Path, "x.txt"), "x");
        Make("d0/");
        try
        {
            Directory.CreateSymbolicLink(Path.Combine(_folder.Path, "d0", "link"), outside.Path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Windows lets only administrators and developer mode create links.
            Assert.Skip($"Cannot create a link here: {exception.Message}");
        }

        await using var watcher = Listing(Options());
        watcher.Start();

        watcher.OnWatcherEvent(Created("d0"));
        await watcher.WhenQueueHandledAsync();

        _raised.ShouldBe(Names("Created d0", "Created d0/link"));
    }

    [Fact]
    public async Task LostEvents_ForgetWhatWasListed()
    {
        Make("d0/f.txt");
        await using var watcher = Listing(Options());
        watcher.Start();
        watcher.OnWatcherEvent(Created("d0"));

        watcher.OnWatcherError(new ErrorEventArgs(new InternalBufferOverflowException()));
        watcher.OnWatcherEvent(Created("d0/f.txt"));
        await watcher.WhenQueueHandledAsync();

        _raised.Count(entry => entry == Name("Created d0/f.txt")).ShouldBe(2);
    }

    [Fact]
    public async Task ARestart_ForgetsWhatWasListed()
    {
        Make("d0/f.txt");
        await using var watcher = Listing(Options());
        watcher.Start();
        watcher.OnWatcherEvent(Created("d0"));
        await watcher.WhenQueueHandledAsync();
        watcher.Stop();

        watcher.Start();
        watcher.OnWatcherEvent(Created("d0/f.txt"));
        await watcher.WhenQueueHandledAsync();

        _raised.Count(entry => entry == Name("Created d0/f.txt")).ShouldBe(2);
    }

    [Fact]
    public async Task AListedEntry_HasTheNameAndPathTheSystemWouldGive()
    {
        Make("d0/f.txt");
        await using var watcher = Listing(Options());
        var created = new List<FileSystemEventArgs>();
        watcher.Created += (_, e) => created.Add(e);
        watcher.Start();

        watcher.OnWatcherEvent(Created("d0"));
        await watcher.WhenQueueHandledAsync();

        var listed = created[1];
        listed.Name.ShouldBe(Name("d0/f.txt"));
        listed.FullPath.ShouldBe(Path.Combine(_folder.Path, "d0", "f.txt"));
        listed.ChangeType.ShouldBe(WatcherChangeTypes.Created);
    }

    private FileWatcher Listing(FileWatcherOptions options)
    {
        var watcher = new FileWatcher(options, _time, _logger) { IgnoreSystemEvents = true, ListsNewDirectories = true };
        watcher.Created += (_, e) => _raised.Add("Created " + e.Name);
        watcher.Deleted += (_, e) => _raised.Add("Deleted " + e.Name);
        return watcher;
    }

    private FileWatcherOptions Options() => new() { Path = _folder.Path, IncludeSubdirectories = true };

    // Creates files, or directories for paths that end with a slash, with their parent directories.
    private void Make(params string[] paths)
    {
        foreach (var path in paths)
        {
            var full = Path.Combine(_folder.Path, Name(path));
            if (path.EndsWith('/'))
            {
                Directory.CreateDirectory(full);
                continue;
            }

            Directory.CreateDirectory(Path.GetDirectoryName(full).ShouldNotBeNull());
            File.WriteAllText(full, "x");
        }
    }

    private FileSystemEventArgs Created(string path) => new(WatcherChangeTypes.Created, _folder.Path, Name(path));

    private static string Name(string path) => path.Replace('/', Path.DirectorySeparatorChar).TrimEnd(Path.DirectorySeparatorChar);

    private static string[] Names(params string[] entries) => [.. entries.Select(Name)];
}
