using System.Globalization;

namespace Viga.Windows.Hardware;

/// <summary>
///     A description of the machine's hardware for diagnostics: models, manufacturers, versions and memory, read with
///     WMI. Unlike <see cref="HardwareFingerprint" /> it holds no serial numbers.
/// </summary>
/// <remarks>A value WMI does not report is null; a list with nothing to report is empty.</remarks>
/// <example>
///     <code>
///     var hardware = HardwareInfo.Read();
///     logger.LogInformation("Running on {Model} with {Processors}", hardware.SystemModel, hardware.Processors);
///     </code>
/// </example>
public sealed record HardwareInfo
{
    /// <summary>Gets the system manufacturer (<c>Win32_ComputerSystem.Manufacturer</c>).</summary>
    public string? SystemManufacturer { get; init; }

    /// <summary>Gets the system model (<c>Win32_ComputerSystem.Model</c>).</summary>
    public string? SystemModel { get; init; }

    /// <summary>Gets the physical memory in bytes (<c>Win32_ComputerSystem.TotalPhysicalMemory</c>).</summary>
    public long? TotalPhysicalMemoryBytes { get; init; }

    /// <summary>Gets the name of each processor (<c>Win32_Processor.Name</c>).</summary>
    public IReadOnlyList<string> Processors { get; init; } = [];

    /// <summary>Gets the BIOS manufacturer (<c>Win32_BIOS.Manufacturer</c>).</summary>
    public string? BiosManufacturer { get; init; }

    /// <summary>Gets the BIOS version (<c>Win32_BIOS.SMBIOSBIOSVersion</c>).</summary>
    public string? BiosVersion { get; init; }

    /// <summary>Gets the motherboard manufacturer (<c>Win32_BaseBoard.Manufacturer</c>).</summary>
    public string? BaseBoardManufacturer { get; init; }

    /// <summary>Gets the motherboard product (<c>Win32_BaseBoard.Product</c>).</summary>
    public string? BaseBoardProduct { get; init; }

    /// <summary>Gets the model of each disk drive (<c>Win32_DiskDrive.Model</c>).</summary>
    public IReadOnlyList<string> Disks { get; init; } = [];

    /// <summary>
    ///     Gets each video controller, with its driver version: <c>NVIDIA GeForce RTX 3060 (driver 32.0.15.6094)</c>.
    /// </summary>
    public IReadOnlyList<string> VideoControllers { get; init; } = [];

    /// <summary>
    ///     Reads the hardware description of this machine.
    /// </summary>
    /// <returns>The description.</returns>
    /// <exception cref="System.Management.ManagementException">WMI could not be read.</exception>
    public static HardwareInfo Read() => Read(WmiReader.Instance);

    internal static HardwareInfo Read(IWmiReader reader)
    {
        var system = First(reader.Read("Win32_ComputerSystem", ["Manufacturer", "Model", "TotalPhysicalMemory"], null));
        var bios = First(reader.Read("Win32_BIOS", ["Manufacturer", "SMBIOSBIOSVersion"], null));
        var board = First(reader.Read("Win32_BaseBoard", ["Manufacturer", "Product"], null));
        return new HardwareInfo
        {
            SystemManufacturer = Text(system, "Manufacturer"),
            SystemModel = Text(system, "Model"),
            TotalPhysicalMemoryBytes = Number(system, "TotalPhysicalMemory"),
            Processors = Texts(reader.Read("Win32_Processor", ["Name"], null), row => Text(row, "Name")),
            BiosManufacturer = Text(bios, "Manufacturer"),
            BiosVersion = Text(bios, "SMBIOSBIOSVersion"),
            BaseBoardManufacturer = Text(board, "Manufacturer"),
            BaseBoardProduct = Text(board, "Product"),
            Disks = Texts(reader.Read("Win32_DiskDrive", ["Model"], null), row => Text(row, "Model")),
            VideoControllers = Texts(reader.Read("Win32_VideoController", ["Name", "DriverVersion"], null),
                VideoController),
        };
    }

    private static IReadOnlyDictionary<string, object?>? First(
        IReadOnlyList<IReadOnlyDictionary<string, object?>> rows) => rows.Count > 0 ? rows[0] : null;

    private static string? VideoController(IReadOnlyDictionary<string, object?> row) =>
        (Text(row, "Name"), Text(row, "DriverVersion")) switch
        {
            (null, _) => null,
            (var name, null) => name,
            var (name, driver) => $"{name} (driver {driver})",
        };

    private static string[] Texts(IEnumerable<IReadOnlyDictionary<string, object?>> rows,
        Func<IReadOnlyDictionary<string, object?>, string?> select) =>
        rows.Select(select).OfType<string>().ToArray();

    private static string? Text(IReadOnlyDictionary<string, object?>? row, string property)
    {
        var text = Convert.ToString(row?.GetValueOrDefault(property), CultureInfo.InvariantCulture)?.Trim();
        return string.IsNullOrEmpty(text) ? null : text;
    }

    private static long? Number(IReadOnlyDictionary<string, object?>? row, string property) =>
        row?.GetValueOrDefault(property) is { } value ? Convert.ToInt64(value, CultureInfo.InvariantCulture) : null;
}
