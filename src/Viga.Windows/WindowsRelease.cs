using System.Globalization;
using Microsoft.Win32;

namespace Viga.Windows;

/// <summary>
///     The Windows release the machine runs, as Windows Settings shows it: <c>Windows 11 Pro 24H2 (build 26100.2605)</c>.
/// </summary>
/// <remarks>
///     <para>
///         Read from the registry (<c>HKLM\SOFTWARE\Microsoft\Windows NT\CurrentVersion</c>). Windows 11 still reports
///         itself as Windows 10 in <c>ProductName</c>, so a build of 22000 or later is named Windows 11. The release
///         name comes from <c>DisplayVersion</c> (such as <c>24H2</c>), or <c>ReleaseId</c> on Windows 10 releases that
///         are older than 20H2.
///     </para>
///     <para>
///         <see cref="System.Runtime.InteropServices.RuntimeInformation.OSDescription" /> gives the version number only
///         (<c>Microsoft Windows 10.0.26100</c>).
///     </para>
/// </remarks>
/// <param name="ProductName">The product name, such as <c>Windows 11 Pro</c>.</param>
/// <param name="DisplayVersion">The release name, such as <c>24H2</c>; null when the registry has none.</param>
/// <param name="EditionId">The edition, such as <c>Professional</c>; null when the registry has none.</param>
/// <param name="Build">The build number, such as 26100.</param>
/// <param name="Revision">The update revision of the build, such as 2605; 0 when the registry has none.</param>
public sealed record WindowsRelease(string ProductName, string? DisplayVersion, string? EditionId, int Build, int Revision)
{
    private const string CurrentVersionKey = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion";
    private const int FirstWindows11Build = 22000;

    /// <summary>
    ///     Reads the Windows release of this machine.
    /// </summary>
    /// <returns>The release.</returns>
    public static WindowsRelease ReadCurrent() => Read(RegistryReader.Instance, Environment.OSVersion.Version.Build);

    /// <summary>
    ///     Returns the release as Windows Settings shows it, such as <c>Windows 11 Pro 24H2 (build 26100.2605)</c>.
    /// </summary>
    /// <returns>The product name, the release name when there is one, and the build.</returns>
    public override string ToString() =>
        DisplayVersion is null
            ? $"{ProductName} (build {Build}.{Revision})"
            : $"{ProductName} {DisplayVersion} (build {Build}.{Revision})";

    internal static WindowsRelease Read(IRegistryReader registry, int fallbackBuild)
    {
        string? Text(string name) =>
            Convert.ToString(registry.GetLocalMachineValue(CurrentVersionKey, name, RegistryView.Registry64),
                CultureInfo.InvariantCulture)?.Trim() is { Length: > 0 } text ? text : null;

        var build = int.TryParse(Text("CurrentBuildNumber"), NumberStyles.None, CultureInfo.InvariantCulture,
            out var number) ? number : fallbackBuild;
        var revision = registry.GetLocalMachineValue(CurrentVersionKey, "UBR", RegistryView.Registry64) is int ubr
            ? ubr
            : 0;
        var productName = Text("ProductName") ?? "Windows";
        if (build >= FirstWindows11Build && productName.StartsWith("Windows 10", StringComparison.Ordinal))
        {
            productName = string.Concat("Windows 11", productName.AsSpan("Windows 10".Length));
        }

        return new WindowsRelease(productName, Text("DisplayVersion") ?? Text("ReleaseId"), Text("EditionID"), build,
            revision);
    }
}
