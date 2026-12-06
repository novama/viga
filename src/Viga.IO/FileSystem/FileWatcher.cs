using System.Collections.Concurrent;
using System.IO.Enumeration;
using System.Runtime.InteropServices;
using System.Threading.Channels;
using Microsoft.Extensions.Logging;

namespace Viga.IO.FileSystem;

/// <summary>
///     Watches a directory and reports files and directories that are created, changed, deleted or renamed, without
///     the lost events, repeated events and crashes of a bare <see cref="FileSystemWatcher" />.
/// </summary>
/// <remarks>
///     <para>Compared with <see cref="FileSystemWatcher" />, a file watcher:</para>
///     <list type="bullet">
///         <item>
///             takes each change from the system and queues it at once, so a slow handler delays later changes instead
///             of overflowing the system buffer and losing them;
///         </item>
///         <item>
///             runs the handlers one at a time, in the order the changes happened, on a background task, so handlers
///             never run in parallel;
///         </item>
///         <item>drops a <see cref="Changed" /> event that repeats one reported for the same path less than
///             <see cref="FileWatcherOptions.DuplicateEventWindow" /> ago;</item>
///         <item>
///             drops a <see cref="Created" /> event for an entry already reported as created and not deleted or
///             renamed since, which macOS sends with later changes to a new file, up to seconds after; an entry is
///             remembered for a minute after it was last reported, and everything is forgotten after events may have
///             been lost;
///         </item>
///         <item>
///             can raise <see cref="FileReady" /> once a file stops changing and can be opened exclusively, so a file
///             is not processed while it is still being written;
///         </item>
///         <item>
///             resumes on its own when the system stops it, for example when the directory is deleted and created
///             again or a network share comes back, and lists the directory again after events may have been lost;
///         </item>
///         <item>can report the matching files that already exist when it starts;</item>
///         <item>
///             catches exceptions thrown by handlers, logs them and raises <see cref="HandlerFailed" />, instead of
///             letting them end the process;
///         </item>
///         <item>accepts asynchronous handlers through <see cref="Subscribe" />, awaited in order;</item>
///         <item>logs what it does through <see cref="ILogger" />.</item>
///     </list>
///     <para>
///         The queue has no size limit, so no change is dropped while handlers catch up; a warning is logged when
///         10,000 changes are waiting. Each change goes first to the event for its kind and then to the handlers added
///         with <see cref="Subscribe" />. Changes made while the watcher is stopped are not reported. A running
///         watcher stays alive even when nothing references it; stop or dispose it to release it.
///         <see cref="DisposeAsync" /> also waits for the handler that is running.
///     </para>
///     <para>
///         On Linux the system starts watching a new directory only as it reports it, so what is created in it at
///         once goes unreported. With <see cref="FileWatcherOptions.IncludeSubdirectories" />, the watcher lists each
///         new directory there and reports as <see cref="Created" /> what it finds, as the Linux manual advises for
///         inotify. An entry renamed during that listing can be reported both ways. Linux reports a directory moved
///         into the watched tree as created, so its content is reported too.
///     </para>
///     <para>
///         Windows and macOS report a directory moved into the watched tree, but not the files inside it; with
///         <see cref="FileWatcherOptions.IncludeSubdirectories" />, <see cref="FileReady" /> and the periodic listing
///         still cover those files. The system applies the filters to directory names too, so with a filter such as
///         <c>*.csv</c> a new directory is not reported, nor listed on Linux, and only
///         <see cref="FileWatcherOptions.PeriodicRescanInterval" /> finds the files in it.
///     </para>
/// </remarks>
/// <example>
///     <code>
///     var options = new FileWatcherOptions { Path = @"C:\Inbox", ReportReadyFiles = true };
///     options.Filters.Add("*.csv");
///     await using var watcher = new FileWatcher(options, TimeProvider.System, logger);
///     using var subscription = watcher.Subscribe(async (change, cancellationToken) =>
///     {
///         if (change.Kind == FileChangeKind.Ready)
///         {
///             await ImportAsync(change.FullPath, cancellationToken);
///         }
///     });
///     watcher.Start();
///     </code>
/// </example>
public sealed partial class FileWatcher : IDisposable, IAsyncDisposable
{
    private const int BacklogWarningThreshold = 10_000;
    private const int ReadyAttemptsBeforeNotice = 10;

    // The longest interval a timer accepts.
    private static readonly TimeSpan MaxInterval = TimeSpan.FromMilliseconds(uint.MaxValue - 1);

    // Lists one directory of a new directory; the watcher goes down the subdirectories itself.
    private static readonly EnumerationOptions ListingOptions = new()
    {
        IgnoreInaccessible = true,
        AttributesToSkip = 0,
        MatchType = MatchType.Simple,
    };

    // A file still in use is checked again after the quiet period a few times, which covers a short lock such as an
    // antivirus scan of a new file, then twice as long each time, up to this.
    private static readonly TimeSpan MaxReadyRetryDelay = TimeSpan.FromSeconds(30);
    private const int ReadyRetriesAtQuietPeriod = 3;

    // Lets DisposeAsync know it is called from a handler, where waiting for the handler would never end.
    private static readonly AsyncLocal<FileWatcher?> CurrentPump = new();

    private readonly FileSystemWatcher _watcher;

    // Watches the parent directory for the watched one being deleted, moved or replaced: the system watcher reports
    // none of that on Linux, nor a move on Windows. Null for a root directory or when the parent cannot be watched.
    private readonly FileSystemWatcher? _parentWatcher;
    private readonly string _trimmedPath;
    private readonly DuplicateEventFilter _duplicates;

    // The entries reported as created, so a Created that repeats one is dropped: macOS repeats them, and Linux reports
    // again what the listing of a new directory found first.
    private readonly CreatedEntries _created;
    private readonly ReadyTracker? _ready;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger _logger;
    private readonly string[] _filters;
    private readonly bool _ignoreCase = OperatingSystem.IsWindows() || OperatingSystem.IsMacOS();
    private readonly bool _includeSubdirectories;
    private readonly ExistingFilesReport _reportExistingFiles;
    private readonly bool _rescanAfterEventLoss;
    private readonly TimeSpan _readyQuietPeriod;
    private readonly TimeSpan _recoveryInterval;
    private readonly TimeSpan _periodicRescanInterval;
    private readonly TimeSpan _directoryCheckInterval;
    private readonly int _maxPendingChanges;
    private readonly Channel<WorkItem> _queue =
        Channel.CreateUnbounded<WorkItem>(new UnboundedChannelOptions { SingleReader = true });
    private readonly Lock _lock = new();
    private readonly Task _pump;

    // Paths with a ReadyItem in the queue, so a file is not checked twice for one quiet period.
    private readonly ConcurrentDictionary<string, byte> _readyQueued = new(StringComparer.Ordinal);

    // Failed exclusive-open checks per path, for the backoff; only the queue task uses it.
    private readonly Dictionary<string, int> _readyAttempts = new(StringComparer.Ordinal);

    // Length and last write time of each file when FileReady was last raised for it, so a late notification of a
    // change that had already happened does not report the same file again; only the queue task uses it.
    private readonly Dictionary<string, (long Length, DateTime LastWriteTimeUtc)> _lastReady = new(StringComparer.Ordinal);

    private Func<FileChange, CancellationToken, Task>[] _subscribers = [];
    private CancellationTokenSource _runCancellation = new();
    private ITimer? _recoveryTimer;
    private ITimer? _rescanTimer;
    private ITimer? _directoryCheckTimer;

    // The creation time, in ticks, of the directory the run watches, when DirectoryCheckInterval compares it; 0 when
    // unknown. Written with the lock held, read by the check without it.
    private long _directoryCreatedTicks;
    private GCHandle _keepAlive;

    // Length and last write time of the files found by the last listing, kept only for periodic listings; only the
    // queue task uses it.
    private Dictionary<string, (long Length, DateTime LastWriteTimeUtc)> _snapshot = new(StringComparer.Ordinal);
    private int _generation;
    private volatile bool _running;
    private bool _disposed;
    private int _backlog;
    private int _backlogWarned;
    private int _eventLossScanPending;
    private int _periodicScanPending;

    // Changes in the queue, counted only when MaxPendingChanges is set.
    private int _pendingChanges;

    // The run whose queue filled up, while its new changes are dropped; zero otherwise. Runs start at one.
    private int _overflowGeneration;
    private int _droppedChanges;

    // Set once the loss of the system watcher is reported, until it resumes or the run ends.
    private int _lossReported;

    // Set while the system watcher is being enabled: the system can report a failure through the Error event,
    // synchronously, instead of throwing.
    private volatile bool _enabling;
    private volatile Exception? _enableError;

    /// <summary>
    ///     Creates a stopped watcher; call <see cref="Start" /> to begin watching.
    /// </summary>
    /// <param name="options">The settings. They are copied, so later changes to the instance have no effect.</param>
    /// <param name="timeProvider">The clock for the time settings of the options, such as <see cref="TimeProvider.System" />.</param>
    /// <param name="logger">The logger, such as one from dependency injection or <c>NullLogger&lt;FileWatcher&gt;.Instance</c>.</param>
    /// <exception cref="ArgumentNullException"><paramref name="options" />, <paramref name="timeProvider" /> or <paramref name="logger" /> is null.</exception>
    /// <exception cref="ArgumentException">
    ///     <see cref="FileWatcherOptions.Path" /> is empty, a filter is null or empty, or another setting is out of range.
    /// </exception>
    /// <exception cref="DirectoryNotFoundException">The directory in <see cref="FileWatcherOptions.Path" /> does not exist.</exception>
    public FileWatcher(FileWatcherOptions options, TimeProvider timeProvider, ILogger<FileWatcher> logger)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(timeProvider);
        ArgumentNullException.ThrowIfNull(logger);
        ThrowIfInvalid(options);

        Path = System.IO.Path.GetFullPath(options.Path);
        Name = string.IsNullOrWhiteSpace(options.Name) ? Path : options.Name;
        _filters = options.Filters.Count == 0 ? ["*"] : [.. options.Filters.Select(filter => filter == "*.*" ? "*" : filter)];
        _includeSubdirectories = options.IncludeSubdirectories;
        _reportExistingFiles = options.ReportExistingFiles;
        _rescanAfterEventLoss = options.RescanAfterEventLoss;
        _readyQuietPeriod = options.ReadyQuietPeriod;
        _recoveryInterval = options.RecoveryInterval;
        _periodicRescanInterval = options.PeriodicRescanInterval;
        _directoryCheckInterval = options.DirectoryCheckInterval;
        _maxPendingChanges = options.MaxPendingChanges;
        _timeProvider = timeProvider;
        _logger = new GuardedLogger(logger);
        _duplicates = new DuplicateEventFilter(options.DuplicateEventWindow, timeProvider);
        _created = new CreatedEntries(timeProvider, _ignoreCase);
        if (options.ReportReadyFiles)
        {
            _ready = new ReadyTracker(options.ReadyQuietPeriod, timeProvider, path => Capture(path, OnQuiet));
        }

        _watcher = new FileSystemWatcher(Path)
        {
            IncludeSubdirectories = options.IncludeSubdirectories,
            NotifyFilter = options.NotifyFilter,
            InternalBufferSize = options.InternalBufferSize,
        };
        foreach (var filter in _filters)
        {
            _watcher.Filters.Add(filter);
        }

        // These run on the system's thread: they only queue work, and an exception must not reach that thread,
        // where nothing catches it and it would end the process.
        _watcher.Created += (_, e) => CaptureFromSystem(e, OnWatcherEvent);
        _watcher.Changed += (_, e) => CaptureFromSystem(e, OnWatcherEvent);
        _watcher.Deleted += (_, e) => CaptureFromSystem(e, OnWatcherEvent);
        _watcher.Renamed += (_, e) => CaptureFromSystem(e, OnWatcherEvent);
        _watcher.Error += (_, e) => CaptureFromSystem(e, OnWatcherError);
        _trimmedPath = System.IO.Path.TrimEndingDirectorySeparator(Path);
        _parentWatcher = CreateParentWatcher();

        // Handlers must not run inside the creator's context: its AsyncLocal values and current Activity, such as
        // those of the web request that happened to create the watcher.
        using (ExecutionContext.SuppressFlow())
        {
            _pump = Task.Run(PumpAsync);
        }
    }

    /// <summary>
    ///     Occurs when a file or directory is created.
    /// </summary>
    public event EventHandler<FileSystemEventArgs>? Created;

    /// <summary>
    ///     Occurs when a file or directory changes, in the ways chosen by <see cref="FileWatcherOptions.NotifyFilter" />.
    /// </summary>
    public event EventHandler<FileSystemEventArgs>? Changed;

    /// <summary>
    ///     Occurs when a file or directory is deleted.
    /// </summary>
    public event EventHandler<FileSystemEventArgs>? Deleted;

    /// <summary>
    ///     Occurs when a file or directory is renamed.
    /// </summary>
    public event EventHandler<RenamedEventArgs>? Renamed;

    /// <summary>
    ///     Occurs when a file stopped changing and can be opened exclusively, when
    ///     <see cref="FileWatcherOptions.ReportReadyFiles" /> is set. It occurs again if the file changes later.
    /// </summary>
    public event EventHandler<FileReadyEventArgs>? FileReady;

    /// <summary>
    ///     Occurs after <see cref="Start" /> and after the directory is listed again, when
    ///     <see cref="FileWatcherOptions.ReportExistingFiles" /> asks for it and matching files exist.
    /// </summary>
    public event EventHandler<ExistingFilesFoundEventArgs>? ExistingFilesFound;

    /// <summary>
    ///     Occurs when changes may have been lost or the watcher stopped working: when too many changes at once
    ///     overflow the system buffer (<see cref="InternalBufferOverflowException" />), when the system stops the
    ///     watcher, and when listing the directory fails. The watcher recovers on its own; see
    ///     <see cref="FileWatcherOptions.RecoveryInterval" /> and <see cref="FileWatcherOptions.RescanAfterEventLoss" />.
    /// </summary>
    public event EventHandler<ErrorEventArgs>? Error;

    /// <summary>
    ///     Occurs when a handler of another event, or one added with <see cref="Subscribe" />, throws. The exception
    ///     is also logged.
    /// </summary>
    public event EventHandler<FileWatcherHandlerFailedEventArgs>? HandlerFailed;

    /// <summary>
    ///     Gets the name of the watcher: <see cref="FileWatcherOptions.Name" />, or the full path when it is empty.
    /// </summary>
    public string Name { get; }

    /// <summary>
    ///     Gets the full path of the directory being watched.
    /// </summary>
    public string Path { get; }

    /// <summary>
    ///     Gets whether the watcher was started and not stopped. It stays true while the watcher recovers from an
    ///     error.
    /// </summary>
    public bool IsRunning => _running;

    // Lets tests feed simulated system events through the hooks below without real ones getting in the way.
    internal bool IgnoreSystemEvents { get; set; }

    /// <summary>
    ///     Adds an asynchronous handler for every change: created, changed, deleted, renamed, existing and ready.
    /// </summary>
    /// <param name="handler">
    ///     The handler. It is awaited before the next change is reported. Its token is canceled when the watcher
    ///     stops or is disposed.
    /// </param>
    /// <returns>An object that removes the handler when disposed.</returns>
    /// <remarks>
    ///     Existing files are reported one by one, whatever <see cref="FileWatcherOptions.ReportExistingFiles" /> says
    ///     about the <see cref="ExistingFilesFound" /> event, and only when it is not
    ///     <see cref="ExistingFilesReport.None" />.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="handler" /> is null.</exception>
    public IDisposable Subscribe(Func<FileChange, CancellationToken, Task> handler)
    {
        ArgumentNullException.ThrowIfNull(handler);
        lock (_lock)
        {
            _subscribers = [.. _subscribers, handler];
        }

        return new Subscription(this, handler);
    }

    /// <summary>
    ///     Starts reporting changes. The existing files are then reported in the background if
    ///     <see cref="FileWatcherOptions.ReportExistingFiles" /> or <see cref="FileWatcherOptions.ReportReadyFiles" />
    ///     asks for it. Calling it while the watcher runs does nothing.
    /// </summary>
    /// <remarks>
    ///     Watching starts before the directory is listed, so no file is missed; a file created during the listing can
    ///     be reported both ways.
    /// </remarks>
    /// <exception cref="ObjectDisposedException">The watcher was disposed.</exception>
    /// <exception cref="FileNotFoundException">The directory no longer exists or cannot be watched.</exception>
    public void Start()
    {
        int generation;
        lock (_lock)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_running)
            {
                return;
            }

            // The run exists before the system watcher is enabled, so the first changes it reports belong to it.
            generation = Interlocked.Increment(ref _generation);
            _runCancellation = new CancellationTokenSource();

            // A loss seen by the stopped run as it stopped must not hide one in this run, nor an entry it reported be
            // taken for a repeat: changes made while stopped, deletions included, are not reported.
            Volatile.Write(ref _lossReported, 0);
            _created.Clear();
            _running = true;
            try
            {
                EnableSystemWatcher();
            }
            catch
            {
                _running = false;
                Interlocked.Increment(ref _generation);
                throw;
            }

            _keepAlive = GCHandle.Alloc(this);
            RestartParentWatcher();
            if (_periodicRescanInterval > TimeSpan.Zero)
            {
                _rescanTimer = _timeProvider.CreateTimer(_ => Capture(0, _ => OnRescanTimer()), null,
                    _periodicRescanInterval, _periodicRescanInterval);
            }

            if (_directoryCheckInterval > TimeSpan.Zero)
            {
                RememberDirectory();
                _directoryCheckTimer = _timeProvider.CreateTimer(_ => Capture(0, _ => CheckDirectory()), null,
                    _directoryCheckInterval, _directoryCheckInterval);
            }
        }

        LogStarted(_logger, Name, Path);
        if (_periodicRescanInterval == TimeSpan.Zero && IsNetworkPath(Path))
        {
            LogNetworkShare(_logger, Name, Path);
        }

        if (ReportsFiles)
        {
            Enqueue(new ScanItem(generation, ScanReason.Start));
        }
    }

    /// <summary>
    ///     Stops reporting changes: changes not reported yet are discarded and the token of a running asynchronous
    ///     handler is canceled. Calling it while the watcher is stopped or disposed does nothing.
    /// </summary>
    /// <remarks>
    ///     It does not wait for the handler that is running; <see cref="DisposeAsync" /> does. The token is canceled on a
    ///     thread-pool thread, so the handler's cancellation code never runs on, blocks or throws into the caller.
    /// </remarks>
    public void Stop()
    {
        CancellationTokenSource runCancellation;
        lock (_lock)
        {
            if (_disposed || !_running)
            {
                return;
            }

            runCancellation = StopRun();
        }

        CancelInBackground(runCancellation);
        LogStopped(_logger, Name);
    }

    /// <summary>
    ///     Stops the watcher and releases its resources, without waiting for the handler that is running.
    /// </summary>
    public void Dispose() => BeginDispose();

    /// <summary>
    ///     Stops the watcher, releases its resources and waits for the handler that is running to finish.
    /// </summary>
    /// <returns>A task that completes when no handler is running.</returns>
    /// <remarks>
    ///     Called from a handler, or from work that a handler started, it does not wait: the handler could be waiting
    ///     for it, and then neither would ever finish.
    /// </remarks>
    public async ValueTask DisposeAsync()
    {
        BeginDispose();
        if (CurrentPump.Value != this)
        {
            await _pump.ConfigureAwait(false);
        }
    }

    // Test hooks: the system watcher calls these, and tests call them to simulate the system.
    internal void OnWatcherEvent(FileSystemEventArgs e)
    {
        // Running first, then the generation: a change seen during Stop gets the stopped run's generation, which the
        // queue task discards because the watcher is no longer running.
        if (!_running)
        {
            return;
        }

        var generation = Volatile.Read(ref _generation);
        AfterGenerationRead?.Invoke();
        if (_created.IsRepeat(e))
        {
            LogDuplicate(_logger, Name, e.ChangeType, e.FullPath);
        }
        else
        {
            Accept(e, generation);
        }

        // Linux starts watching a new directory before it reports it, but what was created in it before that goes
        // unreported. Listing it now finds that; what is created after is reported by the system, and dropped above
        // when the listing found it first. A repeated directory is listed again: Linux may have started watching it
        // only now, after an earlier listing. This runs on the thread that reports the changes, so the listed entries
        // follow the directory in the queue. Checking that it is a directory saves listing every new file, which
        // fails with an exception.
        if (ListsNewDirectories && _includeSubdirectories && e.ChangeType == WatcherChangeTypes.Created
            && Directory.Exists(e.FullPath))
        {
            ListNewDirectory(e.FullPath, generation);
        }
    }

    // Queues a change reported by the system, or found by listing a new directory.
    private void Accept(FileSystemEventArgs e, int generation)
    {
        // The ready tracker sees every change, also the repeats dropped below, so the quiet period restarts.
        if (_ready is not null)
        {
            if (e is RenamedEventArgs renamed)
            {
                _ready.Forget(renamed.OldFullPath);
                if (MatchesFilters(renamed.FullPath))
                {
                    _ready.Touch(renamed.FullPath);
                }
            }
            else if (e.ChangeType == WatcherChangeTypes.Deleted)
            {
                _ready.Forget(e.FullPath);
            }
            else
            {
                _ready.Touch(e.FullPath);
            }
        }

        if (!_duplicates.ShouldRaise(e.ChangeType, e.FullPath))
        {
            LogDuplicate(_logger, Name, e.ChangeType, e.FullPath);
            return;
        }

        if (TryReserveChange(generation))
        {
            Enqueue(new ChangeItem(generation, e));
        }
    }

    // Reports as created what is in a new directory and its subdirectories, parents first, the way the system would:
    // the entries that match the filters, files and directories as the notify filter asks. Every subdirectory is
    // listed, as the system watches every one; links to directories are not followed.
    private void ListNewDirectory(string directory, int generation)
    {
        var notifyFilter = _watcher.NotifyFilter;
        var reportsFiles = (notifyFilter & NotifyFilters.FileName) != 0;
        var reportsDirectories = (notifyFilter & NotifyFilters.DirectoryName) != 0;
        var pending = new Queue<string>([directory]);
        while (pending.TryDequeue(out var current))
        {
            BeforeListing?.Invoke(current);
            List<FileSystemInfo> entries;
            try
            {
                entries = [.. new DirectoryInfo(current).EnumerateFileSystemInfos("*", ListingOptions)];
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // Deleted or replaced since it was found: the system reports that.
                continue;
            }

            foreach (var entry in entries)
            {
                var isDirectory = entry is DirectoryInfo;
                if (isDirectory && (entry.Attributes & FileAttributes.ReparsePoint) == 0)
                {
                    pending.Enqueue(entry.FullName);
                }

                if (!(isDirectory ? reportsDirectories : reportsFiles) || !MatchesFilters(entry.FullName))
                {
                    continue;
                }

                // Built like the system builds its own, so the repeat it reports has the same path.
                var created = new FileSystemEventArgs(WatcherChangeTypes.Created, _watcher.Path,
                    System.IO.Path.GetRelativePath(_watcher.Path, entry.FullName));
                if (_created.TryAdd(created.FullPath))
                {
                    Accept(created, generation);
                }
            }
        }
    }

    internal void OnWatcherError(ErrorEventArgs e)
    {
        if (_enabling)
        {
            _enableError = e.GetException();
            return;
        }

        if (!_running)
        {
            return;
        }

        var exception = e.GetException();
        if (exception is not InternalBufferOverflowException && Interlocked.Exchange(ref _lossReported, 1) == 1)
        {
            // Already recovering, or about to: the same loss, reported again by the system or by the parent
            // watcher, often at the same moment on another thread.
            return;
        }

        var generation = Volatile.Read(ref _generation);
        LogWatcherError(_logger, exception, Name);
        Enqueue(new ErrorItem(generation, e));
        if (exception is InternalBufferOverflowException)
        {
            // A lost Deleted would leave an entry behind, and its next Created would be taken for a repeat.
            _created.Clear();
            RequestScan(generation, ScanReason.EventLoss);
            return;
        }

        BeginRecovery();
    }

    // The parent watcher calls this; tests call it to simulate the parent.
    internal void OnParentEvent(FileSystemEventArgs e)
    {
        // Created at its path means the directory was deleted and made again without the system saying so; renamed
        // onto its path means it was replaced.
        var lost = e is RenamedEventArgs renamed
            ? IsWatchedPath(renamed.OldFullPath) || IsWatchedPath(renamed.FullPath)
            : e.ChangeType is WatcherChangeTypes.Deleted or WatcherChangeTypes.Created && IsWatchedPath(e.FullPath);
        if (lost)
        {
            OnDirectoryLost();
        }
    }

    // Runs in OnWatcherEvent right after the generation is read, so tests can stop the run at that point.
    internal Action? AfterGenerationRead { get; set; }

    // Lists each new directory and reports what the system did not; only Linux needs it, tests turn it on elsewhere.
    internal bool ListsNewDirectories { get; set; } = OperatingSystem.IsLinux();

    // Runs before each directory of a new directory is listed, so tests can change it at that point.
    internal Action<string>? BeforeListing { get; set; }

    // Tells whether a path is on a network share; tests replace it.
    internal Func<string, bool> IsNetworkPath { get; set; } = IsOnNetworkDrive;

    // Whether a path is on a network share: a UNC path, or a path on a drive or mount point of type Network. The
    // deepest drive that contains the path decides, because a mount point can sit inside another drive.
    internal static bool IsOnNetworkDrive(string path, IEnumerable<(string Root, DriveType Type)> drives, bool ignoreCase)
    {
        if (path.StartsWith(@"\\?\UNC\", StringComparison.OrdinalIgnoreCase)
            || path.StartsWith(@"\\.\UNC\", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (path.StartsWith(@"\\?\", StringComparison.Ordinal) || path.StartsWith(@"\\.\", StringComparison.Ordinal))
        {
            path = path[4..];
        }
        else if (path.StartsWith(@"\\", StringComparison.Ordinal))
        {
            return true;
        }

        var list = drives.ToList();
        var deepest = Drives.FindDeepest(path, list.ConvertAll(drive => drive.Root), ignoreCase);
        return deepest >= 0 && list[deepest].Type == DriveType.Network;
    }

    private static bool IsOnNetworkDrive(string path)
    {
        try
        {
            return IsOnNetworkDrive(path, Drives.Current(), OperatingSystem.IsWindows());
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Only a warning depends on it.
            return false;
        }
    }

    // Completes once every change queued before the call has been handled.
    internal Task WhenQueueHandledAsync()
    {
        var barrier = new BarrierItem(new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously));
        if (!_queue.Writer.TryWrite(barrier))
        {
            return Task.CompletedTask;
        }

        Interlocked.Increment(ref _backlog);
        return barrier.Completion.Task;
    }

    internal void Unsubscribe(Func<FileChange, CancellationToken, Task> handler)
    {
        lock (_lock)
        {
            var index = Array.IndexOf(_subscribers, handler);
            if (index >= 0)
            {
                _subscribers = [.. _subscribers[..index], .. _subscribers[(index + 1)..]];
            }
        }
    }

    private bool ReportsFiles => _reportExistingFiles != ExistingFilesReport.None || _ready is not null;

    private void BeginDispose()
    {
        CancellationTokenSource? runCancellation = null;
        lock (_lock)
        {
            if (_disposed)
            {
                return;
            }

            // In the same lock as the stop, so that Start cannot run in between and leave a disposed watcher running.
            _disposed = true;
            if (_running)
            {
                runCancellation = StopRun();
            }
        }

        if (runCancellation is not null)
        {
            CancelInBackground(runCancellation);
            LogStopped(_logger, Name);
        }

        _queue.Writer.TryComplete();
        _ready?.Dispose();
        _watcher.Dispose();
        _parentWatcher?.Dispose();
    }

    // Ends the current run. Called with the lock held; returns the token source to cancel once the lock is released.
    private CancellationTokenSource StopRun()
    {
        _running = false;
        Interlocked.Increment(ref _generation);
        _recoveryTimer?.Dispose();
        _recoveryTimer = null;
        _rescanTimer?.Dispose();
        _rescanTimer = null;
        _directoryCheckTimer?.Dispose();
        _directoryCheckTimer = null;
        Volatile.Write(ref _eventLossScanPending, 0);
        Volatile.Write(ref _periodicScanPending, 0);
        Volatile.Write(ref _overflowGeneration, 0);
        Volatile.Write(ref _droppedChanges, 0);
        _ready?.Clear();
        _readyQueued.Clear();
        if (_keepAlive.IsAllocated)
        {
            _keepAlive.Free();
        }

        try
        {
            _watcher.EnableRaisingEvents = false;
        }
        catch (Exception exception) when (exception is IOException or ObjectDisposedException)
        {
            // The system already stopped it.
        }

        StopParentWatcher();
        return _runCancellation;
    }

    // Canceling runs the handlers' cancellation callbacks and, often, their continuations. On the caller's thread
    // they would make Stop wait for handler code, block on what the caller holds, or throw into the caller.
    private void CancelInBackground(CancellationTokenSource runCancellation) =>
        ThreadPool.UnsafeQueueUserWorkItem(
            static state => state.Watcher.Cancel(state.RunCancellation), (Watcher: this, RunCancellation: runCancellation),
            preferLocal: false);

    private void Cancel(CancellationTokenSource runCancellation)
    {
        try
        {
            runCancellation.Cancel();
        }
        catch (Exception exception)
        {
            LogHandlerFailed(_logger, exception, Name, "cancellation");
        }
    }

    // Enables the system watcher and checks that it works. Called with the lock held.
    private void EnableSystemWatcher()
    {
        _enableError = null;
        _enabling = true;
        Exception? error;
        try
        {
            _watcher.EnableRaisingEvents = true;
            error = _enableError;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException)
        {
            // macOS throws here what Windows and Linux report through the Error event.
            error = exception;
        }
        finally
        {
            _enabling = false;
        }

        if (error is null && Directory.Exists(Path))
        {
            return;
        }

        try
        {
            _watcher.EnableRaisingEvents = false;
        }
        catch (Exception exception) when (exception is IOException or ObjectDisposedException)
        {
            // Already stopped by the system.
        }

        throw new FileNotFoundException($"The directory to watch is not available: '{Path}'.", Path, error);
    }

    private void BeginRecovery()
    {
        lock (_lock)
        {
            if (!_running || _recoveryTimer is not null)
            {
                return;
            }

            try
            {
                _watcher.EnableRaisingEvents = false;
            }
            catch (Exception exception) when (exception is IOException or ObjectDisposedException)
            {
                // Already stopped by the system.
            }

            _recoveryTimer = _timeProvider.CreateTimer(_ => Capture(0, _ => TryRecover()), null, _recoveryInterval, _recoveryInterval);
        }

        LogRecovering(_logger, Name, _recoveryInterval);
    }

    private void TryRecover()
    {
        int generation;
        lock (_lock)
        {
            if (!_running || _recoveryTimer is null)
            {
                return;
            }

            // The directory may be a new one: what was created in the old one is gone without a Deleted.
            _created.Clear();
            try
            {
                EnableSystemWatcher();
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException)
            {
                LogRecoveryAttemptFailed(_logger, exception, Name);
                return;
            }

            _recoveryTimer.Dispose();
            _recoveryTimer = null;
            Volatile.Write(ref _lossReported, 0);
            RestartParentWatcher();
            if (_directoryCheckInterval > TimeSpan.Zero)
            {
                RememberDirectory();
            }

            generation = Volatile.Read(ref _generation);
        }

        LogRecovered(_logger, Name);
        RequestScan(generation, ScanReason.EventLoss);
    }

    // Queues a listing unless one for the same reason is already waiting: listing again before the first one has
    // run would report every file again.
    private void RequestScan(int generation, ScanReason reason)
    {
        if (!ReportsFiles)
        {
            return;
        }

        if (reason == ScanReason.EventLoss)
        {
            if (_rescanAfterEventLoss && Interlocked.Exchange(ref _eventLossScanPending, 1) == 0)
            {
                Enqueue(new ScanItem(generation, reason));
            }

            return;
        }

        // A waiting listing after event loss covers a periodic one.
        if (Volatile.Read(ref _eventLossScanPending) == 0 && Interlocked.Exchange(ref _periodicScanPending, 1) == 0)
        {
            Enqueue(new ScanItem(generation, reason));
        }
    }

    private void CaptureFromSystem<TEventArgs>(TEventArgs args, Action<TEventArgs> capture)
    {
        if (!IgnoreSystemEvents)
        {
            Capture(args, capture);
        }
    }

    // Runs work that is called by the system watcher or by a timer, on threads where nothing would catch an exception.
    private void Capture<TEventArgs>(TEventArgs args, Action<TEventArgs> capture)
    {
        try
        {
            capture(args);
        }
        catch (Exception exception)
        {
            try
            {
                LogCaptureFailed(_logger, exception, Name);
            }
            catch (Exception)
            {
                // Even a failing logger must not end the process from a system or timer thread.
            }
        }
    }

    private void OnRescanTimer()
    {
        // Skipped while recovering: the listing after the watcher resumes covers that time.
        if (_running && Volatile.Read(ref _recoveryTimer) is null)
        {
            RequestScan(Volatile.Read(ref _generation), ScanReason.Periodic);
        }
    }

    private void OnQuiet(string path)
    {
        if (!_running)
        {
            return;
        }

        var generation = Volatile.Read(ref _generation);
        if (_readyQueued.TryAdd(path, 0))
        {
            Enqueue(new ReadyItem(generation, path));
        }
    }

    private bool MatchesFilters(string fullPath)
    {
        var name = System.IO.Path.GetFileName(fullPath);
        foreach (var filter in _filters)
        {
            if (filter == "*" || FileSystemName.MatchesSimpleExpression(filter, name, _ignoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private bool IsCurrent(int generation) => _running && generation == Volatile.Read(ref _generation);

    private FileSystemWatcher? CreateParentWatcher()
    {
        var parent = System.IO.Path.GetDirectoryName(_trimmedPath);
        var name = System.IO.Path.GetFileName(_trimmedPath);
        if (string.IsNullOrEmpty(parent) || string.IsNullOrEmpty(name))
        {
            return null;
        }

        try
        {
            var watcher = new FileSystemWatcher(parent)
            {
                NotifyFilter = NotifyFilters.DirectoryName,
                IncludeSubdirectories = false,
            };

            // A name with wildcards would match other directories; OnParentEvent compares the full path anyway.
            if (name.AsSpan().IndexOfAny('*', '?') < 0)
            {
                watcher.Filter = name;
            }

            watcher.Created += (_, e) => CaptureFromSystem(e, OnParentEvent);
            watcher.Deleted += (_, e) => CaptureFromSystem(e, OnParentEvent);
            watcher.Renamed += (_, e) => CaptureFromSystem(e, OnParentEvent);
            watcher.Error += (_, e) => CaptureFromSystem(e, OnParentError);
            return watcher;
        }
        catch (ArgumentException exception)
        {
            LogParentNotWatched(_logger, exception, Name);
            return null;
        }
    }

    // Best effort: only noticing a deleted or moved directory depends on it. Restarted, not just enabled, because a
    // watch on a parent that was itself deleted and made again would see nothing. Called with the lock held.
    private void RestartParentWatcher()
    {
        if (_parentWatcher is null)
        {
            return;
        }

        try
        {
            _parentWatcher.EnableRaisingEvents = false;
            _parentWatcher.EnableRaisingEvents = true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException
                                              or System.ComponentModel.Win32Exception or ObjectDisposedException)
        {
            LogParentNotWatched(_logger, exception, Name);
        }
    }

    private void StopParentWatcher()
    {
        if (_parentWatcher is null)
        {
            return;
        }

        try
        {
            _parentWatcher.EnableRaisingEvents = false;
        }
        catch (Exception exception) when (exception is IOException or ObjectDisposedException)
        {
            // Already stopped by the system.
        }
    }

    // The parent watcher calls this; tests call it to simulate the parent.
    internal void OnParentError(ErrorEventArgs e)
    {
        // A lost event of the parent may have been about the watched directory.
        var exception = e.GetException();
        LogParentNotWatched(_logger, exception, Name);
        if (!Directory.Exists(Path))
        {
            OnDirectoryLost();
        }
    }

    // Whether the check compares the creation time of the directory, so a directory deleted and made again between two
    // checks is noticed. Only on macOS: there the creation time changes only with a new directory, while on Linux
    // .NET falls back to a time that changes with the contents, and on Windows a directory made again at once keeps
    // the creation time of the one it replaces. Tests turn it on elsewhere.
    internal bool ChecksDirectoryIdentity { get; set; } = OperatingSystem.IsMacOS();

    // Remembers the directory the run watches, for CheckDirectory. Called with the lock held.
    private void RememberDirectory()
    {
        long created = 0;
        if (ChecksDirectoryIdentity)
        {
            try
            {
                created = Directory.GetCreationTimeUtc(Path).Ticks;
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // Unknown: the check then only tells whether the directory exists.
            }
        }

        Volatile.Write(ref _directoryCreatedTicks, created);
    }

    // The system does not report every way a watched directory goes away. On macOS, deleting or moving a parent of
    // the directory usually raises nothing, in the system watcher or in the parent watcher (a probe saw no event in 60
    // of 60 tries without other activity). On Linux, moving a parent raises nothing: inotify follows the directory to
    // its new path. This finds it, and handles it as a loss the system reported.
    private void CheckDirectory()
    {
        lock (_lock)
        {
            if (!_running || _recoveryTimer is not null)
            {
                return;
            }
        }

        if (!Directory.Exists(Path))
        {
            OnDirectoryLost();
            return;
        }

        var remembered = Volatile.Read(ref _directoryCreatedTicks);
        if (remembered == 0)
        {
            return;
        }

        try
        {
            if (Directory.GetCreationTimeUtc(Path).Ticks != remembered)
            {
                OnDirectoryLost();
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Gone between the two calls; the next check finds it.
        }
    }

    // Handled as an error of the system watcher, which ignores it while stopped or already recovering.
    private void OnDirectoryLost() =>
        OnWatcherError(new ErrorEventArgs(new DirectoryNotFoundException(
            $"The watched directory was deleted, moved or replaced: '{Path}'.")));

    // The system reports paths without a trailing separator.
    private bool IsWatchedPath(string path) =>
        string.Equals(path, _trimmedPath, _ignoreCase ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);

    // Counts a change toward MaxPendingChanges. When the queue is full, the change is dropped and an OverflowItem is
    // queued, which reports the loss once the handlers reach it; until then every new change is dropped.
    private bool TryReserveChange(int generation)
    {
        if (_maxPendingChanges == 0)
        {
            return true;
        }

        if (Volatile.Read(ref _overflowGeneration) == 0)
        {
            if (Interlocked.Increment(ref _pendingChanges) <= _maxPendingChanges)
            {
                return true;
            }

            Interlocked.Decrement(ref _pendingChanges);
            if (Interlocked.CompareExchange(ref _overflowGeneration, generation, 0) == 0)
            {
                if (!IsCurrent(generation))
                {
                    // The run stopped meanwhile: its OverflowItem would be skipped and the next run would drop
                    // everything. Stop already cleared the flag if it ran after it was set.
                    Interlocked.CompareExchange(ref _overflowGeneration, 0, generation);
                    return false;
                }

                LogQueueFull(_logger, Name, _maxPendingChanges);
                Enqueue(new OverflowItem(generation));
            }
        }

        Interlocked.Increment(ref _droppedChanges);
        return false;
    }

    // The handlers reached the point where the queue filled up: changes are queued again, the loss is reported as
    // when the system buffer overflows, and the listing that follows finds the dropped changes.
    private void ReportDroppedChanges(int generation)
    {
        Interlocked.CompareExchange(ref _overflowGeneration, 0, generation);
        var dropped = Interlocked.Exchange(ref _droppedChanges, 0);
        LogChangesDropped(_logger, Name, dropped);
        var exception = new InternalBufferOverflowException(
            $"Too many changes were waiting for the handlers of file watcher {Name}; {dropped} were dropped.");
        Invoke(Error, new ErrorEventArgs(exception), nameof(Error));
        RequestScan(generation, ScanReason.EventLoss);
    }

    private void Enqueue(WorkItem item)
    {
        if (!_queue.Writer.TryWrite(item))
        {
            return;
        }

        var backlog = Interlocked.Increment(ref _backlog);
        if (backlog >= BacklogWarningThreshold)
        {
            if (Interlocked.Exchange(ref _backlogWarned, 1) == 0)
            {
                LogBacklog(_logger, Name, backlog);
            }
        }
        else if (backlog < BacklogWarningThreshold / 10)
        {
            Volatile.Write(ref _backlogWarned, 0);
        }
    }

    private async Task PumpAsync()
    {
        CurrentPump.Value = this;
        await foreach (var item in _queue.Reader.ReadAllAsync().ConfigureAwait(false))
        {
            Interlocked.Decrement(ref _backlog);
            if (item is ChangeItem && _maxPendingChanges > 0)
            {
                Interlocked.Decrement(ref _pendingChanges);
            }

            if (item is BarrierItem barrier)
            {
                barrier.Completion.TrySetResult();
                continue;
            }

            if (item is ReadyItem queued)
            {
                _readyQueued.TryRemove(queued.Path, out _);
            }

            // The generation and the token are read together, so an item of an earlier run never gets the live
            // token of a later one.
            CancellationToken cancellationToken;
            lock (_lock)
            {
                if (!_running || item.Generation != _generation)
                {
                    continue;
                }

                cancellationToken = _runCancellation.Token;
            }

            if (item is ScanItem { Reason: ScanReason.EventLoss })
            {
                Volatile.Write(ref _eventLossScanPending, 0);
            }
            else if (item is ScanItem { Reason: ScanReason.Periodic })
            {
                Volatile.Write(ref _periodicScanPending, 0);
            }

            try
            {
                await HandleAsync(item, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception exception)
            {
                // Handler exceptions are caught where they are called; this keeps the queue alive whatever happens.
                LogHandlerFailed(_logger, exception, Name, item.GetType().Name);
            }
        }
    }

    private Task HandleAsync(WorkItem item, CancellationToken cancellationToken)
    {
        switch (item)
        {
            case ChangeItem { Args: RenamedEventArgs renamed }:
                ForgetInSnapshot(renamed.OldFullPath);
                _lastReady.Remove(renamed.OldFullPath);
                _readyAttempts.Remove(renamed.OldFullPath);
                _readyAttempts.Remove(renamed.FullPath);
                if (MatchesFilters(renamed.FullPath))
                {
                    RecordInSnapshot(renamed.FullPath);
                }

                TrackDirectoryContent(renamed.FullPath, item.Generation);
                LogRenamed(_logger, Name, renamed.OldFullPath, renamed.FullPath);
                Invoke(Renamed, renamed, nameof(Renamed));
                return NotifySubscribersAsync(
                    new FileChange(FileChangeKind.Renamed, renamed.FullPath, renamed.OldFullPath), cancellationToken);

            case ChangeItem { Args: var change }:
                var (handler, kind) = change.ChangeType switch
                {
                    WatcherChangeTypes.Created => (Created, FileChangeKind.Created),
                    WatcherChangeTypes.Deleted => (Deleted, FileChangeKind.Deleted),
                    _ => (Changed, FileChangeKind.Changed),
                };
                _readyAttempts.Remove(change.FullPath);
                if (kind == FileChangeKind.Deleted)
                {
                    ForgetInSnapshot(change.FullPath);
                    _lastReady.Remove(change.FullPath);
                }
                else
                {
                    RecordInSnapshot(change.FullPath);
                }

                if (kind == FileChangeKind.Created)
                {
                    TrackDirectoryContent(change.FullPath, item.Generation);
                }

                LogChange(_logger, Name, kind, change.FullPath);
                Invoke(handler, change, kind.ToString());
                return NotifySubscribersAsync(new FileChange(kind, change.FullPath), cancellationToken);

            case ErrorItem error:
                Invoke(Error, error.Args, nameof(Error));
                return Task.CompletedTask;

            case OverflowItem:
                ReportDroppedChanges(item.Generation);
                return Task.CompletedTask;

            case ScanItem scan:
                return ReportExistingFilesAsync(scan.Reason, scan.Generation, cancellationToken);

            case ReadyItem ready:
                return CheckReadyAsync(ready.Path, ready.Generation, cancellationToken);

            default:
                return Task.CompletedTask;
        }
    }

    // A directory created or moved into the watched tree: the system reports the directory, not the files in it.
    private void TrackDirectoryContent(string path, int generation)
    {
        if (!_includeSubdirectories || (_ready is null && _periodicRescanInterval == TimeSpan.Zero) || !Directory.Exists(path))
        {
            return;
        }

        try
        {
            foreach (var file in ListFiles(path))
            {
                if (!IsCurrent(generation))
                {
                    return;
                }

                _ready?.Touch(file.FullName);
                RecordInSnapshot(file.FullName);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            LogWatcherError(_logger, exception, Name);
        }
    }

    private IEnumerable<FileInfo> ListFiles(string directory)
    {
        var enumeration = new EnumerationOptions
        {
            RecurseSubdirectories = _includeSubdirectories,
            IgnoreInaccessible = true,
            AttributesToSkip = 0,
            MatchType = MatchType.Simple,
        };
        var info = new DirectoryInfo(directory);
        return _filters.SelectMany(filter => info.EnumerateFiles(filter, enumeration));
    }

    private async Task ReportExistingFilesAsync(ScanReason reason, int generation, CancellationToken cancellationToken)
    {
        var snapshot = new Dictionary<string, (long Length, DateTime LastWriteTimeUtc)>(StringComparer.Ordinal);
        try
        {
            foreach (var file in ListFiles(Path))
            {
                snapshot[file.FullName] = (file.Length, file.LastWriteTimeUtc);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            if (exception is DirectoryNotFoundException && !Directory.Exists(Path))
            {
                // The directory is gone: the loss the system or the parent watcher reports too, reported once, and
                // the listing after the watcher resumes covers this one.
                OnWatcherError(new ErrorEventArgs(exception));
                return;
            }

            LogWatcherError(_logger, exception, Name);
            Invoke(Error, new ErrorEventArgs(exception), nameof(Error));
            return;
        }

        // A periodic listing reports only the files that are new or changed since the previous listing; the
        // listings at start and after event loss report every file.
        var previous = _snapshot;
        if (_periodicRescanInterval > TimeSpan.Zero)
        {
            _snapshot = snapshot;
        }

        List<string> paths = reason == ScanReason.Periodic
            ? [.. snapshot.Where(entry => !previous.TryGetValue(entry.Key, out var before) || before != entry.Value).Select(entry => entry.Key)]
            : [.. snapshot.Keys];

        LogExistingFiles(_logger, Name, snapshot.Count, reason, paths.Count);
        foreach (var path in paths)
        {
            if (!IsCurrent(generation))
            {
                return;
            }

            _ready?.Touch(path);
        }

        if (_reportExistingFiles == ExistingFilesReport.None || paths.Count == 0)
        {
            return;
        }

        if (_reportExistingFiles == ExistingFilesReport.Together)
        {
            Invoke(ExistingFilesFound, new ExistingFilesFoundEventArgs(paths), nameof(ExistingFilesFound));
        }

        foreach (var path in paths)
        {
            if (cancellationToken.IsCancellationRequested || !IsCurrent(generation))
            {
                return;
            }

            if (_reportExistingFiles == ExistingFilesReport.OneByOne)
            {
                Invoke(ExistingFilesFound, new ExistingFilesFoundEventArgs([path]), nameof(ExistingFilesFound));
            }

            await NotifySubscribersAsync(new FileChange(FileChangeKind.Existing, path), cancellationToken).ConfigureAwait(false);
        }
    }

    private Task CheckReadyAsync(string path, int generation, CancellationToken cancellationToken)
    {
        // A change after the quiet period started a new one; that one will report the file.
        if (_ready is null || _ready.IsPending(path))
        {
            return Task.CompletedTask;
        }

        bool available;
        try
        {
            available = File.Exists(path) && FileAvailability.CanOpen(path, FileAccess.Read, FileShare.None);
        }
        catch (FileNotFoundException)
        {
            available = false;
        }

        var file = new FileInfo(path);
        if (!file.Exists)
        {
            _readyAttempts.Remove(path);
            _lastReady.Remove(path);
            return Task.CompletedTask;
        }

        if (!available)
        {
            // Back off: a file held open for a long time, such as a log, must not cost a check four times a second.
            var attempts = _readyAttempts[path] = _readyAttempts.GetValueOrDefault(path) + 1;
            var doublings = Math.Clamp(attempts - ReadyRetriesAtQuietPeriod, 0, 30);
            var delay = TimeSpan.FromTicks((long)Math.Min(
                _readyQuietPeriod.Ticks * Math.Pow(2, doublings),
                Math.Max(_readyQuietPeriod.Ticks, MaxReadyRetryDelay.Ticks)));
            if (attempts == ReadyAttemptsBeforeNotice)
            {
                LogStillInUse(_logger, Name, path, attempts);
            }
            else
            {
                LogNotReadyYet(_logger, Name, path, delay);
            }

            if (IsCurrent(generation))
            {
                _ready.Retry(path, delay);
            }

            return Task.CompletedTask;
        }

        _readyAttempts.Remove(path);
        var state = (file.Length, file.LastWriteTimeUtc);
        if (_lastReady.TryGetValue(path, out var reported) && reported == state)
        {
            LogUnchangedSinceReady(_logger, Name, path);
            return Task.CompletedTask;
        }

        _lastReady[path] = state;
        RecordInSnapshot(path);
        LogReady(_logger, Name, path);
        Invoke(FileReady, new FileReadyEventArgs(path), nameof(FileReady));
        return NotifySubscribersAsync(new FileChange(FileChangeKind.Ready, path), cancellationToken);
    }

    // Keeps the listing snapshot up to date with what events reported, so a periodic listing finds only the files
    // the events missed. Runs on the queue task only; costs one file query per event, so only with periodic listings.
    private void RecordInSnapshot(string path)
    {
        if (_periodicRescanInterval == TimeSpan.Zero)
        {
            return;
        }

        var file = new FileInfo(path);
        if (file.Exists)
        {
            _snapshot[path] = (file.Length, file.LastWriteTimeUtc);
        }
        else
        {
            _snapshot.Remove(path);
        }
    }

    private void ForgetInSnapshot(string path) => _snapshot.Remove(path);

    private async Task NotifySubscribersAsync(FileChange change, CancellationToken cancellationToken)
    {
        Func<FileChange, CancellationToken, Task>[] subscribers;
        lock (_lock)
        {
            subscribers = _subscribers;
        }

        foreach (var subscriber in subscribers)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                return;
            }

            try
            {
                await subscriber(change, cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception exception)
            {
                ReportHandlerFailure(nameof(Subscribe), exception);
            }
        }
    }

    private void Invoke<TEventArgs>(EventHandler<TEventArgs>? handler, TEventArgs args, string eventName)
    {
        try
        {
            handler?.Invoke(this, args);
        }
        catch (Exception exception)
        {
            ReportHandlerFailure(eventName, exception);
        }
    }

    private void ReportHandlerFailure(string eventName, Exception exception)
    {
        LogHandlerFailed(_logger, exception, Name, eventName);
        try
        {
            HandlerFailed?.Invoke(this, new FileWatcherHandlerFailedEventArgs(eventName, exception));
        }
        catch (Exception handlerFailedException)
        {
            // Nothing else can be told; a throwing HandlerFailed handler must not stop the watcher.
            LogHandlerFailed(_logger, handlerFailedException, Name, nameof(HandlerFailed));
        }
    }

    private static void ThrowIfInvalid(FileWatcherOptions options)
    {
        const NotifyFilters allNotifyFilters = NotifyFilters.Attributes | NotifyFilters.CreationTime
                                               | NotifyFilters.DirectoryName | NotifyFilters.FileName
                                               | NotifyFilters.LastAccess | NotifyFilters.LastWrite
                                               | NotifyFilters.Security | NotifyFilters.Size;

        if (string.IsNullOrWhiteSpace(options.Path))
        {
            throw new ArgumentException("The path of the directory to watch is required.", nameof(options));
        }

        if (options.Filters.Any(string.IsNullOrEmpty))
        {
            throw new ArgumentException("A filter cannot be null or empty.", nameof(options));
        }

        if ((options.NotifyFilter & ~allNotifyFilters) != 0)
        {
            throw new ArgumentException("The notify filter is not a combination of defined values.", nameof(options));
        }

        if (options.DuplicateEventWindow < TimeSpan.Zero)
        {
            throw new ArgumentException("The duplicate event window cannot be negative.", nameof(options));
        }

        if (options.PeriodicRescanInterval < TimeSpan.Zero)
        {
            throw new ArgumentException("The periodic rescan interval cannot be negative.", nameof(options));
        }

        if (options.PeriodicRescanInterval > TimeSpan.Zero
            && options is { ReportExistingFiles: ExistingFilesReport.None, ReportReadyFiles: false })
        {
            throw new ArgumentException(
                "A periodic rescan reports files through ExistingFilesFound or FileReady; turn one of them on.", nameof(options));
        }

        if (options.ReadyQuietPeriod <= TimeSpan.Zero || options.RecoveryInterval <= TimeSpan.Zero)
        {
            throw new ArgumentException("The ready quiet period and the recovery interval must be positive.", nameof(options));
        }

        if (options.DirectoryCheckInterval < TimeSpan.Zero)
        {
            throw new ArgumentException("The directory check interval cannot be negative.", nameof(options));
        }

        if (options.ReadyQuietPeriod > MaxInterval || options.RecoveryInterval > MaxInterval
            || options.PeriodicRescanInterval > MaxInterval || options.DirectoryCheckInterval > MaxInterval)
        {
            throw new ArgumentException(
                "The ready quiet period, the recovery interval, the periodic rescan interval and the directory check "
                + "interval cannot exceed 49 days.",
                nameof(options));
        }

        if (!Enum.IsDefined(options.ReportExistingFiles))
        {
            throw new ArgumentException("The existing files report is not a defined value.", nameof(options));
        }

        if (options.MaxPendingChanges < 0)
        {
            throw new ArgumentException("The maximum number of pending changes cannot be negative.", nameof(options));
        }

        if (options.InternalBufferSize is < 4096 or > 65536)
        {
            throw new ArgumentException("The internal buffer size must be from 4096 to 65536 bytes.", nameof(options));
        }

        if (!Directory.Exists(options.Path))
        {
            throw new DirectoryNotFoundException($"The directory to watch does not exist: '{options.Path}'.");
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "File watcher {Name} started on {Path}")]
    private static partial void LogStarted(ILogger logger, string name, string path);

    [LoggerMessage(Level = LogLevel.Information, Message = "File watcher {Name} stopped")]
    private static partial void LogStopped(ILogger logger, string name);

    [LoggerMessage(Level = LogLevel.Debug, Message = "File watcher {Name}: {Kind} {FullPath}")]
    private static partial void LogChange(ILogger logger, string name, FileChangeKind kind, string fullPath);

    [LoggerMessage(Level = LogLevel.Debug, Message = "File watcher {Name}: Renamed {OldFullPath} to {FullPath}")]
    private static partial void LogRenamed(ILogger logger, string name, string oldFullPath, string fullPath);

    [LoggerMessage(Level = LogLevel.Trace, Message = "File watcher {Name}: ignored a repeated {ChangeType} event for {FullPath}")]
    private static partial void LogDuplicate(ILogger logger, string name, WatcherChangeTypes changeType, string fullPath);

    [LoggerMessage(Level = LogLevel.Debug, Message = "File watcher {Name}: listed {Count} files ({Reason}); {Reported} to report")]
    private static partial void LogExistingFiles(ILogger logger, string name, int count, ScanReason reason, int reported);

    [LoggerMessage(Level = LogLevel.Debug, Message = "File watcher {Name}: {FullPath} is ready")]
    private static partial void LogReady(ILogger logger, string name, string fullPath);

    [LoggerMessage(Level = LogLevel.Trace, Message = "File watcher {Name}: {FullPath} is still in use; checking again in {Delay}")]
    private static partial void LogNotReadyYet(ILogger logger, string name, string fullPath, TimeSpan delay);

    [LoggerMessage(Level = LogLevel.Trace, Message = "File watcher {Name}: {FullPath} has not changed since it was reported ready")]
    private static partial void LogUnchangedSinceReady(ILogger logger, string name, string fullPath);

    [LoggerMessage(Level = LogLevel.Debug, Message = "File watcher {Name}: {FullPath} is still in use after {Attempts} checks")]
    private static partial void LogStillInUse(ILogger logger, string name, string fullPath, int attempts);

    [LoggerMessage(Level = LogLevel.Warning, Message = "File watcher {Name} reported an error")]
    private static partial void LogWatcherError(ILogger logger, Exception exception, string name);

    [LoggerMessage(Level = LogLevel.Warning, Message = "File watcher {Name} stopped working; trying to resume every {Interval}")]
    private static partial void LogRecovering(ILogger logger, string name, TimeSpan interval);

    [LoggerMessage(Level = LogLevel.Debug, Message = "File watcher {Name} could not resume yet")]
    private static partial void LogRecoveryAttemptFailed(ILogger logger, Exception exception, string name);

    [LoggerMessage(Level = LogLevel.Information, Message = "File watcher {Name} resumed")]
    private static partial void LogRecovered(ILogger logger, string name);

    [LoggerMessage(Level = LogLevel.Warning, Message = "File watcher {Name}: {Count} changes are waiting for the handlers")]
    private static partial void LogBacklog(ILogger logger, string name, int count);

    [LoggerMessage(Level = LogLevel.Warning,
        Message = "File watcher {Name}: more than {Max} changes are waiting for the handlers; new changes are dropped until the handlers catch up")]
    private static partial void LogQueueFull(ILogger logger, string name, int max);

    [LoggerMessage(Level = LogLevel.Warning, Message = "File watcher {Name} dropped {Count} changes while the handlers were behind")]
    private static partial void LogChangesDropped(ILogger logger, string name, int count);

    [LoggerMessage(Level = LogLevel.Warning,
        Message = "File watcher {Name}: {Path} is on a network share, which can stop reporting changes without an error; set PeriodicRescanInterval so new files are still found")]
    private static partial void LogNetworkShare(ILogger logger, string name, string path);

    [LoggerMessage(Level = LogLevel.Debug,
        Message = "File watcher {Name} cannot watch the parent directory; a deleted or moved directory is noticed only if the system reports it")]
    private static partial void LogParentNotWatched(ILogger logger, Exception exception, string name);

    [LoggerMessage(Level = LogLevel.Error, Message = "File watcher {Name} could not queue a change from the system")]
    private static partial void LogCaptureFailed(ILogger logger, Exception exception, string name);

    [LoggerMessage(Level = LogLevel.Error, Message = "File watcher {Name}: a handler of {EventName} threw")]
    private static partial void LogHandlerFailed(ILogger logger, Exception exception, string name, string eventName);

    private abstract record WorkItem(int Generation);

    private sealed record ChangeItem(int Generation, FileSystemEventArgs Args) : WorkItem(Generation);

    private sealed record ErrorItem(int Generation, ErrorEventArgs Args) : WorkItem(Generation);

    private sealed record ScanItem(int Generation, ScanReason Reason) : WorkItem(Generation);

    private sealed record ReadyItem(int Generation, string Path) : WorkItem(Generation);

    // Marks where the queue filled up; changes after it were dropped.
    private sealed record OverflowItem(int Generation) : WorkItem(Generation);

    private sealed record BarrierItem(TaskCompletionSource Completion) : WorkItem(0);

    private sealed class Subscription(FileWatcher watcher, Func<FileChange, CancellationToken, Task> handler) : IDisposable
    {
        private int _disposed;

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _disposed, 1) == 0)
            {
                watcher.Unsubscribe(handler);
            }
        }
    }

    // Why the directory is listed; a log message shows it, so the names are plain words.
    internal enum ScanReason
    {
        Start,
        EventLoss,
        Periodic,
    }
}
