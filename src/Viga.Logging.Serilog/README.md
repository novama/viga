# Viga.Logging.Serilog

[![NuGet](https://img.shields.io/nuget/v/Viga.Logging.Serilog?logo=nuget&label=NuGet)](https://www.nuget.org/packages/Viga.Logging.Serilog)
![.NET 10](https://img.shields.io/badge/.NET-10-512BD4?logo=dotnet)
![Serilog 4](https://img.shields.io/badge/Serilog-4-C61A1A)
![Sinks Console | File | Grafana Loki](https://img.shields.io/badge/Sinks-Console%20%7C%20File%20%7C%20Grafana%20Loki-F46800?logo=grafana)

Configures Serilog from [Viga.Logging](https://www.nuget.org/packages/Viga.Logging) settings: a console, a
rolling file and a Grafana Loki logger, each with its own level and format, with sensitive data redacted before any of
them sees it.

## Install

```shell
dotnet add package Viga.Logging.Serilog
```

## Quick start

In an application that uses the .NET generic host:

```csharp
using Viga.Logging.Serilog;

var builder = Host.CreateApplicationBuilder(args);
builder.AddSerilogFromSettings(); // the "LoggingSettings" section
```

`AddSerilogFromSettings` reads the settings, takes the application and environment names of the host when
`AppName` or `AppEnvironment` is blank, and makes Serilog the only logging provider. Serilog receives every level and
the levels in the settings decide; a `Logging` section in `appsettings.json` does not filter it. The logger is disposed
with the host, which sends the events still queued for Loki. A missing section or a key that `LoggingSettings` does
not have throws `FatalLoggingException`.

Without the host:

```csharp
using Viga.Logging;
using Viga.Logging.Serilog;
using Serilog;

var settings = configuration.GetSection(LoggingSettings.DefaultSectionName).Get<LoggingSettings>()!;
Log.Logger = LoggerConfigurator.SetupLogging(settings).CreateLogger();
// ...
await Log.CloseAndFlushAsync(); // at exit, to send what is queued
```

The settings are described in the Viga.Logging README. `SetupLogging` checks every one before it changes the
configuration and throws `FatalLoggingException` naming the one that is missing or not valid: a misspelled level, theme,
folder, message format or Loki URL stops the application at start, instead of logging less than expected.

- The logger's minimum level is the lowest of the enabled loggers, so a `VERBOSE` logger receives verbose events; each
  logger then applies its own level.
- The file logger starts a new file at `LogFileMaxBytes` and keeps `LogFileBackupCount` files; zero or less means no
  limit. An empty `LogFolder` is the working directory, and an empty `LogFileName` is the application name with `.log`.
- The Loki logger sends JSON events with the labels `host`, `application`, `environment` (Production as `prod`,
  Staging as `stg`, Development as `dev`, Testing as `qa`, any other name in lowercase), `level` and, when set,
  `service`; with `LokiUsername`, basic authentication; with `LokiTenant`, the `X-Scope-OrgID` header.

## Sensitive data

`SetupLogging` adds redaction when `SensitiveData.Enabled` is set, which is the default. To redact without the other
settings:

```csharp
var logger = new LoggerConfiguration()
    .RedactSensitiveData(new SensitiveDataSettings())
    .WriteTo.Console()
    .CreateLogger();
```

`SensitiveDataEnricher` redacts properties by name at any depth and patterns in text; `MaskingDestructuringPolicy`
replaces properties marked with `[Sensitive]` when an object is logged with `{@Name}`. Properties added by enrichers
registered after redaction are not redacted: register those first.
