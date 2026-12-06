using Viga.Windows.Hardware;

namespace Viga.Windows.Tests.Hardware;

public class HardwareInfoTests
{
    [Fact]
    public void Read_DescribesTheMachine()
    {
        var reader = new FakeWmiReader()
            .Add("Win32_ComputerSystem", ("Manufacturer", "Dell Inc."), ("Model", "Precision 3660"),
                ("TotalPhysicalMemory", 34_076_000_256UL))
            .Add("Win32_Processor", ("Name", "12th Gen Intel(R) Core(TM) i7-12700"))
            .Add("Win32_BIOS", ("Manufacturer", "Dell Inc."), ("SMBIOSBIOSVersion", "2.14.0"))
            .Add("Win32_BaseBoard", ("Manufacturer", "Dell Inc."), ("Product", "0PRJ5X"))
            .Add("Win32_DiskDrive", ("Model", "Samsung SSD 980 PRO 1TB"))
            .Add("Win32_DiskDrive", ("Model", "WDC WD20EZBX-00AYRA0"))
            .Add("Win32_VideoController", ("Name", "NVIDIA RTX A2000"), ("DriverVersion", "32.0.15.6094"));

        var hardware = HardwareInfo.Read(reader);

        hardware.SystemManufacturer.ShouldBe("Dell Inc.");
        hardware.SystemModel.ShouldBe("Precision 3660");
        hardware.TotalPhysicalMemoryBytes.ShouldBe(34_076_000_256L);
        hardware.Processors.ShouldBe(["12th Gen Intel(R) Core(TM) i7-12700"]);
        hardware.BiosManufacturer.ShouldBe("Dell Inc.");
        hardware.BiosVersion.ShouldBe("2.14.0");
        hardware.BaseBoardManufacturer.ShouldBe("Dell Inc.");
        hardware.BaseBoardProduct.ShouldBe("0PRJ5X");
        hardware.Disks.ShouldBe(["Samsung SSD 980 PRO 1TB", "WDC WD20EZBX-00AYRA0"]);
        hardware.VideoControllers.ShouldBe(["NVIDIA RTX A2000 (driver 32.0.15.6094)"]);
    }

    [Fact]
    public void Read_LeavesNullAndEmptyWhatWmiDoesNotReport()
    {
        var hardware = HardwareInfo.Read(new FakeWmiReader());

        hardware.ShouldBe(new HardwareInfo());
        hardware.SystemManufacturer.ShouldBeNull();
        hardware.TotalPhysicalMemoryBytes.ShouldBeNull();
        hardware.Processors.ShouldBeEmpty();
        hardware.Disks.ShouldBeEmpty();
        hardware.VideoControllers.ShouldBeEmpty();
    }

    [Fact]
    public void Read_TrimsTextAndTreatsBlankAsMissing()
    {
        var reader = new FakeWmiReader()
            .Add("Win32_ComputerSystem", ("Manufacturer", "  LENOVO  "), ("Model", "   "))
            .Add("Win32_Processor", ("Name", "   "))
            .Add("Win32_Processor", ("Name", " AMD Ryzen 7 5800X 8-Core Processor "));

        var hardware = HardwareInfo.Read(reader);

        hardware.SystemManufacturer.ShouldBe("LENOVO");
        hardware.SystemModel.ShouldBeNull();
        hardware.Processors.ShouldBe(["AMD Ryzen 7 5800X 8-Core Processor"]);
    }

    [Fact]
    public void Read_ListsAVideoControllerWithoutADriverByName()
    {
        var reader = new FakeWmiReader()
            .Add("Win32_VideoController", ("Name", "Microsoft Basic Display Adapter"))
            .Add("Win32_VideoController", ("DriverVersion", "10.0.26100.1"));

        HardwareInfo.Read(reader).VideoControllers.ShouldBe(["Microsoft Basic Display Adapter"]);
    }

    [Fact]
    public void Read_UsesTheFirstSystemBiosAndBoard()
    {
        var reader = new FakeWmiReader()
            .Add("Win32_ComputerSystem", ("Model", "First"))
            .Add("Win32_ComputerSystem", ("Model", "Second"))
            .Add("Win32_BIOS", ("SMBIOSBIOSVersion", "1.0"))
            .Add("Win32_BIOS", ("SMBIOSBIOSVersion", "2.0"))
            .Add("Win32_BaseBoard", ("Product", "A"))
            .Add("Win32_BaseBoard", ("Product", "B"));

        var hardware = HardwareInfo.Read(reader);

        hardware.SystemModel.ShouldBe("First");
        hardware.BiosVersion.ShouldBe("1.0");
        hardware.BaseBoardProduct.ShouldBe("A");
    }

    [Fact]
    public void Read_ReadsNoSerialNumbers()
    {
        var reader = new FakeWmiReader();

        HardwareInfo.Read(reader);

        reader.Queries.SelectMany(query => query.Properties).ShouldNotContain("SerialNumber");
        reader.Queries.ShouldAllBe(query => query.Condition == null);
    }
}
