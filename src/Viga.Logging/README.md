# Viga.Logging

[![NuGet](https://img.shields.io/nuget/v/Viga.Logging?logo=nuget&label=NuGet)](https://www.nuget.org/packages/Viga.Logging)
![.NET 10](https://img.shields.io/badge/.NET-10-512BD4?logo=dotnet)
![Dependencies none](https://img.shields.io/badge/Dependencies-none-2E7D32)

Logging settings and sensitive-value redaction without a dependency on a logging framework.

## Requirements

.NET 10.

## Installation

```shell
dotnet add package Viga.Logging
```

## Quick start

Use the redactor directly in a .NET console application:

```csharp
using Viga.Logging;
using Viga.Logging.Redaction;

var redactor = new SensitiveValueRedactor(new SensitiveDataSettings());
Console.WriteLine(redactor.RedactString("Contact user@example.com"));
```

## Usage and limits

The redactor recognizes sensitive property names and patterns in text. `[Sensitive]` marks model
properties for integrations that honor it. This package does not intercept application logs;
[Viga.Logging.Serilog](https://www.nuget.org/packages/Viga.Logging.Serilog) applies redaction to Serilog events.

Configure `LoggingSettings` for console, file and Loki sinks, or use the redactor independently.
Exception text is not redacted. Keep secrets out of exception messages, and load credentials from
environment variables or a secret store. See the guide for defaults and customization.

## Documentation

- [Usage guide](https://github.com/novama/viga/blob/main/docs/packages/logging.md)
- [Changes and migration](https://github.com/novama/viga/blob/main/src/Viga.Logging/CHANGELOG.md)

## Support and license

Report bugs or ask questions through [GitHub issues](https://github.com/novama/viga/issues).
For security reports, follow the [security policy](https://github.com/novama/viga/blob/main/SECURITY.md).
Licensed under [MIT](https://github.com/novama/viga/blob/main/LICENSE).
