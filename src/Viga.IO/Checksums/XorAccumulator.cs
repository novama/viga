using System.Buffers.Binary;

namespace Viga.IO.Checksums;

// Exclusive OR of the data read as little-endian words. Byte n of the data is combined into byte (n mod 8)
// of a 64-bit accumulator; folding the halves gives the 32-, 16- and 8-bit results, because every word size
// divides 8. A partial word at the end counts as if padded with zero bytes.
internal struct XorAccumulator
{
    private ulong _lanes;
    private int _position;

    public void Append(ReadOnlySpan<byte> source)
    {
        while (_position != 0 && !source.IsEmpty)
        {
            AppendByte(source[0]);
            source = source[1..];
        }

        while (source.Length >= sizeof(ulong))
        {
            _lanes ^= BinaryPrimitives.ReadUInt64LittleEndian(source);
            source = source[sizeof(ulong)..];
        }

        foreach (var value in source)
        {
            AppendByte(value);
        }
    }

    public void Reset() => this = default;

    public readonly ulong ToUInt64() => _lanes;

    public readonly uint ToUInt32() => (uint)(_lanes ^ (_lanes >> 32));

    public readonly ushort ToUInt16()
    {
        var value = ToUInt32();
        return (ushort)(value ^ (value >> 16));
    }

    public readonly byte ToByte()
    {
        var value = ToUInt16();
        return (byte)(value ^ (value >> 8));
    }

    private void AppendByte(byte value)
    {
        _lanes ^= (ulong)value << (8 * _position);
        _position = (_position + 1) & 7;
    }
}
