# Core utilities

Detailed usage for [Viga](../../src/Viga/README.md).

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
