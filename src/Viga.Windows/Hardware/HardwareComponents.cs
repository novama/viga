namespace Viga.Windows.Hardware;

/// <summary>
///     The hardware a <see cref="HardwareFingerprint" /> is computed from.
/// </summary>
/// <remarks>
///     Each component adds identifiers that change when that hardware changes. The more components, the more a hardware
///     change alters the fingerprint; <see cref="Default" /> uses those that rarely change.
/// </remarks>
[Flags]
public enum HardwareComponents
{
    /// <summary>No component.</summary>
    None = 0,

    /// <summary>
    ///     The processor identifier (<c>Win32_Processor.ProcessorId</c>). It describes the processor model and features,
    ///     so it is the same on machines with the same processor; combine it with other components.
    /// </summary>
    Processor = 1,

    /// <summary>The BIOS serial number (<c>Win32_BIOS.SerialNumber</c>).</summary>
    Bios = 2,

    /// <summary>The motherboard serial number (<c>Win32_BaseBoard.SerialNumber</c>).</summary>
    BaseBoard = 4,

    /// <summary>
    ///     The SMBIOS system UUID (<c>Win32_ComputerSystemProduct.UUID</c>), set by the manufacturer or the hypervisor.
    /// </summary>
    SystemUuid = 8,

    /// <summary>The serial numbers of the fixed disks (<c>Win32_DiskDrive</c>); changes when a disk is replaced.</summary>
    Disks = 16,

    /// <summary>The device identifiers of the video controllers (<c>Win32_VideoController.PNPDeviceID</c>).</summary>
    VideoControllers = 32,

    /// <summary>
    ///     The MAC addresses of the physical network adapters (<c>Win32_NetworkAdapter</c>). Adapters that a driver,
    ///     a VPN or a dock adds or removes change it.
    /// </summary>
    NetworkAdapters = 64,

    /// <summary>The processor, BIOS, motherboard and system UUID: identifiers that rarely change.</summary>
    Default = Processor | Bios | BaseBoard | SystemUuid,

    /// <summary>Every component.</summary>
    All = Default | Disks | VideoControllers | NetworkAdapters,
}
