namespace Viga.IO.FileSystem;

// Decides whether a Changed event repeats one raised moments ago for the same path. Only Changed events repeat on
// their own: saving a file raises several. Created, Deleted and Renamed each describe a real transition, so they are
// never dropped, and each one ends the window of its path, so the Changed that follows a transition is kept.
// The window starts at the event that was raised and does not move with the events it drops, so a file written
// without pause still raises one event per window. Entries older than the window are removed once the table grows,
// so it does not grow forever.
internal sealed class DuplicateEventFilter(TimeSpan window, TimeProvider timeProvider)
{
    private const int MinimumPruneThreshold = 1024;

    private readonly Dictionary<string, long> _lastChanged = new(StringComparer.Ordinal);
    private readonly Lock _lock = new();
    private int _pruneThreshold = MinimumPruneThreshold;

    internal int Count
    {
        get
        {
            lock (_lock)
            {
                return _lastChanged.Count;
            }
        }
    }

    public bool ShouldRaise(WatcherChangeTypes type, string path)
    {
        if (window == TimeSpan.Zero)
        {
            return true;
        }

        var now = timeProvider.GetTimestamp();
        lock (_lock)
        {
            if (type != WatcherChangeTypes.Changed)
            {
                _lastChanged.Remove(path);
                return true;
            }

            if (_lastChanged.TryGetValue(path, out var last) && timeProvider.GetElapsedTime(last, now) < window)
            {
                return false;
            }

            if (_lastChanged.Count >= _pruneThreshold)
            {
                Prune(now);
            }

            _lastChanged[path] = now;
            return true;
        }
    }

    private void Prune(long now)
    {
        foreach (var (path, last) in _lastChanged)
        {
            if (timeProvider.GetElapsedTime(last, now) >= window)
            {
                _lastChanged.Remove(path);
            }
        }

        // During a burst of distinct paths nothing is old enough to remove; wait for twice as many before trying again.
        _pruneThreshold = Math.Max(MinimumPruneThreshold, _lastChanged.Count * 2);
    }
}
