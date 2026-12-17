# Viga.Configuration

[![NuGet](https://img.shields.io/nuget/v/Viga.Configuration?logo=nuget&label=NuGet)](https://www.nuget.org/packages/Viga.Configuration)
![.NET 10](https://img.shields.io/badge/.NET-10-512BD4?logo=dotnet)
![Microsoft.Extensions 10](https://img.shields.io/badge/Microsoft.Extensions-10-512BD4)

Variable substitution, key/value files and settings validated at startup for
Microsoft.Extensions.Configuration.

## Requirements

.NET 10.

## Installation

```shell
dotnet add package Viga.Configuration
```

## Quick start

In a .NET console application, add the JSON provider:

```shell
dotnet add package Microsoft.Extensions.Configuration.Json
```

Create `appsettings.json` in the working directory, then run the following code:

```csharp
using Microsoft.Extensions.Configuration;
using Viga.Configuration;

var configuration = new ConfigurationBuilder()
    .AddJsonFile("appsettings.json")
    .SubstituteVariables()
    .Build();

Console.WriteLine(configuration["Service:Host"]);
```

Create `appsettings.json` in the working directory:

```json
{
  "Service": { "Host": "${SERVICE_HOST:-localhost}" }
}
```

## Configuration

`SubstituteVariables()` applies to sources added before it. Names resolve against the same source,
then environment variables; missing values without defaults throw `ConfigurationException`.
Substitution happens after parsing, so values cannot change the document structure.

`AddSettings<T>` binds and validates immediately, rejecting missing sections, unknown keys,
conversion errors and failed annotations. Invalid reloads also throw. Keep credentials in environment
variables or a secret store; do not commit them in settings files.

## Documentation

- [Usage guide](https://github.com/novama/viga/blob/main/docs/packages/configuration.md)
- [Changes and migration](https://github.com/novama/viga/blob/main/src/Viga.Configuration/CHANGELOG.md)

## Support and license

Report bugs or ask questions through [GitHub issues](https://github.com/novama/viga/issues).
For security reports, follow the [security policy](https://github.com/novama/viga/blob/main/SECURITY.md).
Licensed under [MIT](https://github.com/novama/viga/blob/main/LICENSE).
