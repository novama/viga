namespace Viga.IO.FileSystem;

/// <summary>
///     Whether and how <see cref="FileWatcher.Start" /> reports the matching files that already exist.
/// </summary>
public enum ExistingFilesReport
{
    /// <summary>
    ///     Existing files are not reported.
    /// </summary>
    None,

    /// <summary>
    ///     One <see cref="FileWatcher.ExistingFilesFound" /> event lists every existing file.
    /// </summary>
    Together,

    /// <summary>
    ///     One <see cref="FileWatcher.ExistingFilesFound" /> event per existing file.
    /// </summary>
    OneByOne,
}

/// <summary>
///     The kind of a <see cref="FileChange" />.
/// </summary>
public enum FileChangeKind
{
    /// <summary>
    ///     A file or directory was created, as in <see cref="FileWatcher.Created" />.
    /// </summary>
    Created,

    /// <summary>
    ///     A file or directory changed, as in <see cref="FileWatcher.Changed" />.
    /// </summary>
    Changed,

    /// <summary>
    ///     A file or directory was deleted, as in <see cref="FileWatcher.Deleted" />.
    /// </summary>
    Deleted,

    /// <summary>
    ///     A file or directory was renamed, as in <see cref="FileWatcher.Renamed" />;
    ///     <see cref="FileChange.OldFullPath" /> has the old path.
    /// </summary>
    Renamed,

    /// <summary>
    ///     A matching file already existed when the watcher started or listed the directory again, as in
    ///     <see cref="FileWatcher.ExistingFilesFound" />.
    /// </summary>
    Existing,

    /// <summary>
    ///     A file stopped changing and can be opened exclusively, as in <see cref="FileWatcher.FileReady" />.
    /// </summary>
    Ready,
}

/// <summary>
///     A change reported to the handlers added with <see cref="FileWatcher.Subscribe" />.
/// </summary>
/// <param name="Kind">What happened.</param>
/// <param name="FullPath">The full path of the file or directory.</param>
/// <param name="OldFullPath">The previous full path, for <see cref="FileChangeKind.Renamed" />; otherwise null.</param>
public sealed record FileChange(FileChangeKind Kind, string FullPath, string? OldFullPath = null);

/// <summary>
///     Data of the <see cref="FileWatcher.ExistingFilesFound" /> event.
/// </summary>
/// <param name="paths">The full paths of the files found.</param>
public sealed class ExistingFilesFoundEventArgs(IReadOnlyList<string> paths) : EventArgs
{
    /// <summary>
    ///     Gets the full paths of the files found.
    /// </summary>
    public IReadOnlyList<string> Paths { get; } = paths ?? throw new ArgumentNullException(nameof(paths));
}

/// <summary>
///     Data of the <see cref="FileWatcher.FileReady" /> event.
/// </summary>
/// <param name="fullPath">The full path of the file.</param>
public sealed class FileReadyEventArgs(string fullPath) : EventArgs
{
    /// <summary>
    ///     Gets the full path of the file.
    /// </summary>
    public string FullPath { get; } = fullPath ?? throw new ArgumentNullException(nameof(fullPath));
}

/// <summary>
///     Data of the <see cref="FileWatcher.HandlerFailed" /> event.
/// </summary>
/// <param name="eventName">
///     The name of the event whose handler threw, such as <c>Created</c>, or <c>Subscribe</c> for a handler added
///     with <see cref="FileWatcher.Subscribe" />.
/// </param>
/// <param name="exception">The exception the handler threw.</param>
public sealed class FileWatcherHandlerFailedEventArgs(string eventName, Exception exception) : EventArgs
{
    /// <summary>
    ///     Gets the name of the event whose handler threw, such as <c>Created</c>, or <c>Subscribe</c> for a handler
    ///     added with <see cref="FileWatcher.Subscribe" />.
    /// </summary>
    public string EventName { get; } = eventName ?? throw new ArgumentNullException(nameof(eventName));

    /// <summary>
    ///     Gets the exception the handler threw.
    /// </summary>
    public Exception Exception { get; } = exception ?? throw new ArgumentNullException(nameof(exception));
}
