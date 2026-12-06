using Viga.IO.Checksums;

namespace Viga.IO.Tests.Checksums;

public class XorTests
{
    [Fact]
    public void Hash_MatchesVersion1()
    {
        var data = ChecksumData.Random64;

        Xor8.HashToByte(data).ShouldBe((byte)0x3A);
        Xor16.HashToUInt16(data).ShouldBe((ushort)0xF2C8);
        Xor32.HashToUInt32(data).ShouldBe(0x6AE3982Bu);
        Xor64.HashToUInt64(data).ShouldBe(0x58DD4630323EDE1Bul);
        Xor8.HashToByte(ChecksumData.Check).ShouldBe((byte)0x31);
        Xor8.HashToByte(ChecksumData.Random13).ShouldBe((byte)0xEC);
    }

    [Fact]
    public void Hash_OfEmptyData_IsZero()
    {
        // Novutils 1.x threw ArgumentOutOfRangeException for empty data.
        Xor8.HashToByte([]).ShouldBe((byte)0);
        Xor16.HashToUInt16([]).ShouldBe((ushort)0);
        Xor32.HashToUInt32([]).ShouldBe(0u);
        Xor64.HashToUInt64([]).ShouldBe(0ul);
    }

    [Fact]
    public void Hash_ReadsLittleEndianWords_AndPadsAPartialWordWithZeros()
    {
        // Novutils 1.x threw ArgumentException when the length was not a multiple of the word size.
        byte[] data = [0x01, 0x02, 0x03];

        Xor16.HashToUInt16(data).ShouldBe((ushort)(0x0201 ^ 0x0003));
        Xor32.HashToUInt32(data).ShouldBe(0x00030201u);
        Xor64.HashToUInt64([0x01, 0x02, 0x03, 0x04, 0x05, 0x06, 0x07, 0x08, 0xFF]).ShouldBe(0x08070605040302FEul);
    }

    [Fact]
    public void Hash_MatchesAWordByWordImplementation()
    {
        for (var length = 0; length <= 40; length++)
        {
            var data = ChecksumData.RandomBytes(length, length);

            Xor8.HashToByte(data).ShouldBe((byte)Reference(data, 1), $"length {length}");
            Xor16.HashToUInt16(data).ShouldBe((ushort)Reference(data, 2), $"length {length}");
            Xor32.HashToUInt32(data).ShouldBe((uint)Reference(data, 4), $"length {length}");
            Xor64.HashToUInt64(data).ShouldBe(Reference(data, 8), $"length {length}");
        }
    }

    [Fact]
    public void Append_InPieces_GivesTheSameResultAsAtOnce()
    {
        var data = ChecksumData.RandomBytes(37, 3);
        for (var first = 0; first <= data.Length; first++)
        {
            for (var second = first; second <= data.Length; second += 3)
            {
                var xor8 = new Xor8();
                var xor16 = new Xor16();
                var xor32 = new Xor32();
                var xor64 = new Xor64();
                foreach (var (start, end) in new[] { (0, first), (first, second), (second, data.Length) })
                {
                    xor8.Append(data.AsSpan(start..end));
                    xor16.Append(data.AsSpan(start..end));
                    xor32.Append(data.AsSpan(start..end));
                    xor64.Append(data.AsSpan(start..end));
                }

                var pieces = $"pieces ending at {first} and {second}";
                xor8.GetCurrentHashAsByte().ShouldBe(Xor8.HashToByte(data), pieces);
                xor16.GetCurrentHashAsUInt16().ShouldBe(Xor16.HashToUInt16(data), pieces);
                xor32.GetCurrentHashAsUInt32().ShouldBe(Xor32.HashToUInt32(data), pieces);
                xor64.GetCurrentHashAsUInt64().ShouldBe(Xor64.HashToUInt64(data), pieces);
            }
        }
    }

    [Fact]
    public void AppendWord_IsTheSameAsAppendingItsLittleEndianBytes_EvenAfterAPartialWord()
    {
        var xor16 = new Xor16();
        xor16.Append([0xAA]);
        xor16.Append((ushort)0x1234);
        xor16.GetCurrentHashAsUInt16().ShouldBe(Xor16.HashToUInt16([0xAA, 0x34, 0x12]));

        var xor32 = new Xor32();
        xor32.Append(0x12345678u);
        xor32.Append(0x0F0F0F0Fu);
        xor32.GetCurrentHashAsUInt32().ShouldBe(0x12345678u ^ 0x0F0F0F0Fu);

        var xor64 = new Xor64();
        xor64.Append([0x01, 0x02, 0x03]);
        xor64.Append(0x1122334455667788ul);
        xor64.GetCurrentHashAsUInt64().ShouldBe(
            Xor64.HashToUInt64([0x01, 0x02, 0x03, 0x88, 0x77, 0x66, 0x55, 0x44, 0x33, 0x22, 0x11]));

        var xor8 = new Xor8();
        xor8.Append((byte)0x0F);
        xor8.Append((byte)0xF1);
        xor8.GetCurrentHashAsByte().ShouldBe((byte)0xFE);
    }

    [Fact]
    public void Reset_StartsOver()
    {
        var xor8 = new Xor8();
        var xor16 = new Xor16();
        var xor32 = new Xor32();
        var xor64 = new Xor64();
        xor8.Append([1, 2, 3]);
        xor16.Append([1, 2, 3]);
        xor32.Append([1, 2, 3]);
        xor64.Append([1, 2, 3]);

        xor8.Reset();
        xor16.Reset();
        xor32.Reset();
        xor64.Reset();
        xor8.Append(ChecksumData.Random64);
        xor16.Append(ChecksumData.Random64);
        xor32.Append(ChecksumData.Random64);
        xor64.Append(ChecksumData.Random64);

        // A leftover partial word from before the reset would shift every later byte.
        xor8.GetCurrentHashAsByte().ShouldBe((byte)0x3A);
        xor16.GetCurrentHashAsUInt16().ShouldBe((ushort)0xF2C8);
        xor32.GetCurrentHashAsUInt32().ShouldBe(0x6AE3982Bu);
        xor64.GetCurrentHashAsUInt64().ShouldBe(0x58DD4630323EDE1Bul);
    }

    private static ulong Reference(byte[] data, int wordSize)
    {
        var padded = new byte[(data.Length + wordSize - 1) / wordSize * wordSize];
        data.CopyTo(padded, 0);

        ulong result = 0;
        for (var offset = 0; offset < padded.Length; offset += wordSize)
        {
            ulong word = 0;
            for (var index = wordSize - 1; index >= 0; index--)
            {
                word = (word << 8) | padded[offset + index];
            }

            result ^= word;
        }

        return result;
    }
}
