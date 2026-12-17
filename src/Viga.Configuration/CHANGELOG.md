# Changelog

All notable changes to this package are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the package uses
[Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Changed

- Focus the README on setup and quick start; move detailed usage into a linked package guide.

## [1.0.0] - 2026-12-06

This package targets .NET 10 only. This package replaces Novutils.Extensions.Configuration 1.x. It keeps only what
Microsoft.Extensions.Configuration and the generic host do not already do.

### Added

- `SubstituteVariables()`, for any source: `${NAME}`, `${NAME:-default}` (used when the variable is unset or empty, as
  in shells), and `$${` for a literal `${`. A name refers first to a key of the same source, then to an environment
  variable. Values are substituted after the source has read them, so a variable that holds quotes, backslashes or JSON
  cannot change the structure of a file. A variable without a value or default, a `${` without its `}`, and a key that
  refers to itself throw `ConfigurationException` when the configuration is built.
- `AddKeyValueFile` and `KeyValueFileConfigurationSource`, for `.env` style files, with base paths, file providers and
  reload on change as for JSON files. `__` separates sections, an `export ` prefix is ignored, `#` starts a comment only
  after a space, and malformed lines are errors that name the line.
- `AddSettings<T>` and `TryAddSettings<T>`, which replace `AddCustomConfiguration` and `TryAddCustomConfiguration`.

### Changed

- `AddSettings` takes the configuration as an argument and throws `ConfigurationException` for keys the class does not
  have and for values that do not convert, and validates data annotations, listing every failure. Novutils 1.x ignored unknown
  keys, so a misspelled setting kept its default.
- Settings are registered as their class and as options (`IOptions<T>`, `IOptionsMonitor<T>`), and no service provider
  is built. Novutils 1.x built a second service provider to read the configuration, which created a second copy of every
  singleton.
- `ConfigurationException` is sealed and has the three standard constructors; it is no longer serializable.

### Removed

| Novutils 1.x | Use instead |
| --- | --- |
| `GetSectionConfig<T>(name)` | `configuration.GetRequiredSection(name).Get<T>()`, or `AddSettings<T>` to validate it |
| `HasConfigurationSection(name)` | `configuration.GetSection(name).Exists()`. Novutils 1.x looked only at top-level sections, so `"A:B"` was never found |
| `ResolveService<T>()` | Resolve services from the application's provider. Novutils 1.x built a new provider on every call and never disposed it |
| `IAppSettings` and `Validate(bool)` | Data annotations or `IValidatableObject` on your settings class, checked by `AddSettings` |

### Migrating

| Novutils 1.x | Viga |
| --- | --- |
| `Novutils.Extensions.Configuration` package and namespace | `Viga.Configuration` |
| `services.AddCustomConfiguration<T>(name)` | `services.AddSettings<T>(configuration, name)` |
| `services.TryAddCustomConfiguration<T>(out settings, name)` | `services.TryAddSettings<T>(configuration, name, out settings)` |
