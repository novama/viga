namespace Viga.IO.FileSystem;

// Tracks files that are being written and reports each one when its due time comes: a quiet period after its last
// change, or a longer delay when it was still in use. One timer serves every file: it fires at the earliest due
// time, reports what is due and re-arms for the next.
internal sealed class ReadyTracker : IDisposable
{
    private readonly Dictionary<string, long> _due = new(StringComparer.Ordinal);
    private readonly TimeSpan _quietPeriod;
    private readonly TimeProvider _timeProvider;
    private readonly Action<string> _onDue;
    private readonly ITimer _timer;
    private readonly Lock _lock = new();
    private bool _armed;
    private long _armedDue;
    private bool _disposed;

    public ReadyTracker(TimeSpan quietPeriod, TimeProvider timeProvider, Action<string> onDue)
    {
        _quietPeriod = quietPeriod;
        _timeProvider = timeProvider;
        _onDue = onDue;
        _timer = timeProvider.CreateTimer(_ => OnTimer(), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
    }

    internal int Count
    {
        get
        {
            lock (_lock)
            {
                return _due.Count;
            }
        }
    }

    // Starts or restarts the quiet period of a file.
    public void Touch(string path) => Schedule(path, _quietPeriod);

    // Checks the file again after a delay, for a file that was still in use.
    public void Retry(string path, TimeSpan delay) => Schedule(path, delay);

    public void Forget(string path)
    {
        lock (_lock)
        {
            _due.Remove(path);
        }
    }

    // True when the file changed again after it was reported as due, so that report is out of date.
    public bool IsPending(string path)
    {
        lock (_lock)
        {
            return _due.ContainsKey(path);
        }
    }

    public void Clear()
    {
        lock (_lock)
        {
            _due.Clear();
        }
    }

    public void Dispose()
    {
        lock (_lock)
        {
            _disposed = true;
            _due.Clear();
        }

        _timer.Dispose();
    }

    private void Schedule(string path, TimeSpan delay)
    {
        lock (_lock)
        {
            if (_disposed)
            {
                return;
            }

            var due = _timeProvider.GetTimestamp() + (long)(delay.TotalSeconds * _timeProvider.TimestampFrequency);
            _due[path] = due;
            if (!_armed || due < _armedDue)
            {
                _armed = true;
                _armedDue = due;
                _timer.Change(delay, Timeout.InfiniteTimeSpan);
            }
        }
    }

    private void OnTimer()
    {
        var due = new List<string>();
        lock (_lock)
        {
            _armed = false;
            if (_disposed)
            {
                return;
            }

            var now = _timeProvider.GetTimestamp();
            var next = long.MaxValue;
            foreach (var (path, dueAt) in _due)
            {
                if (dueAt <= now)
                {
                    due.Add(path);
                    _due.Remove(path);
                }
                else if (dueAt < next)
                {
                    next = dueAt;
                }
            }

            if (next != long.MaxValue)
            {
                _armed = true;
                _armedDue = next;
                _timer.Change(_timeProvider.GetElapsedTime(now, next), Timeout.InfiniteTimeSpan);
            }
        }

        foreach (var path in due)
        {
            _onDue(path);
        }
    }
}
