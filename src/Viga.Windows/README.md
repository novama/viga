# Viga.Windows

[![NuGet](https://img.shields.io/nuget/v/Viga.Windows?logo=nuget&label=NuGet)](https://www.nuget.org/packages/Viga.Windows)
![.NET 10](https://img.shields.io/badge/.NET-10-512BD4?logo=dotnet)
![Platform Windows only](https://img.shields.io/badge/Platform-Windows%20only-0078D4)

Windows information without UI: a hardware fingerprint and a hardware description read with WMI, the Windows release
and the installed .NET Framework read from the registry, and the account the process runs as with its groups.

## Install

```shell
dotnet add package Viga.Windows
```

The package targets `net10.0` and is marked `[SupportedOSPlatform("windows")]`: an application that also runs on Linux
or macOS gets a CA1416 warning until it checks `OperatingSystem.IsWindows()` before each call. Off Windows the calls
throw `PlatformNotSupportedException`.

## Hardware fingerprint

A stable identifier of the machine, for example to bind a license to it.

```csharp
using Viga.Windows.Hardware;

var fingerprint = HardwareFingerprint.Compute("Billing");   // 64 hexadecimal digits
var strict = HardwareFingerprint.Compute("Billing", HardwareComponents.All);
```

The fingerprint is the SHA-256 hash of the scope and the identifiers of the chosen components:

| Component | Source (WMI) | Changes when |
| --- | --- | --- |
| `Processor` | `Win32_Processor.ProcessorId` | the processor model changes; it is the same on machines with the same model |
| `Bios` | `Win32_BIOS.SerialNumber` | the motherboard is replaced |
| `BaseBoard` | `Win32_BaseBoard.SerialNumber` | the motherboard is replaced |
| `SystemUuid` | `Win32_ComputerSystemProduct.UUID` | the motherboard is replaced, or a virtual machine gets a new UUID |
| `Disks` | `Win32_DiskDrive.SerialNumber` (fixed disks) | a disk is added or replaced |
| `VideoControllers` | `Win32_VideoController.PNPDeviceID` | a graphics card is added or replaced |
| `NetworkAdapters` | `Win32_NetworkAdapter.MACAddress` (physical adapters) | an adapter or a dock comes or goes |

`HardwareComponents.Default` is the processor, BIOS, motherboard and system UUID.

- The scope (usually the application name) makes the fingerprints of different applications unrelated. Put a version
  in it only if a new version should count as a new machine.
- Identifiers are trimmed and compared ignoring case and order. Placeholders that manufacturers leave in place
  (`To be filled by O.E.M.`, `Default string`, an all-zero UUID...) count as missing, so they do not make different
  machines look alike.
- A missing identifier does not stop the computation; `InvalidOperationException` is thrown only when every chosen
  component is missing.
- `HardwareFingerprint.ReadIdentifiers()` shows what a fingerprint is made of, for support.
- Reading WMI takes from tens to hundreds of milliseconds: compute the fingerprint once.

A fingerprint is not a secret and proves nothing: whoever runs code on the machine can read the same values or report
others. Sign what you bind to it on a server you control.

## Hardware description

For diagnostics: models, manufacturers, versions and memory, without serial numbers.

```csharp
var hardware = HardwareInfo.Read();
logger.LogInformation("Running on {Model} with {Processors} and {Memory} bytes",
    hardware.SystemModel, hardware.Processors, hardware.TotalPhysicalMemoryBytes);
```

## Windows release and .NET Framework

```csharp
using Viga.Windows;

WindowsRelease.ReadCurrent().ToString();                 // Windows 11 Pro 24H2 (build 26100.2605)
DotNetFrameworkInstallation.ReadInstalled()?.ToString(); // 4.8.1 (release 533325), or null
```

- `WindowsRelease` names builds from 22000 on Windows 11, which the registry still calls Windows 10, and takes the
  release name from `DisplayVersion` (`24H2`), or `ReleaseId` on older Windows 10. `RuntimeInformation.OSDescription`
  gives only the version number.
- `DotNetFrameworkInstallation` reads the `Release` value Microsoft documents for .NET Framework 4.5 to 4.8.1.
  `RuntimeInformation.FrameworkDescription` gives the runtime of the current application, not what is installed.

## Current account

```csharp
using Viga.Windows.Accounts;

var user = WindowsUsers.ReadCurrent();                 // Sid, UserName, Domain, IsLocalAccount
var groups = WindowsUsers.ReadCurrentGroups();         // BUILTIN\Users, CONTOSO\Sales...
var details = WindowsUsers.ReadCurrentFromDirectory(); // DisplayName, GivenName, Surname, EmailAddress
```

- `ReadCurrent` and `ReadCurrentGroups` read the process token. Naming domain groups asks a domain controller; groups it
  cannot name are left out.
- `ReadCurrentFromDirectory` asks the domain for a domain account and the machine for a local one. It throws
  `PrincipalServerDownException` when the domain controller cannot be reached.
- `IsLocalAccount` is true for accounts of the machine and for LocalSystem, LocalService and NetworkService.

To authorize users in ASP.NET Core, use Windows authentication and `User.IsInRole` rather than these lists.
