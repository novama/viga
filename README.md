# Viga

![.NET 10](https://img.shields.io/badge/.NET-10-512BD4?logo=dotnet)
![C# 14](https://img.shields.io/badge/C%23-14-239120)
![Platforms Windows | Linux | macOS](https://img.shields.io/badge/Platforms-Windows%20%7C%20Linux%20%7C%20macOS-0078D4)
[![CI/CD GitHub Actions](https://img.shields.io/badge/CI%2FCD-GitHub%20Actions-2088FF?logo=githubactions)](https://github.com/novama/viga/actions)

A *viga* is the beam that carries the load of a building. Viga is a set of focused,
dependency-light building blocks that carry the common load of .NET applications: results for
expected failures, file watching and claiming, configuration, hosting, logging, camera capture and
Windows system information. Each package is versioned and released on its own; install only what
you need.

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

## Coming from Novutils 1.x

Viga is the successor of the Novutils 1.x packages, rewritten for .NET 10 under a new name
([ADR 0001](docs/adr/0001-foundations-of-viga.md)). Each package CHANGELOG maps every Novutils 1.x
member to its replacement.

- The Windows Forms controls (including the camera control) and drawing helpers of
  `Novutils.Sys.Win` 1.x have no Viga equivalent yet.
- `Novutils.Units` does not continue. Use [UnitsNet](https://www.nuget.org/packages/UnitsNet) for
  quantities such as mass, volume and information size, and
  [Humanizer](https://www.nuget.org/packages/Humanizer.Core) to show sizes and metric prefixes as
  text (`ByteSize`, `ToMetric()`).
- Novutils 1.x stays available on nuget.org for .NET Framework 4.8 and .NET 8 consumers, without
  new releases.

## Building

```shell
dotnet build -c Release
dotnet test -c Release
dotnet pack -c Release -o artifacts
```

Requires the .NET SDK pinned in `global.json`.

## Releasing

Each package has its own version and is released on its own by pushing its tag; the release
workflow builds, tests and publishes only that package to nuget.org.

1. In a pull request, move the package's `Unreleased` CHANGELOG section to
   `## [x.y.z] - YYYY-MM-DD` and its `PublicAPI.Unshipped.txt` entries to `PublicAPI.Shipped.txt`.
2. After the merge, create the annotated tag `<PackageId>/vx.y.z` on the merge commit and push it.
3. A package that depends on another Viga package depends on the version that package has on the
   same commit, and only a tagged commit gives a release version (any other commit gives a
   prerelease). So release the dependency on the same commit, and push its tag first:
   - `Viga` before `Viga.Hosting`;
   - `Viga.Logging` before `Viga.Logging.Serilog`.

   `Viga.IO`, `Viga.Configuration`, `Viga.Camera` and `Viga.Windows` depend on no other Viga
   package and can be released in any order.
4. Push at most three tags at a time, ideally one per push: GitHub creates no events, and so
   starts no release, for a push of more than three tags. A tag pushed that way can be deleted
   from GitHub and pushed again while it has no release yet.

## Support and contributions

Viga is maintained by one person. Bug reports and questions are welcome as GitHub issues and are
answered on a best-effort basis. Pull requests from outside the project are not accepted for now.
To report a security problem, see [SECURITY.md](SECURITY.md).

Conventions, layout and release process: see [AGENTS.md](AGENTS.md) and [docs](docs/). What each
operating system really does, as measured while building Viga, is in
[docs/platform-notes.md](docs/platform-notes.md).

## License

MIT. See [LICENSE](LICENSE).
