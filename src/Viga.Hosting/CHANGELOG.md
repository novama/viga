# Changelog

All notable changes to this package are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the package uses
[Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Changed

- Focus the README on setup and quick start; move detailed usage into a linked package guide.

## [1.0.0] - 2026-12-06

This package targets .NET 10 only. This package replaces Novutils.Extensions.Hosting 1.x.

### Added

- `EnvironmentKind`, `EnvironmentKind.FromName(name)` and `hostEnvironment.Kind`, which replace the `IsRunning...`
  properties of `HostEnvironmentUtils`.
- `AddLifetimeLogging()`, which logs the product name, version, .NET version and operating system as structured
  properties when the host starts and stops.

### Changed

- The environment comes from the host (`IHostEnvironment.EnvironmentName`). Novutils 1.x read `ASPNETCORE_ENVIRONMENT` once,
  when the class was first used, so it missed `DOTNET_ENVIRONMENT`, which the generic host uses, and any name set in
  code.
- Names are compared ignoring surrounding white space as well as case. The Novutils 1.x rules are kept, including that a name
  that starts with `QA` is a testing environment.

### Removed

| Novutils 1.x | Use instead |
| --- | --- |
| `HostEnvironmentUtils.RuntimeEnvironment`, `IsRuntimeEnvironmentAvailable` | `hostEnvironment.EnvironmentName` |
| `HostEnvironmentUtils.HostName`, `IsHostNameAvailable` (the `HOSTNAME` variable) | `Environment.MachineName`, which containers set to the same name |
| `NotAvailableHostname`, `NotAvailableEnvironmentName` | Not needed: the host always has an environment name (`Production` by default) |
| `EnvironmentNameDefaults` | `EnvironmentKind`, or your own constants for the names your team uses |
| `EnvironmentVariableDefaults` | `"ASPNETCORE_ENVIRONMENT"`; the host reads it, and `DOTNET_ENVIRONMENT` |
| `ConfigurationDefaults.AppSettingsJson`, `EnvironmentalAppSettingsJson` | The host loads `appsettings.json` and `appsettings.{Environment}.json` |

### Migrating

| Novutils 1.x | Viga |
| --- | --- |
| `Novutils.Extensions.Hosting` package and namespace | `Viga.Hosting` |
| `HostEnvironmentUtils.IsRunningDevelopment` | `hostEnvironment.Kind == EnvironmentKind.Development` |
| `IsRunningQA` | `hostEnvironment.Kind == EnvironmentKind.Testing` |
| `IsRunningStaging` | `hostEnvironment.Kind == EnvironmentKind.Staging` |
| `IsRunningUAT` | `hostEnvironment.Kind == EnvironmentKind.Acceptance` |
| `IsRunningProduction` | `hostEnvironment.Kind == EnvironmentKind.Production` |
