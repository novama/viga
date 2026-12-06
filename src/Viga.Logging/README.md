# Viga.Logging

[![NuGet](https://img.shields.io/nuget/v/Viga.Logging?logo=nuget&label=NuGet)](https://www.nuget.org/packages/Viga.Logging)
![.NET 10](https://img.shields.io/badge/.NET-10-512BD4?logo=dotnet)
![Dependencies none](https://img.shields.io/badge/Dependencies-none-2E7D32)

Logging settings that bind from configuration, and redaction of sensitive data, independent of the logging library.
[Viga.Logging.Serilog](https://www.nuget.org/packages/Viga.Logging.Serilog) turns these settings into a Serilog
logger; this package depends on nothing, so model classes can mark sensitive properties without referencing Serilog.

## Install

```shell
dotnet add package Viga.Logging
```

## Namespaces

| Namespace | Contents |
| --- | --- |
| `Viga.Logging` | `LoggingSettings` and the settings of each logger (console, file, Loki) and of redaction; `FatalLoggingException` |
| `Viga.Logging.Redaction` | `[Sensitive]` for properties never to log; `SensitiveValueRedactor`, which decides what is sensitive and replaces it |

## Settings

```json
"LoggingSettings": {
  "AppName": "Billing",
  "AppEnvironment": "Production",
  "AppService": "Invoices",
  "ConsoleLogger": { "LogEnabled": true, "LogLevel": "DEBUG", "Theme": "Literate" },
  "FileLogger": { "LogEnabled": true, "LogFolder": "logs", "LogFileMaxBytes": 5242880, "LogFileBackupCount": 10 },
  "LokiLogger": { "LogEnabled": true, "LokiBaseUrl": "http://loki:3100", "LogLevel": "WARNING" },
  "SensitiveData": { "PropertyNamesToRedact": [ "employeeNumber" ] }
}
```

```csharp
var settings = configuration.GetSection("LoggingSettings").Get<LoggingSettings>()!;
```

The keys are those of Novutils.Logging.Serilog 1.x, so existing settings files still bind. Levels accept the Novutils 1.x names
(`VERBOSE`, `DEBUG`, `INFO`, `WARNING`, `ERROR`, `FATAL`) and the Serilog and Microsoft ones (`Information`, `Trace`,
`Critical`, ...), in any case. Keep `LokiPassword` out of files in source control: environment variables
(`LoggingSettings__LokiLogger__LokiPassword`) or a secret store bind the same way.

## Sensitive data

Redaction is on by default. It replaces with `***REDACTED***`:

- the value of a property whose name is sensitive, at any depth: in the message, inside logged objects and under
  dictionary keys. The default names cover passwords, tokens, secrets, keys, card data, bank account numbers, session
  cookies, headers and national identity numbers; names are compared ignoring case, underscores and hyphens, so `apiKey`,
  `api_key` and `API-KEY` match;
- the value of a property marked with `[Sensitive]`, whatever its name;
- email addresses, bearer tokens and card numbers that pass the Luhn check, found in any text.

```csharp
public sealed class Payment
{
    public decimal Amount { get; set; }

    [Sensitive]
    public string Reference { get; set; } = "";
}
```

`PropertyNamesToRedact` adds names to the default ones; `UseDefaultPropertyNames: false` leaves only yours, and
`EnablePatternRedactionInStrings: false` stops the search in text, for example to keep email addresses in support logs.
The text of exceptions is not redacted: keep secrets out of exception messages.

Microsoft's own approach classifies data with attributes and redacts it in the `Microsoft.Extensions.Logging` pipeline:
[Microsoft.Extensions.Compliance.Redaction](https://learn.microsoft.com/dotnet/core/extensions/data-redaction). For
Serilog alone, [Destructurama.Attributed](https://github.com/destructurama/attributed) masks attributed properties. This
package adds names from configuration and the search in text.
