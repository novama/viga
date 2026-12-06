using System.Buffers.Binary;

namespace Viga.IO.Checksums;

/// <summary>
///     Computes the exclusive OR (XOR) of the data read as 16-bit little-endian words.
/// </summary>
/// <remarks>
///     <para>
///         A partial word at the end counts as if padded with zero bytes, and data added in several calls
///         gives the same result as the same data added at once.
///     </para>
///     <para>
///         XOR detects single-bit errors but misses many others, such as two equal changes or swapped words.
///         Use it to match a protocol that requires it; otherwise prefer <see cref="Crc16" />.
///     </para>
///     <para>Instances are not thread-safe. The static <see cref="HashToUInt16" /> method is.</para>
/// </remarks>
public sealed class Xor16
{
    private XorAccumulator _accumulator;

    /// <summary>
    ///     Adds data to the checksum.
    /// </summary>
    /// <param name="source">The data to add.</param>
    public void Append(ReadOnlySpan<byte> source) => _accumulator.Append(source);

    /// <summary>
    ///     Adds a word to the checksum, the same as adding its 2 bytes in little-endian order.
    /// </summary>
    /// <param name="value">The word to add.</param>
    public void Append(ushort value)
    {
        Span<byte> bytes = stackalloc byte[sizeof(ushort)];
        BinaryPrimitives.WriteUInt16LittleEndian(bytes, value);
        _accumulator.Append(bytes);
    }

    /// <summary>
    ///     Returns the checksum of the data added since the instance was created or reset.
    /// </summary>
    /// <returns>The checksum; 0 when no data was added.</returns>
    public ushort GetCurrentHashAsUInt16() => _accumulator.ToUInt16();

    /// <summary>
    ///     Clears the data added so far.
    /// </summary>
    public void Reset() => _accumulator.Reset();

    /// <summary>
    ///     Computes the checksum of <paramref name="source" />.
    /// </summary>
    /// <param name="source">The data.</param>
    /// <returns>The checksum; 0 for empty data.</returns>
    public static ushort HashToUInt16(ReadOnlySpan<byte> source)
    {
        var accumulator = default(XorAccumulator);
        accumulator.Append(source);
        return accumulator.ToUInt16();
    }
}
