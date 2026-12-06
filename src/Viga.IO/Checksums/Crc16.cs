namespace Viga.IO.Checksums;

/// <summary>
///     Computes a 16-bit cyclic redundancy check (CRC) of the variant given by a <see cref="Crc16Variant" />.
/// </summary>
/// <remarks>
///     <para>
///         A CRC detects accidental changes but not deliberate ones; use a cryptographic hash for that.
///         For CRC-32 and CRC-64, use <c>System.IO.Hashing.Crc32</c> and <c>System.IO.Hashing.Crc64</c>.
///     </para>
///     <para>Instances are not thread-safe. The static <see cref="HashToUInt16" /> method is.</para>
/// </remarks>
/// <example>
///     <code>
///     ushort frameCrc = Crc16.HashToUInt16(frame, Crc16Variant.Modbus);
///     </code>
/// </example>
public sealed class Crc16
{
    private ushort _register;

    /// <summary>
    ///     Creates an instance that computes the given CRC-16 variant.
    /// </summary>
    /// <param name="variant">The variant, such as <see cref="Crc16Variant.Modbus" />.</param>
    /// <exception cref="ArgumentNullException"><paramref name="variant" /> is null.</exception>
    public Crc16(Crc16Variant variant)
    {
        ArgumentNullException.ThrowIfNull(variant);
        Variant = variant;
        _register = variant.InitialRegister;
    }

    /// <summary>
    ///     Gets the variant this instance computes.
    /// </summary>
    public Crc16Variant Variant { get; }

    /// <summary>
    ///     Adds data to the CRC.
    /// </summary>
    /// <param name="source">The data to add.</param>
    public void Append(ReadOnlySpan<byte> source) => _register = Variant.Update(_register, source);

    /// <summary>
    ///     Returns the CRC of the data added since the instance was created or reset.
    /// </summary>
    /// <returns>The CRC.</returns>
    public ushort GetCurrentHashAsUInt16() => Variant.Finish(_register);

    /// <summary>
    ///     Clears the data added so far.
    /// </summary>
    public void Reset() => _register = Variant.InitialRegister;

    /// <summary>
    ///     Computes the CRC of <paramref name="source" /> with the given variant.
    /// </summary>
    /// <param name="source">The data.</param>
    /// <param name="variant">The variant, such as <see cref="Crc16Variant.Modbus" />.</param>
    /// <returns>The CRC.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="variant" /> is null.</exception>
    public static ushort HashToUInt16(ReadOnlySpan<byte> source, Crc16Variant variant)
    {
        ArgumentNullException.ThrowIfNull(variant);
        return variant.Finish(variant.Update(variant.InitialRegister, source));
    }
}
