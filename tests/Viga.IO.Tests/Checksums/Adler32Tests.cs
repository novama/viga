using Viga.IO.Checksums;

namespace Viga.IO.Tests.Checksums;

public class Adler32Tests
{
    [Fact]
    public void HashToUInt32_MatchesTheCheckValueAndTheRfcExample()
    {
        Adler32.HashToUInt32(ChecksumData.Check).ShouldBe(0x091E01DEu);
        Adler32.HashToUInt32("Wikipedia"u8).ShouldBe(0x11E60398u);
    }

    [Fact]
    public void HashToUInt32_OfEmptyData_IsOne() => Adler32.HashToUInt32([]).ShouldBe(1u);

    [Fact]
    public void HashToUInt32_MatchesVersion1()
    {
        Adler32.HashToUInt32(ChecksumData.Random64).ShouldBe(0x035A2007u);
        Adler32.HashToUInt32(ChecksumData.Random13).ShouldBe(0x2F370621u);
    }

    [Theory]
    [InlineData(5551, 0xFF)]
    [InlineData(5552, 0xFF)]
    [InlineData(5553, 0xFF)]
    [InlineData(1_000_000, 0xFF)]
    [InlineData(1_000_000, -1)]
    public void HashToUInt32_OfLongData_MatchesAModuloAfterEveryByte(int length, int fill)
    {
        var data = fill < 0 ? ChecksumData.RandomBytes(length, length) : Enumerable.Repeat((byte)fill, length).ToArray();

        Adler32.HashToUInt32(data).ShouldBe(Reference(data));
    }

    [Fact]
    public void Append_InPieces_GivesTheSameResultAsAtOnce()
    {
        var data = ChecksumData.RandomBytes(12_000, 7);
        var expected = Adler32.HashToUInt32(data);

        foreach (var split in new[] { 0, 1, 5551, 5552, 5553, 11_999, 12_000 })
        {
            var adler = new Adler32();
            adler.Append(data.AsSpan(0, split));
            adler.Append(data.AsSpan(split));
            adler.GetCurrentHashAsUInt32().ShouldBe(expected, $"split at {split}");
        }
    }

    [Fact]
    public void Reset_StartsOver()
    {
        var adler = new Adler32();
        adler.GetCurrentHashAsUInt32().ShouldBe(1u);
        adler.Append(ChecksumData.Random64);

        adler.Reset();
        adler.Append(ChecksumData.Check);

        adler.GetCurrentHashAsUInt32().ShouldBe(0x091E01DEu);
    }

    private static uint Reference(byte[] data)
    {
        uint a = 1, b = 0;
        foreach (var value in data)
        {
            a = (a + value) % 65521;
            b = (b + a) % 65521;
        }

        return (b << 16) | a;
    }
}
