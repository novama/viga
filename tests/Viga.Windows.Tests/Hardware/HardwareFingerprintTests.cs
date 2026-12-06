using System.Security.Cryptography;
using System.Text;
using Viga.Windows.Hardware;

namespace Viga.Windows.Tests.Hardware;

public class HardwareFingerprintTests
{
    private static FakeWmiReader Machine() => new FakeWmiReader()
        .Add("Win32_Processor", ("ProcessorId", "BFEBFBFF000906EA"))
        .Add("Win32_BIOS", ("SerialNumber", "5CD1234XYZ"))
        .Add("Win32_BaseBoard", ("SerialNumber", "PFKWX018J1A0EB"))
        .Add("Win32_ComputerSystemProduct", ("UUID", "4C4C4544-0042-3510-8052-B4C04F4E3732"))
        .Add("Win32_DiskDrive", ("SerialNumber", "S4EVNF0M123456"))
        .Add("Win32_DiskDrive", ("SerialNumber", "WD-WX12A34B5678"))
        .Add("Win32_VideoController", ("PNPDeviceID", @"PCI\VEN_10DE&DEV_2504"))
        .Add("Win32_NetworkAdapter", ("MACAddress", "00:1A:2B:3C:4D:5E"));

    private static string Sha256(string text) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)));

    [Fact]
    public void Compute_HashesTheScopeAndEachComponentInOrder()
    {
        var expected = Sha256("scope:Billing\n" +
                              "Processor:BFEBFBFF000906EA\n" +
                              "Bios:5CD1234XYZ\n" +
                              "BaseBoard:PFKWX018J1A0EB\n" +
                              "SystemUuid:4C4C4544-0042-3510-8052-B4C04F4E3732\n");

        HardwareFingerprint.Compute("Billing", HardwareComponents.Default, Machine()).ShouldBe(expected);
    }

    [Fact]
    public void Compute_JoinsSeveralIdentifiersOfAComponentSorted()
    {
        var expected = Sha256("scope:Billing\nDisks:S4EVNF0M123456,WD-WX12A34B5678\n");

        HardwareFingerprint.Compute("Billing", HardwareComponents.Disks, Machine()).ShouldBe(expected);
    }

    [Fact]
    public void Compute_Returns64UppercaseHexDigits()
    {
        var fingerprint = HardwareFingerprint.Compute("Billing", HardwareComponents.All, Machine());

        fingerprint.ShouldMatch("^[0-9A-F]{64}$");
    }

    [Fact]
    public void Compute_DiffersByScope()
    {
        HardwareFingerprint.Compute("Billing", HardwareComponents.Default, Machine())
            .ShouldNotBe(HardwareFingerprint.Compute("Payroll", HardwareComponents.Default, Machine()));
    }

    [Fact]
    public void Compute_TrimsTheScope()
    {
        HardwareFingerprint.Compute("  Billing ", HardwareComponents.Default, Machine())
            .ShouldBe(HardwareFingerprint.Compute("Billing", HardwareComponents.Default, Machine()));
    }

    [Fact]
    public void Compute_DiffersByComponents()
    {
        HardwareFingerprint.Compute("Billing", HardwareComponents.Default, Machine())
            .ShouldNotBe(HardwareFingerprint.Compute("Billing", HardwareComponents.All, Machine()));
    }

    [Fact]
    public void Compute_TellsApartTheSameValueInDifferentComponents()
    {
        var inBios = new FakeWmiReader().Add("Win32_BIOS", ("SerialNumber", "ABC123"));
        var inBoard = new FakeWmiReader().Add("Win32_BaseBoard", ("SerialNumber", "ABC123"));

        HardwareFingerprint.Compute("Billing", HardwareComponents.Default, inBios)
            .ShouldNotBe(HardwareFingerprint.Compute("Billing", HardwareComponents.Default, inBoard));
    }

    [Fact]
    public void Compute_IgnoresCaseOrderWhiteSpaceAndRepeatsOfIdentifiers()
    {
        var reordered = new FakeWmiReader()
            .Add("Win32_DiskDrive", ("SerialNumber", "  wd-wx12a34b5678 "))
            .Add("Win32_DiskDrive", ("SerialNumber", "S4EVNF0M123456"))
            .Add("Win32_DiskDrive", ("SerialNumber", "s4evnf0m123456"));

        HardwareFingerprint.Compute("Billing", HardwareComponents.Disks, reordered)
            .ShouldBe(HardwareFingerprint.Compute("Billing", HardwareComponents.Disks, Machine()));
    }

    [Theory]
    [InlineData("To be filled by O.E.M.")]
    [InlineData("to be filled by o.e.m.")]
    [InlineData("Default string")]
    [InlineData("System Serial Number")]
    [InlineData("Base Board Serial Number")]
    [InlineData("Not Specified")]
    [InlineData("Not Applicable")]
    [InlineData("N/A")]
    [InlineData("None")]
    [InlineData("0")]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void Compute_TreatsPlaceholdersAsMissing(string? placeholder)
    {
        var withPlaceholder = new FakeWmiReader()
            .Add("Win32_BIOS", ("SerialNumber", "5CD1234XYZ"))
            .Add("Win32_BaseBoard", ("SerialNumber", placeholder));
        var without = new FakeWmiReader().Add("Win32_BIOS", ("SerialNumber", "5CD1234XYZ"));

        HardwareFingerprint.Compute("Billing", HardwareComponents.Default, withPlaceholder)
            .ShouldBe(HardwareFingerprint.Compute("Billing", HardwareComponents.Default, without));
    }

    [Theory]
    [InlineData("00000000-0000-0000-0000-000000000000")]
    [InlineData("FFFFFFFF-FFFF-FFFF-FFFF-FFFFFFFFFFFF")]
    [InlineData("ffffffff-ffff-ffff-ffff-ffffffffffff")]
    [InlineData("03000200-0400-0500-0006-000700080009")]
    public void Compute_TreatsPlaceholderUuidsAsMissing(string uuid)
    {
        var withPlaceholder = new FakeWmiReader()
            .Add("Win32_BIOS", ("SerialNumber", "5CD1234XYZ"))
            .Add("Win32_ComputerSystemProduct", ("UUID", uuid));
        var without = new FakeWmiReader().Add("Win32_BIOS", ("SerialNumber", "5CD1234XYZ"));

        HardwareFingerprint.Compute("Billing", HardwareComponents.Default, withPlaceholder)
            .ShouldBe(HardwareFingerprint.Compute("Billing", HardwareComponents.Default, without));
    }

    [Fact]
    public void Compute_KeepsGoingWhenSomeComponentsHaveNoIdentifier()
    {
        var expected = Sha256("scope:Billing\nProcessor:\nBios:5CD1234XYZ\nBaseBoard:\nSystemUuid:\n");
        var reader = new FakeWmiReader().Add("Win32_BIOS", ("SerialNumber", "5CD1234XYZ"));

        HardwareFingerprint.Compute("Billing", HardwareComponents.Default, reader).ShouldBe(expected);
    }

    [Fact]
    public void Compute_ThrowsWhenNoComponentHasAnIdentifier()
    {
        var reader = new FakeWmiReader().Add("Win32_BIOS", ("SerialNumber", "To be filled by O.E.M."));

        var exception = Should.Throw<InvalidOperationException>(
            () => HardwareFingerprint.Compute("Billing", HardwareComponents.Default, reader));
        exception.Message.ShouldContain("(Default)");
    }

    [Fact]
    public void Compute_ReadsOnlyTheChosenComponents()
    {
        var reader = Machine();

        HardwareFingerprint.Compute("Billing", HardwareComponents.Bios | HardwareComponents.NetworkAdapters, reader);

        reader.Queries.Select(query => query.ClassName).ShouldBe(["Win32_BIOS", "Win32_NetworkAdapter"]);
    }

    [Fact]
    public void ReadIdentifiers_AsksForFixedDisksAndPhysicalAdaptersOnly()
    {
        var reader = Machine();

        HardwareFingerprint.ReadIdentifiers(HardwareComponents.All, reader);

        reader.Queries.ShouldContain(query => query.ClassName == "Win32_DiskDrive"
                                              && query.Condition == "MediaType = 'Fixed hard disk media'");
        reader.Queries.ShouldContain(query => query.ClassName == "Win32_NetworkAdapter"
                                              && query.Condition == "PhysicalAdapter = TRUE AND MACAddress IS NOT NULL");
        reader.Queries.Where(query => query.ClassName is not ("Win32_DiskDrive" or "Win32_NetworkAdapter"))
            .ShouldAllBe(query => query.Condition == null);
    }

    [Fact]
    public void ReadIdentifiers_ListsEachChosenComponentNormalized()
    {
        var reader = new FakeWmiReader()
            .Add("Win32_VideoController", ("PNPDeviceID", @" pci\ven_10de&dev_2504 "))
            .Add("Win32_DiskDrive", ("SerialNumber", "Default string"));

        var identifiers = HardwareFingerprint.ReadIdentifiers(
            HardwareComponents.Disks | HardwareComponents.VideoControllers, reader);

        identifiers.Keys.ShouldBe([HardwareComponents.Disks, HardwareComponents.VideoControllers]);
        identifiers[HardwareComponents.Disks].ShouldBeEmpty();
        identifiers[HardwareComponents.VideoControllers].ShouldBe([@"PCI\VEN_10DE&DEV_2504"]);
    }

    [Theory]
    [InlineData(HardwareComponents.None)]
    [InlineData((HardwareComponents)128)]
    [InlineData(HardwareComponents.Bios | (HardwareComponents)256)]
    public void Compute_RejectsNoOrUndefinedComponents(HardwareComponents components)
    {
        var exception = Should.Throw<ArgumentOutOfRangeException>(
            () => HardwareFingerprint.Compute("Billing", components, Machine()));
        exception.ParamName.ShouldBe("components");
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Compute_RejectsABlankScope(string scope)
    {
        Should.Throw<ArgumentException>(() => HardwareFingerprint.Compute(scope, HardwareComponents.Default, Machine()))
            .ParamName.ShouldBe("scope");
    }

    [Fact]
    public void Compute_RejectsANullScope()
    {
        Should.Throw<ArgumentNullException>(() => HardwareFingerprint.Compute(null!, HardwareComponents.Default, Machine()));
    }
}
