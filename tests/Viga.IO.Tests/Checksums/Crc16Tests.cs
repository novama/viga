using Viga.IO.Checksums;

namespace Viga.IO.Tests.Checksums;

public class Crc16Tests
{
    // Parameters and check values (the CRC of "123456789") from the Catalogue of parametrised CRC algorithms.
    public static TheoryData<string, ushort, ushort, bool, ushort, ushort> Catalogue => new()
    {
        { "ARC", 0x8005, 0x0000, true, 0x0000, 0xBB3D },
        { "MODBUS", 0x8005, 0xFFFF, true, 0x0000, 0x4B37 },
        { "IBM-3740", 0x1021, 0xFFFF, false, 0x0000, 0x29B1 },
        { "XMODEM", 0x1021, 0x0000, false, 0x0000, 0x31C3 },
        { "KERMIT", 0x1021, 0x0000, true, 0x0000, 0x2189 },
        { "GENIBUS", 0x1021, 0xFFFF, false, 0xFFFF, 0xD64E },
        { "GSM", 0x1021, 0x0000, false, 0xFFFF, 0xCE3C },
        { "IBM-SDLC", 0x1021, 0xFFFF, true, 0xFFFF, 0x906E },
        { "MCRF4XX", 0x1021, 0xFFFF, true, 0x0000, 0x6F91 },
        { "RIELLO", 0x1021, 0xB2AA, true, 0x0000, 0x63D0 },
        { "TMS37157", 0x1021, 0x89EC, true, 0x0000, 0x26B1 },
        { "ISO-IEC-14443-3-A", 0x1021, 0xC6C6, true, 0x0000, 0xBF05 },
        { "SPI-FUJITSU", 0x1021, 0x1D0F, false, 0x0000, 0xE5CC },
        { "MAXIM-DOW", 0x8005, 0x0000, true, 0xFFFF, 0x44C2 },
        { "USB", 0x8005, 0xFFFF, true, 0xFFFF, 0xB4C8 },
        { "UMTS", 0x8005, 0x0000, false, 0x0000, 0xFEE8 },
        { "CMS", 0x8005, 0xFFFF, false, 0x0000, 0xAEE7 },
        { "DDS-110", 0x8005, 0x800D, false, 0x0000, 0x9ECF },
        { "DNP", 0x3D65, 0x0000, true, 0xFFFF, 0xEA82 },
        { "CDMA2000", 0xC867, 0xFFFF, false, 0x0000, 0x4C06 },
        { "T10-DIF", 0x8BB7, 0x0000, false, 0x0000, 0xD0DB },
    };

    [Theory]
    [MemberData(nameof(Catalogue))]
    public void HashToUInt16_MatchesTheCatalogueCheckValue(string name, ushort polynomial, ushort initialValue,
        bool reflected, ushort finalXor, ushort check)
    {
        var variant = new Crc16Variant(polynomial, initialValue, reflected, finalXor);

        Crc16.HashToUInt16(ChecksumData.Check, variant).ShouldBe(check, name);
    }

    [Fact]
    public void Presets_HaveTheCatalogueParametersAndCheckValues()
    {
        Crc16.HashToUInt16(ChecksumData.Check, Crc16Variant.Arc).ShouldBe((ushort)0xBB3D);
        Crc16.HashToUInt16(ChecksumData.Check, Crc16Variant.Modbus).ShouldBe((ushort)0x4B37);
        Crc16.HashToUInt16(ChecksumData.Check, Crc16Variant.Ibm3740).ShouldBe((ushort)0x29B1);
        Crc16.HashToUInt16(ChecksumData.Check, Crc16Variant.XModem).ShouldBe((ushort)0x31C3);

        var modbus = Crc16Variant.Modbus;
        (modbus.Polynomial, modbus.InitialValue, modbus.Reflected, modbus.FinalXor)
            .ShouldBe(((ushort)0x8005, (ushort)0xFFFF, true, (ushort)0x0000));
        Crc16Variant.Ibm3740.Reflected.ShouldBeFalse();
    }

    [Fact]
    public void HashToUInt16_MatchesVersion1()
    {
        // Novutils 1.x: Crc16 (ChecksumType.Crc16), ModBusCrcChecksum and CrcCcitt.
        Crc16.HashToUInt16(ChecksumData.Random64, Crc16Variant.Arc).ShouldBe((ushort)0x37DA);
        Crc16.HashToUInt16(ChecksumData.Random64, Crc16Variant.Modbus).ShouldBe((ushort)0x189A);
        Crc16.HashToUInt16(ChecksumData.Random64, Crc16Variant.Ibm3740).ShouldBe((ushort)0xDD74);
        Crc16.HashToUInt16(ChecksumData.Random13, Crc16Variant.Arc).ShouldBe((ushort)0x455A);
        Crc16.HashToUInt16(ChecksumData.Random13, Crc16Variant.Modbus).ShouldBe((ushort)0xAE59);
        Crc16.HashToUInt16(ChecksumData.Random13, Crc16Variant.Ibm3740).ShouldBe((ushort)0x8EBF);
    }

    [Fact]
    public void HashToUInt16_OfEmptyData_IsTheInitialValueCombinedWithTheFinalXor()
    {
        Crc16.HashToUInt16([], Crc16Variant.Arc).ShouldBe((ushort)0x0000);
        Crc16.HashToUInt16([], Crc16Variant.Modbus).ShouldBe((ushort)0xFFFF);
        Crc16.HashToUInt16([], new Crc16Variant(0x1021, 0x1234, false, 0x00FF)).ShouldBe((ushort)(0x1234 ^ 0x00FF));

        // A reflected variant reflects the register on output, so the initial value comes out reflected.
        Crc16.HashToUInt16([], new Crc16Variant(0x1021, 0x1234, true, 0x00FF)).ShouldBe((ushort)(0x2C48 ^ 0x00FF));
    }

    [Fact]
    public void Modbus_MatchesAFrameFromTheSpecification()
    {
        // Read 10 holding registers from unit 1; the frame ends with C5 CD, low byte first.
        Crc16.HashToUInt16([0x01, 0x03, 0x00, 0x00, 0x00, 0x0A], Crc16Variant.Modbus).ShouldBe((ushort)0xCDC5);
    }

    [Fact]
    public void HashToUInt16_MatchesABitByBitImplementationForRandomVariants()
    {
        var random = new Random(16);
        for (var round = 0; round < 500; round++)
        {
            var polynomial = (ushort)random.Next(0x10000);
            var initialValue = (ushort)random.Next(0x10000);
            var reflected = random.Next(2) == 1;
            var finalXor = (ushort)random.Next(0x10000);
            var data = ChecksumData.RandomBytes(random.Next(0, 40), round);

            Crc16.HashToUInt16(data, new Crc16Variant(polynomial, initialValue, reflected, finalXor))
                .ShouldBe(Reference(data, polynomial, initialValue, reflected, finalXor),
                    $"poly 0x{polynomial:X4}, init 0x{initialValue:X4}, reflected {reflected}, xorout 0x{finalXor:X4}");
        }
    }

    [Fact]
    public void Append_InPieces_GivesTheSameResultAsAtOnce()
    {
        var variant = new Crc16Variant(0x1021, 0xB2AA, true, 0xFFFF);
        var data = ChecksumData.Random64;
        var expected = Crc16.HashToUInt16(data, variant);

        for (var split = 0; split <= data.Length; split++)
        {
            var crc = new Crc16(variant);
            crc.Append(data.AsSpan(0, split));
            crc.Append(data.AsSpan(split));
            crc.GetCurrentHashAsUInt16().ShouldBe(expected, $"split at {split}");
        }
    }

    [Fact]
    public void Reset_StartsOver()
    {
        var crc = new Crc16(Crc16Variant.Modbus);
        crc.Variant.ShouldBeSameAs(Crc16Variant.Modbus);
        crc.GetCurrentHashAsUInt16().ShouldBe((ushort)0xFFFF);
        crc.Append(ChecksumData.Random64);

        crc.Reset();
        crc.Append(ChecksumData.Check);

        crc.GetCurrentHashAsUInt16().ShouldBe((ushort)0x4B37);
    }

    [Fact]
    public void NullVariant_Throws()
    {
        Should.Throw<ArgumentNullException>(() => new Crc16(null!)).ParamName.ShouldBe("variant");
        Should.Throw<ArgumentNullException>(() => { _ = Crc16.HashToUInt16([], null!); }).ParamName.ShouldBe("variant");
    }

    // The Rocksoft model, one bit at a time: reflect each input byte, shift it through the register most
    // significant bit first, and reflect the register at the end.
    private static ushort Reference(byte[] data, ushort polynomial, ushort initialValue, bool reflected, ushort finalXor)
    {
        var register = (int)initialValue;
        foreach (var value in data)
        {
            register ^= (reflected ? Reflect(value, 8) : value) << 8;
            for (var bit = 0; bit < 8; bit++)
            {
                register = ((register & 0x8000) != 0 ? (register << 1) ^ polynomial : register << 1) & 0xFFFF;
            }
        }

        return (ushort)((reflected ? Reflect(register, 16) : register) ^ finalXor);
    }

    private static int Reflect(int value, int width)
    {
        var result = 0;
        for (var bit = 0; bit < width; bit++)
        {
            result = (result << 1) | ((value >> bit) & 1);
        }

        return result;
    }
}
