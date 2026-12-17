# Host environments and lifetime logging

Detailed usage for [Viga.Hosting](../../src/Viga.Hosting/README.md).

## Environment kinds

```csharp
if (builder.Environment.Kind is EnvironmentKind.Production or EnvironmentKind.Acceptance)
{
    Console.WriteLine("Production-like environment");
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
