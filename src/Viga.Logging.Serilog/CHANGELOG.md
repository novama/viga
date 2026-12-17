# Changelog

All notable changes to this package are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the package uses
[Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Changed

- Focus the README on setup and quick start; move detailed usage into a linked package guide.

## [1.0.0] - 2026-12-06

This package targets .NET 10 only and moves into the Viga repository, with its own version tags. The settings move
to the new Viga.Logging package, which this one references.

### Added

- Redaction of sensitive data, on by default: `SensitiveDataEnricher`, `MaskingDestructuringPolicy` and
  `loggerConfiguration.RedactSensitiveData(settings)`, which applies both without the other settings. Values of
  properties with sensitive names (at any depth: inside logged objects and under dictionary keys), of properties marked
  with `[Sensitive]`, and email addresses, bearer tokens and card numbers in text are replaced with `***REDACTED***`.
  Objects without `[Sensitive]` properties, collections among them, are logged as Serilog logs them. Set
  `SensitiveData:Enabled` to `false` to keep the Novutils 1.x output, or `SensitiveData:EnablePatternRedactionInStrings` to
  `false` to keep email addresses.
- Log levels accept the Serilog and Microsoft names as well as the Novutils 1.x ones: `Information`, `Trace`, `Warn`,
  `Critical`.
- `builder.AddSerilogFromSettings()` on a host builder. It reads `LoggingSettings`, takes a blank `AppName` and
  `AppEnvironment` from the host, makes Serilog the only logging provider, and disposes the logger with the host, so the
  events still queued for Loki are sent. A key `LoggingSettings` does not have throws `FatalLoggingException`.

### Changed

- **Breaking:** the settings and `FatalLoggingException` are in the `Viga.Logging` namespace and package (see its
  changelog). The property names, and so the settings files, are unchanged.
- **Breaking:** an unknown `LogLevel` throws `FatalLoggingException` naming the setting; Novutils 1.x used INFO without saying
  so, so `"Information"` and `"Warn"` gave INFO and a typo went unnoticed. An unknown console `Theme` throws too; Novutils 1.x
  ignored it. An invalid `LogMsgFormat` throws `FatalLoggingException` naming the setting instead of the
  `ArgumentException` of Serilog.Expressions. Only enabled loggers are checked.
- `AppEnvironment` accepts any name. Novutils 1.x threw `ArgumentException` for any name other than Production, Staging,
  Development, Testing, QA and UAT, even with Loki off; those are still shortened for the Loki label, and other names
  are used in lowercase.
- The minimum level of the logger is the lowest level of the enabled loggers, or Information when none is. Novutils 1.x fixed it
  at Debug, so a logger set to `VERBOSE` never received a verbose event.
- An empty `FileLogger.LogFolder` is the working directory, as the Novutils 1.x documentation said; Novutils 1.x threw
  `FatalLoggingException`. `LogFileMaxBytes` of zero or less means a single file without a size limit, and
  `LogFileBackupCount` of zero or less keeps every file.
- The Loki logger uses Serilog.Sinks.Grafana.Loki 9, which adds a `level` label to every stream; the body of each event
  is still Serilog's JSON. An invalid `LokiBaseUrl` throws `FatalLoggingException` naming the setting, and only http and
  https URLs are accepted.
- The messages of `FatalLoggingException` name the setting, such as `LoggingSettings.AppName is required.`
- Each setting is checked before the configuration changes, so a failure leaves it as it was.

### Removed

- The dependency on Serilog.Settings.Configuration, which this package did not use. Add it to your project if you call
  `ReadFrom.Configuration`.

### Migrating

| Novutils 1.x | Viga |
| --- | --- |
| `using Viga.Logging.Serilog.Configuration;` | `using Viga.Logging;` |
| `LoggerConfigurator.SetupLogging(settings)` and a call to `AddSerilog` in a host | `builder.AddSerilogFromSettings()` |
