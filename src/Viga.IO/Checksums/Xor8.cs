namespace Viga.IO.Checksums;

/// <summary>
///     Computes the exclusive OR (XOR) of the bytes of the data.
/// </summary>
/// <remarks>
///     <para>
///         Data added in several calls gives the same result as the same data added at once.
///     </para>
///     <para>
///         XOR detects single-bit errors but misses many others, such as two equal changes or swapped words.
///         Use it to match a protocol that requires it; otherwise prefer <see cref="Crc16" />.
///     </para>
///     <para>Instances are not thread-safe. The static <see cref="HashToByte" /> method is.</para>
/// </remarks>
public sealed class Xor8
{
    private XorAccumulator _accumulator;

    /// <summary>
    ///     Adds data to the checksum.
    /// </summary>
    /// <param name="source">The data to add.</param>
    public void Append(ReadOnlySpan<byte> source) => _accumulator.Append(source);

    /// <summary>
    ///     Adds a byte to the checksum.
    /// </summary>
    /// <param name="value">The byte to add.</param>
    public void Append(byte value) => _accumulator.Append(new ReadOnlySpan<byte>(in value));

    /// <summary>
    ///     Returns the checksum of the data added since the instance was created or reset.
    /// </summary>
    /// <returns>The checksum; 0 when no data was added.</returns>
    public byte GetCurrentHashAsByte() => _accumulator.ToByte();

    /// <summary>
    ///     Clears the data added so far.
    /// </summary>
    public void Reset() => _accumulator.Reset();

    /// <summary>
    ///     Computes the checksum of <paramref name="source" />.
    /// </summary>
    /// <param name="source">The data.</param>
    /// <returns>The checksum; 0 for empty data.</returns>
    public static byte HashToByte(ReadOnlySpan<byte> source)
    {
        var accumulator = default(XorAccumulator);
        accumulator.Append(source);
        return accumulator.ToByte();
    }
}
