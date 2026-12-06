using System.Security.Cryptography;
using System.Text;

namespace Viga.Windows.Hardware;

/// <summary>
///     A stable identifier of the machine, computed from hardware identifiers read with WMI, for example to bind a
///     license to a machine.
/// </summary>
/// <remarks>
///     <para>
///         The fingerprint is the SHA-256 hash, in hexadecimal, of the scope and the identifiers of the chosen components.
///         The scope (usually the application name) makes fingerprints of different applications unrelated, so one
///         application's fingerprint cannot be matched with another's.
///     </para>
///     <para>
///         Identifiers are trimmed, sorted and compared ignoring case; placeholder values that manufacturers leave in
///         place (<c>To be filled by O.E.M.</c>, <c>Default string</c>, an all-zero UUID...) count as missing, so they do
///         not make different machines look alike. A missing identifier does not stop the computation: the fingerprint
///         stays the same as long as the same identifiers are missing. Use <see cref="ReadIdentifiers()" /> to see what a
///         fingerprint is made of.
///     </para>
///     <para>Reading WMI takes from tens to hundreds of milliseconds; compute the fingerprint once and keep it.</para>
/// </remarks>
/// <example>
///     <code>
///     var fingerprint = HardwareFingerprint.Compute("Billing");                 // processor, BIOS, board, UUID
///     var strict = HardwareFingerprint.Compute("Billing", HardwareComponents.All);
///     </code>
/// </example>
public static class HardwareFingerprint
{
    // Values manufacturers and hypervisors leave instead of a real identifier.
    private static readonly HashSet<string> Placeholders = new(StringComparer.OrdinalIgnoreCase)
    {
        "0",
        "None",
        "Default string",
        "To be filled by O.E.M.",
        "System Serial Number",
        "Base Board Serial Number",
        "Not Specified",
        "Not Applicable",
        "N/A",
        "00000000-0000-0000-0000-000000000000",
        "FFFFFFFF-FFFF-FFFF-FFFF-FFFFFFFFFFFF",
        "03000200-0400-0500-0006-000700080009",
    };

    private static readonly (HardwareComponents Component, string Class, string Property, string? Condition)[] Sources =
    [
        (HardwareComponents.Processor, "Win32_Processor", "ProcessorId", null),
        (HardwareComponents.Bios, "Win32_BIOS", "SerialNumber", null),
        (HardwareComponents.BaseBoard, "Win32_BaseBoard", "SerialNumber", null),
        (HardwareComponents.SystemUuid, "Win32_ComputerSystemProduct", "UUID", null),
        (HardwareComponents.Disks, "Win32_DiskDrive", "SerialNumber", "MediaType = 'Fixed hard disk media'"),
        (HardwareComponents.VideoControllers, "Win32_VideoController", "PNPDeviceID", null),
        (HardwareComponents.NetworkAdapters, "Win32_NetworkAdapter", "MACAddress",
            "PhysicalAdapter = TRUE AND MACAddress IS NOT NULL"),
    ];

    /// <summary>
    ///     Computes the fingerprint of this machine from the <see cref="HardwareComponents.Default" /> components.
    /// </summary>
    /// <param name="scope">What the fingerprint is for, usually the application name; any non-blank text.</param>
    /// <returns>64 uppercase hexadecimal digits.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="scope" /> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="scope" /> is empty or white space.</exception>
    /// <exception cref="InvalidOperationException">None of the components has an identifier on this machine.</exception>
    /// <exception cref="System.Management.ManagementException">WMI could not be read.</exception>
    public static string Compute(string scope) => Compute(scope, HardwareComponents.Default, WmiReader.Instance);

    /// <summary>
    ///     Computes the fingerprint of this machine from the chosen components.
    /// </summary>
    /// <param name="scope">What the fingerprint is for, usually the application name; any non-blank text.</param>
    /// <param name="components">The components to read; at least one.</param>
    /// <returns>64 uppercase hexadecimal digits.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="scope" /> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="scope" /> is empty or white space.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="components" /> is none or has undefined flags.</exception>
    /// <exception cref="InvalidOperationException">None of the components has an identifier on this machine.</exception>
    /// <exception cref="System.Management.ManagementException">WMI could not be read.</exception>
    public static string Compute(string scope, HardwareComponents components) =>
        Compute(scope, components, WmiReader.Instance);

    /// <summary>
    ///     Reads the identifiers of every component, as a fingerprint uses them.
    /// </summary>
    /// <returns>The identifiers of each component; an empty list when it has none.</returns>
    /// <exception cref="System.Management.ManagementException">WMI could not be read.</exception>
    public static IReadOnlyDictionary<HardwareComponents, IReadOnlyList<string>> ReadIdentifiers() =>
        ReadIdentifiers(HardwareComponents.All, WmiReader.Instance);

    internal static string Compute(string scope, HardwareComponents components, IWmiReader reader)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(scope);
        if (components == HardwareComponents.None || (components & ~HardwareComponents.All) != 0)
        {
            throw new ArgumentOutOfRangeException(nameof(components), components,
                "Choose at least one hardware component, and only defined ones.");
        }

        var identifiers = ReadIdentifiers(components, reader);
        if (identifiers.Values.All(values => values.Count == 0))
        {
            throw new InvalidOperationException(
                $"None of the hardware components ({components}) has an identifier on this machine.");
        }

        var text = new StringBuilder("scope:").Append(scope.Trim()).Append('\n');
        foreach (var (component, values) in identifiers)
        {
            text.Append(component).Append(':').AppendJoin(',', values).Append('\n');
        }

        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text.ToString())));
    }

    internal static IReadOnlyDictionary<HardwareComponents, IReadOnlyList<string>> ReadIdentifiers(
        HardwareComponents components, IWmiReader reader)
    {
        var identifiers = new SortedDictionary<HardwareComponents, IReadOnlyList<string>>();
        foreach (var (component, className, property, condition) in Sources)
        {
            if ((components & component) == 0)
            {
                continue;
            }

            identifiers[component] = reader.Read(className, [property], condition)
                .Select(row => Normalize(row[property]))
                .OfType<string>()
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Order(StringComparer.OrdinalIgnoreCase)
                .ToArray();
        }

        return identifiers;
    }

    // Identifiers are compared ignoring case, so they are hashed in uppercase.
    private static string? Normalize(object? value)
    {
        var text = Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture)?.Trim();
        return string.IsNullOrEmpty(text) || Placeholders.Contains(text) ? null : text.ToUpperInvariant();
    }
}
