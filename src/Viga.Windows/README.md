# Viga.Windows

[![NuGet](https://img.shields.io/nuget/v/Viga.Windows?logo=nuget&label=NuGet)](https://www.nuget.org/packages/Viga.Windows)
![.NET 10](https://img.shields.io/badge/.NET-10-512BD4?logo=dotnet)
![Platform Windows only](https://img.shields.io/badge/Platform-Windows%20only-0078D4)

Windows hardware, operating-system, installed .NET Framework and current-account information
without a UI dependency.

## Requirements

.NET 10 on Windows. Use platform guards when compiling a cross-platform application.

## Installation

```shell
dotnet add package Viga.Windows
```

## Quick start

Check the platform before calling Windows-only APIs:

```csharp
using Viga.Windows;

if (OperatingSystem.IsWindows())
{
    Console.WriteLine(WindowsRelease.ReadCurrent());
}
```

## Platform and security

The package targets `net10.0` and marks its APIs with `[SupportedOSPlatform("windows")]`.
Calls on other operating systems throw `PlatformNotSupportedException`; unguarded calls from
cross-platform code produce CA1416 diagnostics.

Hardware fingerprints use WMI identifiers and can change with hardware. A fingerprint is not a
secret or proof of identity. Cache it where appropriate and sign any license binding on a trusted server.
Domain-account queries can fail when the domain controller is unreachable.

See the guide for component selection, registry information and account-query behavior.

## Documentation

- [Usage guide](https://github.com/novama/viga/blob/main/docs/packages/windows.md)
- [Changes and migration](https://github.com/novama/viga/blob/main/src/Viga.Windows/CHANGELOG.md)

## Support and license

Report bugs or ask questions through [GitHub issues](https://github.com/novama/viga/issues).
For security reports, follow the [security policy](https://github.com/novama/viga/blob/main/SECURITY.md).
Licensed under [MIT](https://github.com/novama/viga/blob/main/LICENSE).
