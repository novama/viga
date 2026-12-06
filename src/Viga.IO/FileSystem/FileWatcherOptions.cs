namespace Viga.IO.FileSystem;

/// <summary>
///     Settings of a <see cref="FileWatcher" />.
/// </summary>
/// <remarks>
///     The properties can be set in code or bound from configuration, for example a list of watchers with
///     <c>configuration.GetSection("Watchers").Get&lt;List&lt;FileWatcherOptions&gt;&gt;()</c>. The watcher copies
///     the values when it is created, so later changes to the instance do not affect it.
/// </remarks>
public sealed class FileWatcherOptions
{
    /// <summary>
    ///     Gets or sets a name for the watcher, used in log messages; when empty, the logs show <see cref="Path" />.
    /// </summary>
    public string? Name { get; set; }

    /// <summary>
    ///     Gets or sets the directory to watch. It must exist when the watcher is created.
    /// </summary>
    public string Path { get; set; } = string.Empty;

    /// <summary>
    ///     Gets the name patterns to watch, such as <c>*.csv</c>, with <c>*</c> and <c>?</c> wildcards. When the list is
    ///     empty, every file and directory is watched.
    /// </summary>
    public IList<string> Filters { get; } = new List<string>();

    /// <summary>
    ///     Gets or sets whether to watch the subdirectories of <see cref="Path" /> as well.
    /// </summary>
    public bool IncludeSubdirectories { get; set; }

    /// <summary>
    ///     Gets or sets the kinds of change that raise <see cref="FileWatcher.Changed" />. The default, as in
    ///     <see cref="FileSystemWatcher" />, is file names, directory names and last write times.
    /// </summary>
    public NotifyFilters NotifyFilter { get; set; } = NotifyFilters.FileName | NotifyFilters.DirectoryName | NotifyFilters.LastWrite;

    /// <summary>
    ///     Gets or sets how long after a <see cref="FileWatcher.Changed" /> event another one for the same path is
    ///     ignored. Saving a file often raises several at once; the default of 100 milliseconds keeps one.
    ///     <see cref="FileWatcher.Created" />, <see cref="FileWatcher.Deleted" /> and <see cref="FileWatcher.Renamed" />
    ///     are real changes of state and this window never drops them. <see cref="TimeSpan.Zero" /> raises every
    ///     <see cref="FileWatcher.Changed" /> event. Whatever this is, a <see cref="FileWatcher.Created" /> event for an
    ///     entry already reported as created, and not deleted or renamed since, is a repeat and is dropped.
    /// </summary>
    public TimeSpan DuplicateEventWindow { get; set; } = TimeSpan.FromMilliseconds(100);

    /// <summary>
    ///     Gets or sets whether <see cref="FileWatcher.Start" /> reports the matching files that already exist, through
    ///     <see cref="FileWatcher.ExistingFilesFound" />.
    /// </summary>
    public ExistingFilesReport ReportExistingFiles { get; set; } = ExistingFilesReport.None;

    /// <summary>
    ///     Gets or sets whether to raise <see cref="FileWatcher.FileReady" /> for each matching file that stops changing
    ///     and can be opened exclusively, which is the usual sign that the program writing it has finished. Files
    ///     that exist when the watcher starts are included.
    /// </summary>
    public bool ReportReadyFiles { get; set; }

    /// <summary>
    ///     Gets or sets how long a file must go without changes before <see cref="FileWatcher.FileReady" /> checks it.
    ///     If the file cannot be opened exclusively then, it is checked again after another quiet period. The
    ///     default is one second; it must be positive.
    /// </summary>
    public TimeSpan ReadyQuietPeriod { get; set; } = TimeSpan.FromSeconds(1);

    /// <summary>
    ///     Gets or sets how often the watcher tries to resume after the system stopped it, for example because the
    ///     directory was deleted or a network share went away. The default is five seconds; it must be positive.
    /// </summary>
    public TimeSpan RecoveryInterval { get; set; } = TimeSpan.FromSeconds(5);

    /// <summary>
    ///     Gets or sets how often to check that the watched directory is still at its path; on macOS, also that it is
    ///     the same directory, by its creation time. A directory found gone or replaced is handled like one the system
    ///     reported lost: <see cref="FileWatcher.Error" /> is raised and the watcher resumes when it is back. The system
    ///     does not report every such loss: on macOS, deleting or moving a parent of the watched directory usually
    ///     raises nothing, and on Linux moving a parent raises nothing, while the watcher keeps following the moved
    ///     directory. The default is two seconds; <see cref="TimeSpan.Zero" /> turns the check off.
    /// </summary>
    public TimeSpan DirectoryCheckInterval { get; set; } = TimeSpan.FromSeconds(2);

    /// <summary>
    ///     Gets or sets whether to list the directory again after events may have been lost: after the system buffer
    ///     overflowed and after the watcher resumed. The files found are reported as at start, through
    ///     <see cref="FileWatcher.ExistingFilesFound" /> when <see cref="ReportExistingFiles" /> asks for it and
    ///     through <see cref="FileWatcher.FileReady" /> when <see cref="ReportReadyFiles" /> is set, so a file is
    ///     never left unprocessed; handlers must therefore accept a file they have already seen. The default is
    ///     <see langword="true" />.
    /// </summary>
    public bool RescanAfterEventLoss { get; set; } = true;

    /// <summary>
    ///     Gets or sets how often to list the directory and report the files that are new or changed since the last
    ///     listing, as a safety net for changes the system does not report. Network shares can stop sending change
    ///     notifications without any error, and then only a listing finds the new files. The files found are
    ///     reported like those at start, through <see cref="FileWatcher.ExistingFilesFound" /> or
    ///     <see cref="FileWatcher.FileReady" />, so one of <see cref="ReportExistingFiles" /> and
    ///     <see cref="ReportReadyFiles" /> must be on. A file can be reported both by an event and by a listing.
    ///     The default, <see cref="TimeSpan.Zero" />, turns it off; a few minutes is reasonable for a network share.
    /// </summary>
    public TimeSpan PeriodicRescanInterval { get; set; } = TimeSpan.Zero;

    /// <summary>
    ///     Gets or sets the size, in bytes, of the buffer the system fills with changes, from 4096 to 65536. A larger
    ///     buffer loses fewer events when many files change at once; the default is 8192, as in
    ///     <see cref="FileSystemWatcher" />.
    /// </summary>
    public int InternalBufferSize { get; set; } = 8192;

    /// <summary>
    ///     Gets or sets how many changes can wait for the handlers before new ones are dropped, so handlers that fall
    ///     behind cannot make the queue grow without limit. When the queue is full, new changes are dropped until the
    ///     handlers reach the point where it filled up; then <see cref="FileWatcher.Error" /> is raised with an
    ///     <see cref="InternalBufferOverflowException" />, as when the system buffer overflows, and the directory is
    ///     listed again when <see cref="RescanAfterEventLoss" /> applies. The changes queued before the limit are
    ///     still reported. Zero removes the limit; the default is 100,000.
    /// </summary>
    public int MaxPendingChanges { get; set; } = 100_000;
}
