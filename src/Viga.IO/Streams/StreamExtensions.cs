namespace Viga.IO.Streams;

/// <summary>
///     Extensions for <see cref="Stream" />.
/// </summary>
public static class StreamExtensions
{
    private const int MaxUntrustedCapacity = 1024 * 1024;

    extension(Stream source)
    {
        /// <summary>
        ///     Reads the stream from its current position to the end.
        /// </summary>
        /// <returns>The bytes read; an empty array if the stream is at its end.</returns>
        /// <remarks>
        ///     The stream is left at its end and is not closed. A <see cref="FileStream" /> is read into an array of
        ///     the right size; any other stream is read in blocks.
        /// </remarks>
        /// <exception cref="ArgumentNullException">The stream is null.</exception>
        /// <exception cref="NotSupportedException">The stream cannot be read.</exception>
        /// <exception cref="IOException">The rest of the stream is longer than an array can hold (about 2 GB).</exception>
        public byte[] ReadToEnd()
        {
            using var destination = CreateDestination(source);
            source.CopyTo(destination);
            return ToArray(destination);
        }

        /// <summary>
        ///     Reads the stream from its current position to the end.
        /// </summary>
        /// <param name="cancellationToken">A token to stop reading.</param>
        /// <returns>The bytes read; an empty array if the stream is at its end.</returns>
        /// <remarks>
        ///     The stream is left at its end, or where reading stopped, and is not closed. A <see cref="FileStream" />
        ///     is read into an array of the right size; any other stream is read in blocks.
        /// </remarks>
        /// <exception cref="ArgumentNullException">The stream is null.</exception>
        /// <exception cref="NotSupportedException">The stream cannot be read.</exception>
        /// <exception cref="IOException">The rest of the stream is longer than an array can hold (about 2 GB).</exception>
        /// <exception cref="OperationCanceledException"><paramref name="cancellationToken" /> was canceled.</exception>
        public Task<byte[]> ReadToEndAsync(CancellationToken cancellationToken)
        {
            var destination = CreateDestination(source);
            return ReadToEndCoreAsync(source, destination, cancellationToken);
        }
    }

    private static async Task<byte[]> ReadToEndCoreAsync(Stream source, MemoryStream destination,
        CancellationToken cancellationToken)
    {
        await using (destination.ConfigureAwait(false))
        {
            await source.CopyToAsync(destination, cancellationToken).ConfigureAwait(false);
            return ToArray(destination);
        }
    }

    private static MemoryStream CreateDestination(Stream source)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (!source.CanRead)
        {
            throw new NotSupportedException("The stream cannot be read.");
        }

        if (source.CanSeek)
        {
            var remaining = source.Length - source.Position;
            if (remaining > Array.MaxLength)
            {
                throw new IOException("The rest of the stream is longer than an array can hold.");
            }

            // A file reports its real length, so its array is allocated once. Other streams can claim any length;
            // start small and let the buffer grow, so a wrong claim cannot allocate gigabytes for a few bytes.
            var capacity = source is FileStream ? remaining : Math.Min(remaining, MaxUntrustedCapacity);
            return new MemoryStream(capacity > 0 ? (int)capacity : 0);
        }

        return new MemoryStream();
    }

    // Returns the buffer itself when the stream filled it exactly, which saves a copy for seekable streams.
    private static byte[] ToArray(MemoryStream stream) =>
        stream.TryGetBuffer(out var buffer) && buffer.Offset == 0 && buffer.Count == buffer.Array!.Length
            ? buffer.Array
            : stream.ToArray();
}
