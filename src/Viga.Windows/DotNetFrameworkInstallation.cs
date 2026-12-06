using Microsoft.Win32;

namespace Viga.Windows;

/// <summary>
///     The .NET Framework 4.5 or later installed on the machine, for diagnostics.
/// </summary>
/// <remarks>
///     <para>
///         Read the way Microsoft documents it: the <c>Release</c> value of
///         <c>HKLM\SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full</c>, mapped to the latest version whose minimum
///         release it reaches (4.5 to 4.8.1). A release newer than the versions this package knows maps to 4.8.1;
///         <see cref="Release" /> tells it apart. .NET (Core) and .NET 5 or later are separate products and are not
///         reported here.
///     </para>
///     <para>
///         <see cref="System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription" /> gives only the runtime
///         the current application runs on, not what is installed.
///     </para>
/// </remarks>
/// <param name="Version">The version, such as 4.8.1.</param>
/// <param name="Release">The <c>Release</c> value of the registry, such as 533325.</param>
public sealed record DotNetFrameworkInstallation(Version Version, int Release)
{
    private const string SetupKey = @"SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full";

    // Minimum Release value of each version, from the .NET Framework documentation.
    private static readonly (int Release, Version Version)[] Versions =
    [
        (533320, new Version(4, 8, 1)),
        (528040, new Version(4, 8)),
        (461808, new Version(4, 7, 2)),
        (461308, new Version(4, 7, 1)),
        (460798, new Version(4, 7)),
        (394802, new Version(4, 6, 2)),
        (394254, new Version(4, 6, 1)),
        (393295, new Version(4, 6)),
        (379893, new Version(4, 5, 2)),
        (378675, new Version(4, 5, 1)),
        (378389, new Version(4, 5)),
    ];

    /// <summary>
    ///     Reads the .NET Framework installed on this machine.
    /// </summary>
    /// <returns>The installation, or null when .NET Framework 4.5 or later is not installed.</returns>
    public static DotNetFrameworkInstallation? ReadInstalled() => Read(RegistryReader.Instance);

    /// <summary>
    ///     Returns the version and release, such as <c>4.8.1 (release 533325)</c>.
    /// </summary>
    /// <returns>The version and the release value.</returns>
    public override string ToString() => $"{Version} (release {Release})";

    internal static DotNetFrameworkInstallation? Read(IRegistryReader registry) =>
        registry.GetLocalMachineValue(SetupKey, "Release", RegistryView.Registry32) is int release
            ? FromRelease(release)
            : null;

    internal static DotNetFrameworkInstallation? FromRelease(int release)
    {
        foreach (var (minimum, version) in Versions)
        {
            if (release >= minimum)
            {
                return new DotNetFrameworkInstallation(version, release);
            }
        }

        return null;
    }
}
