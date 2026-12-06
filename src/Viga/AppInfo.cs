using System.Diagnostics;
using System.Reflection;
using Viga.Reflection;

namespace Viga;

/// <summary>
///     Information about the running application, read from its main assembly: name, versions, product
///     metadata, base path and runtime.
/// </summary>
/// <remarks>
///     <para>
///         Create one at startup with <see cref="FromEntryAssembly" /> (or from a specific assembly) and share
///         it, for example by registering it in dependency injection as a singleton. There is no global
///         instance, so tests can build their own.
///     </para>
///     <para>Instances are immutable and thread-safe.</para>
/// </remarks>
public sealed class AppInfo
{
    private readonly Lazy<string> _processName = new(ReadProcessName);

    /// <summary>
    ///     Creates the information for the application whose main assembly is <paramref name="assembly" />.
    /// </summary>
    /// <param name="assembly">The application's main assembly.</param>
    /// <exception cref="ArgumentNullException"><paramref name="assembly" /> is null.</exception>
    public AppInfo(Assembly assembly)
    {
        ArgumentNullException.ThrowIfNull(assembly);

        Assembly = assembly;
        var name = assembly.GetName();
        AssemblyName = name.Name ?? string.Empty;
        Version = name.Version ?? new Version(0, 0, 0, 0);
        SemanticVersion = assembly.SemanticVersion;
        ProductName = assembly.Product;
        Company = assembly.Company;
        Description = assembly.Description;
        Copyright = assembly.Copyright;
        BasePath = Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory);
        DotNetVersion = Environment.Version.ToString();
    }

    /// <summary>
    ///     Gets the application's main assembly.
    /// </summary>
    public Assembly Assembly { get; }

    /// <summary>
    ///     Gets the simple name of the main assembly, such as <c>Billing.Service</c>.
    /// </summary>
    public string AssemblyName { get; }

    /// <summary>
    ///     Gets the assembly version (four parts).
    /// </summary>
    public Version Version { get; }

    /// <summary>
    ///     Gets the assembly version as text, such as <c>1.2.0.0</c>.
    /// </summary>
    public string VersionString => Version.ToString();

    /// <summary>
    ///     Gets the version to show to people, such as <c>1.2.0-beta.1</c>: the informational version without
    ///     its build metadata, or the first three parts of <see cref="Version" />.
    /// </summary>
    public string SemanticVersion { get; }

    /// <summary>
    ///     Gets the product name (<see cref="AssemblyProductAttribute" />).
    /// </summary>
    public string ProductName { get; }

    /// <summary>
    ///     Gets the company (<see cref="AssemblyCompanyAttribute" />).
    /// </summary>
    public string Company { get; }

    /// <summary>
    ///     Gets the description (<see cref="AssemblyDescriptionAttribute" />).
    /// </summary>
    public string Description { get; }

    /// <summary>
    ///     Gets the copyright notice (<see cref="AssemblyCopyrightAttribute" />).
    /// </summary>
    public string Copyright { get; }

    /// <summary>
    ///     Gets the directory the application was started from (<see cref="AppContext.BaseDirectory" />),
    ///     without a trailing separator. Works for single-file applications too.
    /// </summary>
    public string BasePath { get; }

    /// <summary>
    ///     Gets the name of the current process, such as <c>Billing.Service</c> or <c>dotnet</c>.
    /// </summary>
    public string ProcessName => _processName.Value;

    /// <summary>
    ///     Gets the version of the .NET runtime the application runs on, such as <c>10.0.1</c>.
    /// </summary>
    public string DotNetVersion { get; }

    /// <summary>
    ///     Creates the information for the application's entry assembly (the executable).
    /// </summary>
    /// <returns>The application information.</returns>
    /// <exception cref="InvalidOperationException">
    ///     There is no managed entry assembly (for example when .NET is hosted by native code).
    /// </exception>
    public static AppInfo FromEntryAssembly()
    {
        var entry = Assembly.GetEntryAssembly()
                    ?? throw new InvalidOperationException(
                        "There is no managed entry assembly; create AppInfo from a specific assembly instead.");
        return new AppInfo(entry);
    }

    /// <summary>
    ///     Gets the first <paramref name="parts" /> parts of the assembly version: 3 gives <c>1.2.0</c>.
    /// </summary>
    /// <param name="parts">The number of parts, from 1 to 4.</param>
    /// <returns>The shortened version.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="parts" /> is outside 1–4.</exception>
    public string GetVersion(int parts)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(parts, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(parts, 4);

        return Version.ToString(parts);
    }

    private static string ReadProcessName()
    {
        using var process = Process.GetCurrentProcess();
        return process.ProcessName;
    }
}
