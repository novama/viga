# Logging settings and redaction

Detailed usage for [Viga.Logging](../../src/Viga.Logging/README.md).

## Namespaces

| Namespace | Contents |
| --- | --- |
| `Viga.Logging` | `LoggingSettings` and the settings of each logger (console, file, Loki) and of redaction; `FatalLoggingException` |
| `Viga.Logging.Redaction` | `[Sensitive]` for properties never to log; `SensitiveValueRedactor`, which decides what is sensitive and replaces it |

## Settings

```json
{
  "LoggingSettings": {
    "AppName": "Billing",
    "AppEnvironment": "Production",
    "AppService": "Invoices",
    "ConsoleLogger": {
      "LogEnabled": true,
      "LogLevel": "DEBUG",
      "Theme": "Literate"
    },
    "FileLogger": {
      "LogEnabled": true,
      "LogFolder": "logs",
      "LogFileMaxBytes": 5242880,
      "LogFileBackupCount": 10
    },
    "LokiLogger": {
      "LogEnabled": true,
      "LokiBaseUrl": "http://loki:3100",
      "LogLevel": "WARNING"
    },
    "SensitiveData": {
      "PropertyNamesToRedact": [
        "employeeNumber"
      ]
    }
  }
}
```

```csharp
var settings = configuration.GetSection("LoggingSettings").Get<LoggingSettings>()!;
```

Levels accept the names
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
