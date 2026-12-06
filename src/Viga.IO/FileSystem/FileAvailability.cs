namespace Viga.IO.FileSystem;

/// <summary>
///     Checks whether a file can be opened now, for example whether another process has finished writing it.
/// </summary>
/// <remarks>
///     <para>
///         Each check opens the file and closes it at once. The answer can change right after: another process
///         can open the file in between. When you need the file, open it and handle <see cref="IOException" />;
///         use these checks to wait or to report, not to guarantee access.
///     </para>
///     <para>
///         On Windows, sharing modes are enforced by the system. On Linux and macOS, .NET uses advisory locks: it
///         only tells exclusive access (<see cref="FileShare.None" />) from shared access, and only programs that
///         take such locks, such as .NET processes, are seen. So <see cref="CanReadExclusively" /> and
///         <see cref="CanWrite" />, which ask for exclusive access, detect a .NET process that has the file open, but
///         <see cref="CanRead" /> does not detect a writer that allows reading, and a file being written by another
///         kind of program can look available.
///     </para>
/// </remarks>
public static class FileAvailability
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(250);

    /// <summary>
    ///     Determines whether the file can be opened now with the given access and sharing.
    /// </summary>
    /// <param name="path">The path of an existing file.</param>
    /// <param name="access">The access to request, such as <see cref="FileAccess.Read" />.</param>
    /// <param name="share">
    ///     The access that other processes may keep, such as <see cref="FileShare.None" /> to require that no one
    ///     else has the file open.
    /// </param>
    /// <returns>
    ///     <see langword="true" /> if the file was opened; <see langword="false" /> if another process holds it in a
    ///     conflicting way or access is denied.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="path" /> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="path" /> is empty.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="access" /> or <paramref name="share" /> is not a defined value.</exception>
    /// <exception cref="FileNotFoundException">The file does not exist, or is a directory.</exception>
    public static bool CanOpen(string path, FileAccess access, FileShare share)
    {
        ThrowIfInvalid(path, access, share);
        return TryOpen(path, access, share);
    }

    /// <summary>
    ///     Determines whether the file can be read now while no one is writing to it, as
    ///     <see cref="File.OpenRead(string)" /> requires.
    /// </summary>
    /// <param name="path">The path of an existing file.</param>
    /// <returns><see langword="true" /> if the file can be opened for reading with <see cref="FileShare.Read" />.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="path" /> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="path" /> is empty.</exception>
    /// <exception cref="FileNotFoundException">The file does not exist, or is a directory.</exception>
    public static bool CanRead(string path) => CanOpen(path, FileAccess.Read, FileShare.Read);

    /// <summary>
    ///     Determines whether the file can be read now while no one else has it open, the usual sign that another
    ///     process has finished with it.
    /// </summary>
    /// <param name="path">The path of an existing file.</param>
    /// <returns><see langword="true" /> if the file can be opened for reading with <see cref="FileShare.None" />.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="path" /> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="path" /> is empty.</exception>
    /// <exception cref="FileNotFoundException">The file does not exist, or is a directory.</exception>
    public static bool CanReadExclusively(string path) => CanOpen(path, FileAccess.Read, FileShare.None);

    /// <summary>
    ///     Determines whether the file can be written now while no one else has it open.
    /// </summary>
    /// <param name="path">The path of an existing file. It is not created and its content is not changed.</param>
    /// <returns><see langword="true" /> if the file can be opened for writing with <see cref="FileShare.None" />.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="path" /> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="path" /> is empty.</exception>
    /// <exception cref="FileNotFoundException">The file does not exist, or is a directory.</exception>
    public static bool CanWrite(string path) => CanOpen(path, FileAccess.Write, FileShare.None);

    /// <summary>
    ///     Waits until the file can be opened with the given access and sharing, checking four times a second.
    /// </summary>
    /// <param name="path">The path of an existing file.</param>
    /// <param name="access">The access to request, such as <see cref="FileAccess.Read" />.</param>
    /// <param name="share">
    ///     The access that other processes may keep; <see cref="FileShare.None" /> waits until no one else has the
    ///     file open.
    /// </param>
    /// <param name="timeout">How long to wait; <see cref="TimeSpan.Zero" /> checks once.</param>
    /// <param name="timeProvider">The clock for the waits, such as <see cref="TimeProvider.System" />.</param>
    /// <param name="cancellationToken">A token to stop waiting.</param>
    /// <returns>
    ///     <see langword="true" /> when the file could be opened; <see langword="false" /> if
    ///     <paramref name="timeout" /> passed first.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="path" /> or <paramref name="timeProvider" /> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="path" /> is empty.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     <paramref name="timeout" /> is negative, or <paramref name="access" /> or <paramref name="share" /> is not a
    ///     defined value.
    /// </exception>
    /// <exception cref="FileNotFoundException">The file does not exist, or is deleted while waiting.</exception>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken" /> was canceled.</exception>
    public static Task<bool> WaitUntilCanOpenAsync(string path, FileAccess access, FileShare share, TimeSpan timeout,
        TimeProvider timeProvider, CancellationToken cancellationToken)
    {
        ThrowIfInvalid(path, access, share);
        ArgumentOutOfRangeException.ThrowIfLessThan(timeout, TimeSpan.Zero);
        ArgumentNullException.ThrowIfNull(timeProvider);
        return WaitCoreAsync(path, access, share, timeout, timeProvider, cancellationToken);
    }

    private static async Task<bool> WaitCoreAsync(string path, FileAccess access, FileShare share, TimeSpan timeout,
        TimeProvider timeProvider, CancellationToken cancellationToken)
    {
        var start = timeProvider.GetTimestamp();
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (TryOpen(path, access, share))
            {
                return true;
            }

            var remaining = timeout - timeProvider.GetElapsedTime(start);
            if (remaining <= TimeSpan.Zero)
            {
                return false;
            }

            await Task.Delay(remaining < PollInterval ? remaining : PollInterval, timeProvider, cancellationToken)
                .ConfigureAwait(false);
        }
    }

    private static void ThrowIfInvalid(string path, FileAccess access, FileShare share)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        if (access is not (FileAccess.Read or FileAccess.Write or FileAccess.ReadWrite))
        {
            throw new ArgumentOutOfRangeException(nameof(access), access, "The access is not a defined value.");
        }

        if ((share & ~(FileShare.ReadWrite | FileShare.Delete | FileShare.Inheritable)) != 0)
        {
            throw new ArgumentOutOfRangeException(nameof(share), share, "The sharing mode is not a defined value.");
        }
    }

    // Opens first and asks questions after: a check such as File.Exists answers false for a file whose attributes
    // cannot be read, which would turn "access denied" into "not found".
    private static bool TryOpen(string path, FileAccess access, FileShare share)
    {
        try
        {
            using var stream = new FileStream(path, FileMode.Open, access, share, bufferSize: 1);
            return true;
        }
        catch (FileNotFoundException)
        {
            throw;
        }
        catch (DirectoryNotFoundException exception)
        {
            throw new FileNotFoundException("The file does not exist.", path, exception);
        }
        catch (IOException)
        {
            return false;
        }
        catch (UnauthorizedAccessException) when (Directory.Exists(path))
        {
            throw new FileNotFoundException("The path is a directory, not a file.", path);
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
    }
}
