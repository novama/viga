# Viga.Configuration

[![NuGet](https://img.shields.io/nuget/v/Viga.Configuration?logo=nuget&label=NuGet)](https://www.nuget.org/packages/Viga.Configuration)
![.NET 10](https://img.shields.io/badge/.NET-10-512BD4?logo=dotnet)
![Microsoft.Extensions 10](https://img.shields.io/badge/Microsoft.Extensions-10-512BD4)

Helpers for [Microsoft.Extensions.Configuration](https://learn.microsoft.com/dotnet/core/extensions/configuration):
`${VAR}` substitution in any source, key/value (`.env` style) files, and settings classes bound and validated at
startup, so a typo in a settings file stops the application instead of leaving a default in place.

## Install

```shell
dotnet add package Viga.Configuration
```

Everything is in the `Viga.Configuration` namespace.

## Variables in values

```json
{ "Database": { "Host": "${DB_HOST:-localhost}", "Password": "${DB_PASSWORD}", "Url": "pg://${Database:Host}/app" } }
```

```csharp
builder.Configuration.AddJsonFile("creds.json", optional: true).SubstituteVariables();
```

`SubstituteVariables()` applies to every source added before it. A name refers first to a key of the same source
(`Database:Host` or `Database__Host`), then to an environment variable. `${NAME:-default}` uses the default when the
variable is unset or empty, and `$${` writes a literal `${`. A variable without a value or default throws
`ConfigurationException` naming the key and the variable when the configuration is built.

Values are substituted after the source has read them, so a variable that holds quotes, backslashes or JSON is taken
as text and cannot change the structure of the file. An overload takes the lookup to use instead of environment
variables.

## Key/value files

```shell
# creds.env
export Database__Password="p#ss \"quoted\""
Database__Host=db.internal
Api__Key=abc123 # a comment after a space
```

```csharp
builder.Configuration.AddKeyValueFile("creds.env", optional: true, reloadOnChange: true);
```

`__` or `:` separates sections, as in environment variable names, and an `export` prefix is ignored. A `#` starts a
comment only after a space, so it can be part of an unquoted password. Quoted values keep their spaces and can span
lines; `\n`, `\t` and `\\` are escapes, so write a Windows path as `C:\\temp` or in an environment variable. Values are
substituted as above, so `${Other__Key}` refers to another line. A malformed line throws `InvalidDataException`, as a
malformed JSON file does, with a `ConfigurationException` naming the line inside.

## Settings classes

```csharp
public sealed class SmtpSettings
{
    [Required]
    public string Host { get; set; } = "";

    [Range(1, 65535)]
    public int Port { get; set; } = 587;
}

var smtp = builder.Services.AddSettings<SmtpSettings>(builder.Configuration);            // section "SmtpSettings"
builder.Services.TryAddSettings<ProxySettings>(builder.Configuration, "Network:Proxy", out var proxy);
```

`AddSettings` binds the section now and returns the settings, so they can configure other services, and registers them
as `SmtpSettings` and as options (`IOptions<T>`, `IOptionsMonitor<T>`). It throws `ConfigurationException` naming the
section when:

- the section is missing (`TryAddSettings` returns `false` instead);
- it has a key the class does not have, so a misspelled setting is not silently ignored;
- a value does not convert to its property;
- a data annotation or `IValidatableObject` fails; every failure is listed. Nested objects are validated when their
  property has `[ValidateObjectMembers]`.

`IOptionsMonitor<T>` follows reloads with the same binding and validation. As with Microsoft's own options validation,
it recomputes the value when the configuration reloads, so a reload that makes the section invalid throws there.

## More settings files

A shared file, a credentials file and an override file, around the application and environment files and before
environment variables, with `Host.CreateApplicationBuilder`:

```csharp
var builder = Host.CreateApplicationBuilder(args);
builder.Configuration.Sources.Clear();
builder.Configuration
    .SetBasePath(AppContext.BaseDirectory)
    .AddJsonFile("shared.json", optional: true)
    .AddJsonFile("appsettings.json")
    .AddJsonFile("creds.json", optional: true)
    .AddJsonFile($"appsettings.{builder.Environment.EnvironmentName}.json", optional: true)
    .AddJsonFile("appsettings.override.json", optional: true)
    .SubstituteVariables()
    .AddEnvironmentVariables()
    .AddCommandLine(args);
```

Without `Sources.Clear()`, the host already loads `appsettings.json`, `appsettings.{Environment}.json`, user secrets in
Development, environment variables and the command line, and the extra files can be added to that.

## AWS Systems Manager Parameter Store

Use AWS's own configuration provider,
[Amazon.Extensions.Configuration.SystemsManager](https://github.com/aws/aws-dotnet-extensions-configuration):

```csharp
builder.Configuration.AddSystemsManager("/billing/production/");
```

It loads the parameters under the path as configuration keys (`/billing/production/Database/Host` becomes
`Database:Host`), or a list of parameter names, takes the region and credentials from the `AWS` section, can reload
in the background, and reads Secrets Manager references. `AddSettings` and `SubstituteVariables()` work with it as with
any other source.
