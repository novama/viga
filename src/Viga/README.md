# Viga

[![NuGet](https://img.shields.io/nuget/v/Viga?logo=nuget&label=NuGet)](https://www.nuget.org/packages/Viga)
![.NET 10](https://img.shields.io/badge/.NET-10-512BD4?logo=dotnet)
![Platforms Windows | Linux | macOS](https://img.shields.io/badge/Platforms-Windows%20%7C%20Linux%20%7C%20macOS-0078D4)
![Dependencies none](https://img.shields.io/badge/Dependencies-none-2E7D32)

Core building blocks for .NET applications: an `OperationResult` type for expected failures,
focused extensions and common primitives. No external dependencies.

## Install

```shell
dotnet add package Viga
```

## Namespaces

| Namespace | Contents |
| --- | --- |
| `Viga` | `OperationResult`, `OperationResult<T>`, `OperationError`; `AppInfo` |
| `Viga.Collections` | Dictionary, list, array and sequence extensions |
| `Viga.Comparisons` | Value bounds for any comparable type (`NotLessThan`, `NotGreaterThan`, `NotZero`...) |
| `Viga.Diagnostics` | Exception extensions; running programs and checking processes (`Process.RunAsync`) |
| `Viga.Interop` | Reading fixed-layout structures from a `BinaryReader` |
| `Viga.Reflection` | Assembly metadata and embedded resources; member, type and enum extensions |
| `Viga.Reflection.Objects` | Late-bound extensions on any object (`IsPropertyEqualTo`, `GetEnumValueOrDefault`) |
| `Viga.Security` | Cryptographically secure random numbers, codes and strings |
| `Viga.Text` | String, char and boolean extensions; file encoding detection; encoding names |
| `Viga.Time` | Date extensions, testable "today" members on `TimeProvider`, date and time formats |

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

## Examples

Dates: ranges that know whether their end is included, and "today" from an injectable clock.

```csharp
using Viga.Time;

var day = invoice.IssuedAt.GetDateRange(0, 0, DateRangeEnd.Exclusive); // [00:00, next 00:00)
var paidSameDay = day.Contains(invoice.PaidAt);
var lastFriday = timeProvider.LastDayOfWeekInTheCurrentMonth(DayOfWeek.Friday);
```

Processes: run a program, capture its output, cancel safely.

```csharp
using System.Diagnostics;
using Viga.Diagnostics;

var result = await Process.RunAsync("git", ["rev-parse", "HEAD"], cancellationToken);
var commit = result.Succeeded ? result.StandardOutput.Trim() : null;
```

Application and assembly metadata, and secure random codes.

```csharp
using Viga;
using Viga.Reflection;
using Viga.Security;

var app = AppInfo.FromEntryAssembly();
Console.WriteLine($"{app.ProductName} {app.SemanticVersion} on .NET {app.DotNetVersion}");

var company = typeof(Program).Assembly.Company;
var code = RandomGenerator.GetNumericCode(0, 999_999, "D6"); // "004821"
```

## Migrating from Novutils 1.x

`CHANGELOG.md`, included in the package next to this README, is the migration guide: namespace moves, renamed members (with the
reason), members replaced by .NET APIs (with the replacement) and behavior changes. Most changes
fail at compile time; the few that could change results silently were turned into required
arguments, so the compiler asks for a decision (for example `DateRangeEnd` and `Base64Encode`'s
`Encoding`).

## Compatibility

Targets `net10.0`. Novutils 1.x remains available for .NET Framework 4.8 and .NET 8 consumers.
