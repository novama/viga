# Viga

[![NuGet](https://img.shields.io/nuget/v/Viga?logo=nuget&label=NuGet)](https://www.nuget.org/packages/Viga)
![.NET 10](https://img.shields.io/badge/.NET-10-512BD4?logo=dotnet)
![Platforms Windows | Linux | macOS](https://img.shields.io/badge/Platforms-Windows%20%7C%20Linux%20%7C%20macOS-0078D4)
![Dependencies none](https://img.shields.io/badge/Dependencies-none-2E7D32)

Core building blocks for .NET applications: results for expected failures, focused extensions
and common primitives. No external dependencies.

## Requirements

.NET 10.

## Installation

```shell
dotnet add package Viga
```

## Quick start

```csharp
using System.Globalization;
using Viga;

OperationResult<int> ParsePort(string text) =>
    int.TryParse(text, CultureInfo.InvariantCulture, out var port) && port is > 0 and < 65536
        ? OperationResult.Success(port)
        : OperationResult.Failure<int>(new OperationError("port.invalid", $"'{text}' is not a valid TCP port."));

var message = ParsePort("8080").Match(
    port => $"Listening on {port}",
    errors => string.Join("; ", errors.Select(e => e.Message)));
```

## Usage

Use `OperationResult` for expected failures and inspect its value or errors explicitly.
The package also includes collection, text, reflection, process, security and date/time utilities;
see the usage guide for the namespace map and additional examples.

## Documentation

- [Usage guide](https://github.com/novama/viga/blob/main/docs/packages/core.md)
- [Changes and migration](https://github.com/novama/viga/blob/main/src/Viga/CHANGELOG.md)

## Support and license

Report bugs or ask questions through [GitHub issues](https://github.com/novama/viga/issues).
For security reports, follow the [security policy](https://github.com/novama/viga/blob/main/SECURITY.md).
Licensed under [MIT](https://github.com/novama/viga/blob/main/LICENSE).
