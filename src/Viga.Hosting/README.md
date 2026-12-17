# Viga.Hosting

[![NuGet](https://img.shields.io/nuget/v/Viga.Hosting?logo=nuget&label=NuGet)](https://www.nuget.org/packages/Viga.Hosting)
![.NET 10](https://img.shields.io/badge/.NET-10-512BD4?logo=dotnet)
![Microsoft.Extensions 10](https://img.shields.io/badge/Microsoft.Extensions-10-512BD4)

Environment classification and structured application/version/runtime messages for the .NET generic host.

## Requirements

.NET 10.

## Installation

```shell
dotnet add package Viga.Hosting
```

## Quick start

In a console application, also install the host package:

```shell
dotnet add package Microsoft.Extensions.Hosting
```

```csharp
using Microsoft.Extensions.Hosting;
using Viga.Hosting;

var builder = Host.CreateApplicationBuilder(args);
builder.Services.AddLifetimeLogging();

using var host = builder.Build();
await host.RunAsync();
```

Press Ctrl+C to stop the host.

## Usage

`AddLifetimeLogging` uses the registered `AppInfo` or the entry assembly and writes structured
`ProductName`, `Version`, `DotNetVersion` and `OperatingSystem` properties.
The application configures its logging providers and filters.

`EnvironmentKind.FromName` and `builder.Environment.Kind` classify names such as `Dev`, `QA2`,
`Stg`, `UAT` and `Prod`. See the guide for the complete mapping.

## Documentation

- [Usage guide](https://github.com/novama/viga/blob/main/docs/packages/hosting.md)
- [Changes and migration](https://github.com/novama/viga/blob/main/src/Viga.Hosting/CHANGELOG.md)

## Support and license

Report bugs or ask questions through [GitHub issues](https://github.com/novama/viga/issues).
For security reports, follow the [security policy](https://github.com/novama/viga/blob/main/SECURITY.md).
Licensed under [MIT](https://github.com/novama/viga/blob/main/LICENSE).
