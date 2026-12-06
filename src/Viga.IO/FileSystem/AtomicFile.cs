using System.Text;

namespace Viga.IO.FileSystem;

/// <summary>
///     Writes a file so that readers, and a <see cref="FileWatcher" /> waiting for it, never see it half written:
///     the content goes to a hidden temporary file in the same directory, which then replaces the target in one rename.
/// </summary>
/// <remarks>
///     <para>
///         A reader opening the path gets either the previous file or the complete new one. The temporary file is named
///         <c>.&lt;name&gt;.&lt;random&gt;.tmp</c>, so a watcher filtering by the target's extension, such as <c>*.csv</c>,
///         never reports it; one watching every file sees it created and renamed.
///     </para>
///     <para>
///         The content is flushed to disk before the rename, so after a power failure the target holds either version,
///         never a mix. On Linux and macOS the rename itself can still be lost in a power failure until the system
///         writes the directory; .NET offers no way to force that.
///     </para>
///     <para>
///         On Windows a file cannot be replaced while another handle has it open, so the write fails with
///         <see cref="UnauthorizedAccessException" /> and the target keeps its content; elsewhere readers that have the
///         file open keep reading the previous version. <see cref="File.Replace(string, string, string?)" /> is not an
///         alternative: it needs the target to exist already.
///     </para>
/// </remarks>
public static class AtomicFile
{
    /// <summary>Writes bytes to a file, creating it or replacing it in one step.</summary>
    /// <param name="path">The file to write.</param>
    /// <param name="bytes">The content.</param>
    /// <param name="cancellationToken">
    ///     Cancels the write until the content is flushed; the target is then left as it was.
    /// </param>
    /// <returns>A task that completes once the file has been replaced.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="path" /> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="path" /> is empty, white space, or a directory path.</exception>
    /// <exception cref="DirectoryNotFoundException">The directory of <paramref name="path" /> does not exist.</exception>
    /// <exception cref="UnauthorizedAccessException">
    ///     Access is denied, or on Windows the target is open in another handle.
    /// </exception>
    /// <exception cref="IOException">The file could not be written or replaced.</exception>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken" /> was canceled.</exception>
    public static Task WriteAllBytesAsync(string path, ReadOnlyMemory<byte> bytes, CancellationToken cancellationToken) =>
        WriteAsync(path, (stream, token) => stream.WriteAsync(bytes, token).AsTask(), cancellationToken);

    /// <summary>Writes text to a file in the given encoding, creating it or replacing it in one step.</summary>
    /// <param name="path">The file to write.</param>
    /// <param name="contents">The text.</param>
    /// <param name="encoding">
    ///     The encoding; its preamble, such as a byte order mark, is written first, as by
    ///     <see cref="File.WriteAllTextAsync(string, string?, Encoding, CancellationToken)" />.
    /// </param>
    /// <param name="cancellationToken">
    ///     Cancels the write until the content is flushed; the target is then left as it was.
    /// </param>
    /// <returns>A task that completes once the file has been replaced.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="path" />, <paramref name="contents" /> or <paramref name="encoding" /> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="path" /> is empty, white space, or a directory path.</exception>
    /// <exception cref="DirectoryNotFoundException">The directory of <paramref name="path" /> does not exist.</exception>
    /// <exception cref="UnauthorizedAccessException">
    ///     Access is denied, or on Windows the target is open in another handle.
    /// </exception>
    /// <exception cref="IOException">The file could not be written or replaced.</exception>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken" /> was canceled.</exception>
    public static Task WriteAllTextAsync(string path, string contents, Encoding encoding, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(contents);
        ArgumentNullException.ThrowIfNull(encoding);
        return WriteAsync(path, async (stream, token) =>
        {
            await stream.WriteAsync(encoding.GetPreamble(), token).ConfigureAwait(false);
            await stream.WriteAsync(encoding.GetBytes(contents), token).ConfigureAwait(false);
        }, cancellationToken);
    }

    /// <summary>Writes a file through a stream, creating it or replacing it in one step.</summary>
    /// <param name="path">The file to write.</param>
    /// <param name="write">
    ///     Writes the content to the stream it is given, which belongs to the temporary file; it must not dispose it.
    /// </param>
    /// <param name="cancellationToken">
    ///     Passed to <paramref name="write" /> and to the flush; when canceled before the content is flushed, the target
    ///     is left as it was.
    /// </param>
    /// <returns>A task that completes once the file has been replaced.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="path" /> or <paramref name="write" /> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="path" /> is empty, white space, or a directory path.</exception>
    /// <exception cref="DirectoryNotFoundException">The directory of <paramref name="path" /> does not exist.</exception>
    /// <exception cref="UnauthorizedAccessException">
    ///     Access is denied, or on Windows the target is open in another handle.
    /// </exception>
    /// <exception cref="IOException">The file could not be written or replaced.</exception>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken" /> was canceled.</exception>
    /// <remarks>An exception from <paramref name="write" /> propagates, and the target is left as it was.</remarks>
    public static async Task WriteAsync(string path, Func<Stream, CancellationToken, Task> write, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentNullException.ThrowIfNull(write);
        var target = Path.GetFullPath(path);
        var name = Path.GetFileName(target);
        if (name.Length == 0)
        {
            throw new ArgumentException("The path must end with a file name.", nameof(path));
        }

        var directory = Path.GetDirectoryName(target)!;
        var temporary = Path.Combine(directory, $".{name}.{Guid.NewGuid().ToString("N")[..8]}.tmp");
        try
        {
            var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None, bufferSize: 4096,
                FileOptions.Asynchronous);
            await using (stream.ConfigureAwait(false))
            {
                await write(stream, cancellationToken).ConfigureAwait(false);
                await stream.FlushAsync(cancellationToken).ConfigureAwait(false);
                stream.Flush(flushToDisk: true);
            }

            File.Move(temporary, target, overwrite: true);
        }
        catch
        {
            TryDelete(temporary);
            throw;
        }
    }

    private static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // The original exception matters more; a leftover temporary file is hidden and named as such.
        }
    }
}
