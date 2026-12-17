# Changelog

All notable changes to this package are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the package uses
[Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Changed

- Focus the README on setup and quick start; move detailed usage into a linked package guide.

## [1.0.0] - 2026-12-06

This package targets .NET 10 only. This package replaces the non-UI part of Novutils.Sys.Win 1.x: the hardware
identifier, the Windows release, the .NET Framework version and the current user. It targets `net10.0` with
`[SupportedOSPlatform("windows")]` instead of `net*-windows`, so it needs no Windows desktop SDK.

### Added

- `HardwareFingerprint.Compute(scope)` and `Compute(scope, components)`, which replace
  `HardwareIdUtils.GetDataValueHashed`, and `HardwareFingerprint.ReadIdentifiers()`, which shows what a fingerprint is
  made of.
- `HardwareComponents`, which replaces the `cpuId`, `biosId`, `motherboardId`, `diskId`, `videoInfo` and `macId`
  parameters, and adds the SMBIOS system UUID.
- `HardwareInfo.Read()`: manufacturers, models, BIOS version, memory, disks and video controllers, without serial
  numbers. It replaces the `cpuInfo`, `biosInfo`, `motherboardInfo`, `diskInfo` and `videoInfo` values of
  `HardwareIdUtils.GetDataValue`.
- `WindowsRelease.ReadCurrent()` and `DotNetFrameworkInstallation.ReadInstalled()`, which return records instead of
  text.
- `WindowsUsers.ReadCurrent()`, `ReadCurrentGroups()` and `ReadCurrentFromDirectory()`.

### Changed

- The hardware fingerprint is a new value: SHA-256 of UTF-8 text, in uppercase hexadecimal. Novutils 1.x hashed with MD5 over
  ASCII, so names outside ASCII became `?`. Fingerprints computed with Novutils 1.x do not match Viga ones.
- The fingerprint no longer includes the application version, the computer name, the Windows release or the .NET
  Framework version: they change without the hardware changing. Put a version in the scope only if a new version should
  count as a new machine.
- Placeholder values (`To be filled by O.E.M.`, `Default string`, an all-zero UUID...) count as missing. Novutils 1.x hashed
  them, so machines with the same placeholders shared a fingerprint.
- Every disk and network adapter counts, sorted and compared ignoring case. Novutils 1.x took the first one WMI returned, so a
  change in that order changed the fingerprint.
- Disks are identified by serial number. Novutils 1.x used `Win32_DiskDrive.Signature`, which exists only on MBR disks and is
  empty on GPT ones.
- Network adapters are the physical ones (`Win32_NetworkAdapter.PhysicalAdapter`). Novutils 1.x took the first adapter with IP
  enabled (`Win32_NetworkAdapterConfiguration.IPEnabled`), which could be a virtual one, and changed when an adapter
  was disabled.
- Hardware data is read on each call. Novutils 1.x kept a cache shared by all threads and filled it without locking; keep the
  result yourself.
- Values WMI or the registry do not report are null. Novutils 1.x returned `"Unknown"`, an empty string or a sentence such as
  `"Version 4.5 or later is not detected."`.
- Errors are thrown, not hidden: Novutils 1.x returned an empty string on registry errors and wrote WMI errors to the console.
- The .NET Framework table goes up to 4.8.1. Novutils 1.x stopped at `"4.7.1 or later"`.
- The Windows release names Windows 11 as such, and uses `DisplayVersion` (`24H2`). Novutils 1.x showed `ProductName`, which is
  `Windows 10` on Windows 11, and `ReleaseId`, which stays at `2009` from Windows 10 20H2 on.
- Whether an account is local depends on its domain, and on its SID for the service accounts. Novutils 1.x
  `IsLocalUserAccount(sid)` took every SID that starts with `S-1-5-21` for a local account, domain accounts included.
- The user is found in the directory by SID. Novutils 1.x searched by user name, which another domain of the forest may also
  have, and built a WMI query from it without escaping.
- `ReadCurrentGroups` returns the groups of the token: local and domain groups, including nested ones. Novutils 1.x
  `GetUserAdGroups` returned the direct domain groups only, and an empty list for local accounts.
- Names come from the directory as they are. Novutils 1.x split a local account's full name at the first space into first and
  last names.

### Removed

| Novutils 1.x | Use instead |
| --- | --- |
| `HardwareIdUtils.GetDataValueString`, `GetDataValue` and the `HwKey...` constants | `HardwareFingerprint.ReadIdentifiers()` and `HardwareInfo.Read()` |
| `HardwareIdUtils.FlushHardwareDataCache` | Not needed: nothing is cached |
| The `computerName` option | `Environment.MachineName` |
| `WinUserInfo.MachineName` | `Environment.MachineName` |
| `LocalUserInfo.GetLocalUserFullName(username)` | `WindowsUsers.ReadCurrentFromDirectory().DisplayName` for the current account |
| Windows Forms controls, drawing helpers and the camera control | Not in this package |

### Migrating

| Novutils 1.x | Viga |
| --- | --- |
| `Novutils.Sys.Win` package and namespace | `Viga.Windows` (hardware in `Viga.Windows.Hardware`, accounts in `Viga.Windows.Accounts`) |
| `HardwareIdUtils.GetDataValueHashed(appName, appVersion)` | `HardwareFingerprint.Compute(appName)` |
| `GetDataValueHashed(..., diskId: true, macId: true)` | `HardwareFingerprint.Compute(appName, HardwareComponents.Default \| HardwareComponents.Disks \| HardwareComponents.NetworkAdapters)` |
| `WinEnvironmentUtils.GetWindowsReleaseId()` | `WindowsRelease.ReadCurrent().ToString()` |
| `WinEnvironmentUtils.GetNet45PlusFromRegistry()` | `DotNetFrameworkInstallation.ReadInstalled()?.Version` |
| `WinUserHelper.GetCurrentUserInfo()` `AccountId`, `UserName`, `Domain`, `IsLocalAccount` | `WindowsUsers.ReadCurrent()` `Sid`, `UserName`, `Domain`, `IsLocalAccount` |
| `GetCurrentUserInfo()` `FirstName`, `LastName`, `Email` | `WindowsUsers.ReadCurrentFromDirectory()` `GivenName`, `Surname`, `EmailAddress`; `DisplayName` for a local account |
| `WinUserHelper.IsLocalUserAccount()` | `WindowsUsers.ReadCurrent().IsLocalAccount` |
| `WinUserHelper.GetUserAdGroups()` | `WindowsUsers.ReadCurrentGroups()` |
