namespace Viga.IO.Checksums;

/// <summary>
///     Computes the Adler-32 checksum defined in RFC 1950 (the checksum of the zlib format).
/// </summary>
/// <remarks>
///     <para>
///         Adler-32 detects accidental changes but not deliberate ones; use a cryptographic hash for that.
///         For CRC-32, use <c>System.IO.Hashing.Crc32</c> from the System.IO.Hashing package.
///     </para>
///     <para>Instances are not thread-safe. The static <see cref="HashToUInt32" /> method is.</para>
/// </remarks>
public sealed class Adler32
{
    private const uint Modulus = 65521;

    // The largest block whose sums cannot overflow 32 bits before the modulo (the NMAX of zlib).
    private const int MaxBlockLength = 5552;

    private uint _sumA = 1;
    private uint _sumB;

    /// <summary>
    ///     Adds data to the checksum.
    /// </summary>
    /// <param name="source">The data to add.</param>
    public void Append(ReadOnlySpan<byte> source) => (_sumA, _sumB) = Update(_sumA, _sumB, source);

    /// <summary>
    ///     Returns the checksum of the data added since the instance was created or reset.
    /// </summary>
    /// <returns>The checksum; 1 when no data was added.</returns>
    public uint GetCurrentHashAsUInt32() => Combine(_sumA, _sumB);

    /// <summary>
    ///     Clears the data added so far.
    /// </summary>
    public void Reset() => (_sumA, _sumB) = (1, 0);

    /// <summary>
    ///     Computes the checksum of <paramref name="source" />.
    /// </summary>
    /// <param name="source">The data.</param>
    /// <returns>The checksum; 1 for empty data.</returns>
    public static uint HashToUInt32(ReadOnlySpan<byte> source)
    {
        var (sumA, sumB) = Update(1, 0, source);
        return Combine(sumA, sumB);
    }

    private static uint Combine(uint sumA, uint sumB) => (sumB << 16) | sumA;

    private static (uint SumA, uint SumB) Update(uint sumA, uint sumB, ReadOnlySpan<byte> source)
    {
        while (!source.IsEmpty)
        {
            var block = source[..Math.Min(source.Length, MaxBlockLength)];
            foreach (var value in block)
            {
                sumA += value;
                sumB += sumA;
            }

            sumA %= Modulus;
            sumB %= Modulus;
            source = source[block.Length..];
        }

        return (sumA, sumB);
    }
}
