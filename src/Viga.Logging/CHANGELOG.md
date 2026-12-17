# Changelog

All notable changes to this package are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the package uses
[Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Changed

- Focus the README on setup and quick start; move detailed usage into a linked package guide.

## [1.0.0] - 2026-12-06

This package targets .NET 10 only. This package is new: it holds the settings that were in Novutils.Logging.Serilog
1.x and the redaction of sensitive data, and depends on no logging library. Its first release is 1.0.0, like the rest
of Viga.

### Added

- `LoggingSettings`, `ConsoleLoggerSettings`, `FileLoggerSettings`, `LokiLoggerSettings` and `LoggerSettingsBase`, from
  Novutils.Logging.Serilog 1.x, with the same property names, so existing settings files still bind.
- `FatalLoggingException`, from Novutils.Logging.Serilog 1.x.
- `LoggingSettings.DefaultSectionName`, `"LoggingSettings"`.
- `SensitiveDataSettings` and `Viga.Logging.Redaction`: `SensitiveAttribute` and `SensitiveValueRedactor`,
  independent of Serilog so model classes can use the attribute.
- Sensitive property names: `SensitiveDataSettings.DefaultPropertyNames` (passwords, tokens, secrets, keys, card data,
  bank account numbers, session cookies, headers and national identity numbers), `PropertyNamesToRedact` to add names,
  and `UseDefaultPropertyNames: false` to use only yours. Names are compared ignoring case, underscores and hyphens, so
  `api_key` and `API-KEY` match `apiKey`.
- Redaction of email addresses, bearer tokens and card numbers in text: 13 to 19 digits, together or in the groups
  printed on cards, that pass the Luhn check. The patterns run without backtracking (`RegexOptions.NonBacktracking`), in
  time linear in the length of the text, as log text is not trusted.

### Migrating

| Novutils 1.x | Viga |
| --- | --- |
| `Novutils.Logging.Serilog.Configuration.*Settings` (Novutils.Logging.Serilog 1.x) | `Viga.Logging.*Settings` |
| `Novutils.Logging.Serilog.FatalLoggingException` | `Viga.Logging.FatalLoggingException` |
