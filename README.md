# Viga

[![CI](https://github.com/novama/viga/actions/workflows/ci.yml/badge.svg)](https://github.com/novama/viga/actions/workflows/ci.yml)
![.NET 10](https://img.shields.io/badge/.NET-10-512BD4?logo=dotnet)
![Platforms Windows | Linux | macOS](https://img.shields.io/badge/Platforms-Windows%20%7C%20Linux%20%7C%20macOS-0078D4)

Focused .NET building blocks for results, files, configuration, hosting, logging, camera capture and
Windows system information. Each NuGet package is versioned independently; install only what you need.

## Packages

| Package | What it gives you | NuGet |
| --- | --- | --- |
| [`Viga`](src/Viga/README.md) | `OperationResult`/`OperationError` for expected failures, extensions, common primitives | [![Viga](https://img.shields.io/nuget/v/Viga?label=)](https://www.nuget.org/packages/Viga) |
| [`Viga.IO`](src/Viga.IO/README.md) | Checksums (Adler-32, CRC-16, XOR), portable file names and paths, file availability, `FileWatcher`, `FileClaim`, `AtomicFile` | [![Viga.IO](https://img.shields.io/nuget/v/Viga.IO?label=)](https://www.nuget.org/packages/Viga.IO) |
| [`Viga.Configuration`](src/Viga.Configuration/README.md) | `${VAR}` substitution in any source, key/value (`.env` style) files, settings bound and validated at startup | [![Viga.Configuration](https://img.shields.io/nuget/v/Viga.Configuration?label=)](https://www.nuget.org/packages/Viga.Configuration) |
| [`Viga.Hosting`](src/Viga.Hosting/README.md) | Environment kinds from their names, lifetime log entries with version and runtime | [![Viga.Hosting](https://img.shields.io/nuget/v/Viga.Hosting?label=)](https://www.nuget.org/packages/Viga.Hosting) |
| [`Viga.Logging`](src/Viga.Logging/README.md) | Logging settings and redaction of sensitive data, independent of the logging library | [![Viga.Logging](https://img.shields.io/nuget/v/Viga.Logging?label=)](https://www.nuget.org/packages/Viga.Logging) |
| [`Viga.Logging.Serilog`](src/Viga.Logging.Serilog/README.md) | Serilog console, rolling file and Grafana Loki loggers from those settings, with redaction | [![Viga.Logging.Serilog](https://img.shields.io/nuget/v/Viga.Logging.Serilog?label=)](https://www.nuget.org/packages/Viga.Logging.Serilog) |
| [`Viga.Camera`](src/Viga.Camera/README.md) | Camera capture without UI on Windows, Linux and macOS: device list, frames, pictures, recording, disconnection | [![Viga.Camera](https://img.shields.io/nuget/v/Viga.Camera?label=)](https://www.nuget.org/packages/Viga.Camera) |
| [`Viga.Windows`](src/Viga.Windows/README.md) | Hardware fingerprint and description, Windows release, installed .NET Framework, current account and groups (Windows only, no UI) | [![Viga.Windows](https://img.shields.io/nuget/v/Viga.Windows?label=)](https://www.nuget.org/packages/Viga.Windows) |

## Getting started

Use a .NET 10 application and install the package that fits your task:

```shell
dotnet add package Viga
```

Each package README provides a quick start and its requirements. `Viga.Windows` is Windows-only;
`Viga.Camera` also needs a matching OpenCvSharp native runtime.

## Documentation

- [Package usage guides](docs/packages.md)
- [Migrating from Novutils 1.x](docs/migration.md)
- [Building and contributing](docs/development.md)
- [Release process](docs/releasing.md)
- [Platform behavior](docs/platform-notes.md)

## Support and contributions

Bug reports and questions are welcome through [GitHub issues](https://github.com/novama/viga/issues),
on a best-effort basis. External pull requests are not accepted for now.
For security reports, follow [SECURITY.md](SECURITY.md).

## License

[MIT](LICENSE).
