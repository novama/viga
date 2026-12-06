namespace Viga.IO.Checksums;

/// <summary>
///     Describes a CRC-16 algorithm with the parameters of the Rocksoft model, the notation the CRC
///     catalogues use.
/// </summary>
/// <remarks>
///     <para>
///         The static properties hold the common variants. Create an instance for any other one; the
///         parameters are in the "Catalogue of parametrised CRC algorithms" by Greg Cook. Only variants that
///         reflect input and output alike can be described, which covers every CRC-16 in that catalogue.
///     </para>
///     <para>Instances are immutable and thread-safe.</para>
/// </remarks>
public sealed class Crc16Variant
{
    private readonly ushort[] _table = new ushort[256];

    /// <summary>
    ///     Creates a CRC-16 variant.
    /// </summary>
    /// <param name="polynomial">The generator polynomial, in normal form (most significant bit first, top bit implied).</param>
    /// <param name="initialValue">The register value before the first byte, in normal form.</param>
    /// <param name="reflected">
    ///     <see langword="true" /> to process the bits of each byte least significant first and reflect the
    ///     result (refin and refout in the catalogue); <see langword="false" /> for most significant first.
    /// </param>
    /// <param name="finalXor">The value combined with the register by exclusive OR to give the result.</param>
    public Crc16Variant(ushort polynomial, ushort initialValue, bool reflected, ushort finalXor)
    {
        Polynomial = polynomial;
        InitialValue = initialValue;
        Reflected = reflected;
        FinalXor = finalXor;
        InitialRegister = reflected ? Reflect(initialValue) : initialValue;

        var reflectedPolynomial = Reflect(polynomial);
        for (var index = 0; index < _table.Length; index++)
        {
            var value = reflected ? index : index << 8;
            for (var bit = 0; bit < 8; bit++)
            {
                value = reflected
                    ? (value & 1) != 0 ? (value >> 1) ^ reflectedPolynomial : value >> 1
                    : (value & 0x8000) != 0 ? (value << 1) ^ polynomial : value << 1;
            }

            _table[index] = (ushort)value;
        }
    }

    /// <summary>
    ///     Gets CRC-16/ARC (also called CRC-16, CRC-16/LHA and CRC-IBM): check value 0xBB3D.
    /// </summary>
    public static Crc16Variant Arc { get; } = new(0x8005, 0x0000, true, 0x0000);

    /// <summary>
    ///     Gets CRC-16/MODBUS, the checksum of Modbus RTU frames: check value 0x4B37.
    /// </summary>
    /// <remarks>Modbus sends the result low byte first.</remarks>
    public static Crc16Variant Modbus { get; } = new(0x8005, 0xFFFF, true, 0x0000);

    /// <summary>
    ///     Gets CRC-16/IBM-3740 (also called CRC-16/CCITT-FALSE and CRC-16/AUTOSAR): check value 0x29B1.
    /// </summary>
    public static Crc16Variant Ibm3740 { get; } = new(0x1021, 0xFFFF, false, 0x0000);

    /// <summary>
    ///     Gets CRC-16/XMODEM (also called CRC-16/ACORN, CRC-16/LTE and CRC-16/V-41-MSB): check value 0x31C3.
    /// </summary>
    public static Crc16Variant XModem { get; } = new(0x1021, 0x0000, false, 0x0000);

    /// <summary>
    ///     Gets the generator polynomial, in normal form.
    /// </summary>
    public ushort Polynomial { get; }

    /// <summary>
    ///     Gets the register value before the first byte, in normal form.
    /// </summary>
    public ushort InitialValue { get; }

    /// <summary>
    ///     Gets whether the bits of each byte are processed least significant first and the result is reflected.
    /// </summary>
    public bool Reflected { get; }

    /// <summary>
    ///     Gets the value combined with the register by exclusive OR to give the result.
    /// </summary>
    public ushort FinalXor { get; }

    internal ushort InitialRegister { get; }

    internal ushort Update(ushort register, ReadOnlySpan<byte> source)
    {
        var table = _table;
        if (Reflected)
        {
            foreach (var value in source)
            {
                register = (ushort)((register >> 8) ^ table[(register ^ value) & 0xFF]);
            }
        }
        else
        {
            foreach (var value in source)
            {
                register = (ushort)((register << 8) ^ table[((register >> 8) ^ value) & 0xFF]);
            }
        }

        return register;
    }

    internal ushort Finish(ushort register) => (ushort)(register ^ FinalXor);

    private static ushort Reflect(ushort value)
    {
        var result = 0;
        for (var bit = 0; bit < 16; bit++)
        {
            result = (result << 1) | ((value >> bit) & 1);
        }

        return (ushort)result;
    }
}
