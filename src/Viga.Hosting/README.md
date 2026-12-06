# Viga.Hosting

[![NuGet](https://img.shields.io/nuget/v/Viga.Hosting?logo=nuget&label=NuGet)](https://www.nuget.org/packages/Viga.Hosting)
![.NET 10](https://img.shields.io/badge/.NET-10-512BD4?logo=dotnet)
![Microsoft.Extensions 10](https://img.shields.io/badge/Microsoft.Extensions-10-512BD4)

Helpers for the [.NET generic host](https://learn.microsoft.com/dotnet/core/extensions/generic-host): the kind of an
environment whatever name it has, and log entries with the application, version and runtime when the host starts and
stops.

## Install

```shell
dotnet add package Viga.Hosting
```

Everything is in the `Viga.Hosting` namespace.

## Environment kinds

```csharp
if (builder.Environment.Kind is EnvironmentKind.Production or EnvironmentKind.Acceptance)
{
    builder.Services.AddHsts(...);
}

var kind = EnvironmentKind.FromName("QA2"); // Testing
```

| Kind | Names (any case) |
| --- | --- |
| `Development` | `Development`, `Dev` |
| `Testing` | `Testing`, and names that start with `QA` |
| `Staging` | `Staging`, `Stg` |
| `Acceptance` | `UAT` |
| `Production` | `Production`, `Prod` |
| `Other` | any other name |

The host reads the name from `DOTNET_ENVIRONMENT` or `ASPNETCORE_ENVIRONMENT` (or the code that builds it);
`IsProduction()` and its siblings in Microsoft.Extensions.Hosting match only the full names.

## Lifetime log entries

```csharp
builder.Services.AddLifetimeLogging();
```

```text
Billing 2.3.1 starting on .NET 10.0.1, Ubuntu 24.04.1 LTS
Billing 2.3.1 stopping
```

The product name and version come from the `AppInfo` registered in the services, or from the entry assembly. They are
structured properties (`ProductName`, `Version`, `DotNetVersion`, `OperatingSystem`), so a log store can filter by
version.

To configure Serilog from `LoggingSettings` in a host, see `AddSerilogFromSettings` in
[Viga.Logging.Serilog](https://www.nuget.org/packages/Viga.Logging.Serilog).
