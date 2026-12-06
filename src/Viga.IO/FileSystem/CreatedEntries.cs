namespace Viga.IO.FileSystem;

// Remembers the entries reported as created, so a Created for an entry already reported, and not deleted or renamed
// since, is dropped as a repeat. macOS reports a new file as created again with later changes to it, measured up to
// ten seconds after; on Linux, the listing of a new directory reports entries that the system then reports as well.
// An entry is forgotten after the window, which a repeat renews, so the table does not grow forever; past entries
// are removed once it grows. The paths are also kept in order, so what was inside a deleted directory is found
// without going through every path: this runs for every Deleted and Renamed, on the thread that reports them.
internal sealed class CreatedEntries
{
    internal static readonly TimeSpan Window = TimeSpan.FromMinutes(1);

    private const int MinimumPruneThreshold = 1024;

    private readonly TimeProvider _timeProvider;
    private readonly Dictionary<string, long> _created;
    private readonly SortedSet<string> _ordered;
    private readonly Lock _lock = new();
    private int _pruneThreshold = MinimumPruneThreshold;

    public CreatedEntries(TimeProvider timeProvider, bool ignoreCase)
    {
        var comparer = ignoreCase ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
        _timeProvider = timeProvider;
        _created = new Dictionary<string, long>(comparer);
        _ordered = new SortedSet<string>(comparer);
    }

    internal int Count
    {
        get
        {
            lock (_lock)
            {
                // The ordered set, as the dictionary is checked by every lookup.
                return _ordered.Count;
            }
        }
    }

    // Records an entry reported as created; false when it already was.
    public bool TryAdd(string path)
    {
        var now = _timeProvider.GetTimestamp();
        lock (_lock)
        {
            var known = _created.TryGetValue(path, out var reportedAt)
                        && _timeProvider.GetElapsedTime(reportedAt, now) < Window;
            if (_created.Count >= _pruneThreshold)
            {
                Prune(now);
            }

            _created[path] = now;
            _ordered.Add(path);
            return !known;
        }
    }

    // Whether a change the system reported is the Created of an entry already reported as created. A Deleted or a
    // Renamed forgets the entry, with what was inside it.
    public bool IsRepeat(FileSystemEventArgs change)
    {
        switch (change)
        {
            case RenamedEventArgs renamed:
                lock (_lock)
                {
                    // Whatever was at the new path was replaced.
                    ForgetWithContent(renamed.OldFullPath);
                    ForgetWithContent(renamed.FullPath);
                }

                return false;

            case { ChangeType: WatcherChangeTypes.Deleted }:
                lock (_lock)
                {
                    ForgetWithContent(change.FullPath);
                }

                return false;

            case { ChangeType: WatcherChangeTypes.Created }:
                return !TryAdd(change.FullPath);

            default:
                return false;
        }
    }

    public void Clear()
    {
        lock (_lock)
        {
            _created.Clear();
            _ordered.Clear();
        }
    }

    // A deleted or moved directory takes its content along without the system reporting it. In path order, what is
    // inside a directory sorts from its path and a separator up to its path and the character after the separator,
    // which only that one entry can match.
    private void ForgetWithContent(string path)
    {
        Forget(path);
        var separator = System.IO.Path.DirectorySeparatorChar;
        var after = path + (char)(separator + 1);
        foreach (var inside in (List<string>)[.. _ordered.GetViewBetween(path + separator, after)])
        {
            if (_ordered.Comparer.Compare(inside, after) != 0)
            {
                Forget(inside);
            }
        }
    }

    private void Forget(string path)
    {
        _created.Remove(path);
        _ordered.Remove(path);
    }

    private void Prune(long now)
    {
        foreach (var (path, reportedAt) in _created)
        {
            if (_timeProvider.GetElapsedTime(reportedAt, now) >= Window)
            {
                Forget(path);
            }
        }

        // During a burst nothing is old enough to remove; wait for twice as many before trying again.
        _pruneThreshold = Math.Max(MinimumPruneThreshold, _created.Count * 2);
    }
}
