# Viga.Logging.Serilog

[![NuGet](https://img.shields.io/nuget/v/Viga.Logging.Serilog?logo=nuget&label=NuGet)](https://www.nuget.org/packages/Viga.Logging.Serilog)
![.NET 10](https://img.shields.io/badge/.NET-10-512BD4?logo=dotnet)
![Serilog 4](https://img.shields.io/badge/Serilog-4-C61A1A)
![Sinks Console | File | Grafana Loki](https://img.shields.io/badge/Sinks-Console%20%7C%20File%20%7C%20Grafana%20Loki-F46800?logo=grafana)

Configure Serilog console, rolling-file and Grafana Loki sinks from Viga.Logging settings,
with sensitive-data redaction.

## Requirements

.NET 10.

## Installation

```shell
dotnet add package Viga.Logging.Serilog
```

## Quick start

In a .NET console application, also install the host package:

```shell
dotnet add package Microsoft.Extensions.Hosting
```

Create `appsettings.json` in the working directory:

```json
{
  "LoggingSettings": {
    "ConsoleLogger": { "LogEnabled": true, "LogLevel": "Information" }
  }
}
```

```csharp
using Microsoft.Extensions.Hosting;
using Viga.Logging.Serilog;

var builder = Host.CreateApplicationBuilder(args);
builder.AddSerilogFromSettings();

using var host = builder.Build();
await host.RunAsync();
```

Press Ctrl+C to stop the host and flush queued events.

## Configuration and limits

The `LoggingSettings` section is required. Invalid or unknown settings throw `FatalLoggingException`.
Blank application/environment names use the host values.

Registration replaces the host's other logging providers. Sink levels control filtering;
the standard `Logging` configuration section does not filter Serilog events.

Redaction is enabled by default. Register other enrichers before redaction: properties added
after it are not redacted. Exception text is not redacted; never put secrets in exception messages.
Store Loki credentials in environment variables or a secret store.

## Documentation

- [Usage guide](https://github.com/novama/viga/blob/main/docs/packages/serilog.md)
- [Changes and migration](https://github.com/novama/viga/blob/main/src/Viga.Logging.Serilog/CHANGELOG.md)

## Support and license

Report bugs or ask questions through [GitHub issues](https://github.com/novama/viga/issues).
For security reports, follow the [security policy](https://github.com/novama/viga/blob/main/SECURITY.md).
Licensed under [MIT](https://github.com/novama/viga/blob/main/LICENSE).
