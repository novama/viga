using System.Net;
using System.Net.Sockets;
using Viga.Logging.Serilog.Redaction;
using Serilog;
using Serilog.Events;
using Serilog.Formatting.Json;
using Serilog.Sinks.Grafana.Loki;
using Serilog.Templates;
using Serilog.Templates.Themes;

namespace Viga.Logging.Serilog;

/// <summary>
///     Configures Serilog from <see cref="LoggingSettings" />: the console, rolling file and Grafana Loki loggers that
///     are enabled, each with its own level, and the redaction of sensitive data.
/// </summary>
/// <remarks>
///     <para>
///         Every setting is checked before the configuration is changed; an invalid one throws
///         <see cref="FatalLoggingException" /> naming it, so a typo in a settings file stops the application at start
///         instead of logging less than expected.
///     </para>
///     <para>
///         Redaction applies to the enrichers and sinks added before and after, but not to properties added by
///         enrichers registered after this call: register those first.
///     </para>
/// </remarks>
/// <example>
///     <code>
///     var settings = configuration.GetSection("LoggingSettings").Get&lt;LoggingSettings&gt;()!;
///     Log.Logger = LoggerConfigurator.SetupLogging(settings).CreateLogger();
///     </code>
/// </example>
public static class LoggerConfigurator
{
    // Short names for the Loki environment label, as in Novutils 1.x. Any other name is kept, in lowercase.
    private static readonly Dictionary<string, string> EnvironmentLabels = new(StringComparer.OrdinalIgnoreCase)
    {
        ["production"] = "prod",
        ["staging"] = "stg",
        ["development"] = "dev",
        ["testing"] = "qa",
    };

    /// <summary>
    ///     Creates a Serilog configuration from logging settings.
    /// </summary>
    /// <param name="loggingSettings">The settings.</param>
    /// <returns>A new configuration with the loggers and redaction of the settings.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="loggingSettings" /> is null.</exception>
    /// <exception cref="FatalLoggingException">A setting is missing or not valid.</exception>
    public static LoggerConfiguration SetupLogging(LoggingSettings loggingSettings)
    {
        ArgumentNullException.ThrowIfNull(loggingSettings);
        return SetupLogging(new LoggerConfiguration(), loggingSettings);
    }

    /// <summary>
    ///     Adds the loggers and redaction of logging settings to a Serilog configuration.
    /// </summary>
    /// <param name="loggerConfiguration">The configuration to change.</param>
    /// <param name="loggingSettings">The settings.</param>
    /// <returns><paramref name="loggerConfiguration" />, for chaining.</returns>
    /// <remarks>
    ///     The minimum level of the logger becomes the lowest level of the enabled loggers, or Information when none is
    ///     enabled; each logger then applies its own level.
    /// </remarks>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    /// <exception cref="FatalLoggingException">A setting is missing or not valid.</exception>
    public static LoggerConfiguration SetupLogging(LoggerConfiguration loggerConfiguration, LoggingSettings loggingSettings) =>
        SetupLogging(loggerConfiguration, loggingSettings, lokiHandler: null);

    // Tests pass a handler to see what is sent to Loki.
    internal static LoggerConfiguration SetupLogging(LoggerConfiguration loggerConfiguration,
        LoggingSettings loggingSettings, HttpMessageHandler? lokiHandler)
    {
        ArgumentNullException.ThrowIfNull(loggerConfiguration);
        ArgumentNullException.ThrowIfNull(loggingSettings);
        Require(loggingSettings.AppName, nameof(LoggingSettings.AppName));
        Require(loggingSettings.AppEnvironment, nameof(LoggingSettings.AppEnvironment));

        // Everything is checked before the configuration changes.
        var console = loggingSettings.ConsoleLogger is { LogEnabled: true } consoleSettings
            ? new ConsoleSink(Level(consoleSettings, nameof(LoggingSettings.ConsoleLogger)),
                Template(consoleSettings, nameof(LoggingSettings.ConsoleLogger), Theme(consoleSettings.Theme)))
            : null;

        // No theme for the file: it would add color codes. Tests cannot see them, as Serilog applies a theme only when
        // the console output is not redirected.
        var file = loggingSettings.FileLogger is { LogEnabled: true } fileSettings
            ? new FileSink(Level(fileSettings, nameof(LoggingSettings.FileLogger)),
                Template(fileSettings, nameof(LoggingSettings.FileLogger), theme: null), FilePath(loggingSettings))
            : null;

        var loki = loggingSettings.LokiLogger is { LogEnabled: true } lokiSettings
            ? new LokiSink(Level(lokiSettings, nameof(LoggingSettings.LokiLogger)), LokiUrl(lokiSettings),
                LokiLabels(loggingSettings), LokiCredentials(lokiSettings),
                string.IsNullOrWhiteSpace(lokiSettings.LokiTenant) ? null : lokiSettings.LokiTenant)
            : null;

        LogEventLevel?[] levels = [console?.Level, file?.Level, loki?.Level];
        loggerConfiguration.MinimumLevel.Is(levels.Min() ?? LogEventLevel.Information);
        if (loggingSettings.SensitiveData is { Enabled: true } sensitiveData)
        {
            loggerConfiguration.RedactSensitiveData(sensitiveData);
        }

        if (console is not null)
        {
            loggerConfiguration.WriteTo.Console(console.Template, console.Level);
        }

        if (file is not null)
        {
            var settings = loggingSettings.FileLogger;
            loggerConfiguration.WriteTo.File(
                file.Template,
                file.Path,
                file.Level,
                fileSizeLimitBytes: settings.LogFileMaxBytes > 0 ? settings.LogFileMaxBytes : null,
                rollOnFileSizeLimit: settings.LogFileMaxBytes > 0,
                retainedFileCountLimit: settings.LogFileBackupCount > 0 ? settings.LogFileBackupCount : null);
        }

        if (loki is not null)
        {
            loggerConfiguration.WriteTo.GrafanaLoki(
                loki.Url,
                [.. loki.Labels],
                credentials: loki.Credentials,
                tenant: loki.Tenant,
                textFormatter: new JsonFormatter(),
                httpMessageHandler: lokiHandler,
                restrictedToMinimumLevel: loki.Level);
        }

        return loggerConfiguration;
    }

    // The value of the environment Loki label.
    internal static string NormalizeEnvironment(string environment)
    {
        var name = environment.Trim().ToLowerInvariant();
        return EnvironmentLabels.GetValueOrDefault(name, name);
    }

    // The Novutils 1.x names, then the Serilog and Microsoft.Extensions.Logging ones. Blank means the default level.
    internal static LogEventLevel ParseLevel(string value, string logger) =>
        (value ?? string.Empty).Trim().ToUpperInvariant() switch
        {
            "" or "INFO" or "INFORMATION" => LogEventLevel.Information,
            "VERBOSE" or "TRACE" => LogEventLevel.Verbose,
            "DEBUG" => LogEventLevel.Debug,
            "WARNING" or "WARN" => LogEventLevel.Warning,
            "ERROR" => LogEventLevel.Error,
            "FATAL" or "CRITICAL" => LogEventLevel.Fatal,
            _ => throw new FatalLoggingException(
                $"{logger}.{nameof(LoggerSettingsBase.LogLevel)} '{value}' is not a log level. Use VERBOSE, DEBUG, " +
                "INFO, WARNING, ERROR or FATAL, or the Serilog or Microsoft names (Information, Trace, Critical...)."),
        };

    // Blank means no colors.
    internal static TemplateTheme? ParseTheme(string value) =>
        (value ?? string.Empty).Trim().ToUpperInvariant() switch
        {
            "" => null,
            "LITERATE" => TemplateTheme.Literate,
            "CODE" => TemplateTheme.Code,
            "GRAYSCALE" => TemplateTheme.Grayscale,
            _ => throw new FatalLoggingException(
                $"{nameof(LoggingSettings.ConsoleLogger)}.{nameof(ConsoleLoggerSettings.Theme)} '{value}' is not a " +
                "theme. Use Literate, Code or Grayscale, or leave it empty for no colors."),
        };

    internal static IReadOnlyList<LokiLabel> LokiLabels(LoggingSettings settings)
    {
        List<LokiLabel> labels =
        [
            new() { Key = "host", Value = HostLabel(settings.LokiLogger?.LokiCustomHostLabel) },
            new() { Key = "application", Value = settings.AppName.Trim().ToLowerInvariant() },
            new() { Key = "environment", Value = NormalizeEnvironment(settings.AppEnvironment) },
        ];
        if (!string.IsNullOrWhiteSpace(settings.AppService))
        {
            labels.Add(new LokiLabel { Key = "service", Value = settings.AppService.Trim().ToLowerInvariant() });
        }

        return labels;
    }

    internal static LokiCredentials? LokiCredentials(LokiLoggerSettings settings) =>
        string.IsNullOrWhiteSpace(settings.LokiUsername)
            ? null
            : new LokiCredentials { Login = settings.LokiUsername, Password = settings.LokiPassword };

    private static void Require(string value, string setting)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new FatalLoggingException($"{nameof(LoggingSettings)}.{setting} is required.");
        }
    }

    private static LogEventLevel Level(LoggerSettingsBase settings, string logger) => ParseLevel(settings.LogLevel, logger);

    private static TemplateTheme? Theme(string theme) => ParseTheme(theme);

    private static ExpressionTemplate Template(LoggerSettingsBase settings, string logger, TemplateTheme? theme)
    {
        var format = string.IsNullOrWhiteSpace(settings.LogMsgFormat) ? LoggerSettingsBase.DefaultLogMsgFormat : settings.LogMsgFormat;
        try
        {
            return new ExpressionTemplate(format, theme: theme);
        }
        catch (ArgumentException exception)
        {
            throw new FatalLoggingException(
                $"{logger}.{nameof(LoggerSettingsBase.LogMsgFormat)} is not a valid Serilog expression template: " +
                exception.Message, exception);
        }
    }

    private static string FilePath(LoggingSettings settings)
    {
        var folder = settings.FileLogger.LogFolder ?? string.Empty;
        var name = string.IsNullOrWhiteSpace(settings.FileLogger.LogFileName)
            ? settings.AppName.Trim().ToLowerInvariant() + ".log"
            : settings.FileLogger.LogFileName;
        var setting = $"{nameof(LoggingSettings.FileLogger)}.{nameof(FileLoggerSettings.LogFolder)}";
        if (folder.AsSpan().IndexOfAny(Path.GetInvalidPathChars()) >= 0)
        {
            throw new FatalLoggingException($"{setting} '{folder}' contains characters that are not valid in a path.");
        }

        try
        {
            // A blank folder is the working directory, where Serilog resolves a relative path.
            return Path.GetFullPath(Path.Combine(folder, name));
        }
        catch (Exception exception) when (exception is ArgumentException or NotSupportedException or PathTooLongException)
        {
            throw new FatalLoggingException($"{setting} '{folder}' is not a valid path: {exception.Message}", exception);
        }
    }

    private static string LokiUrl(LokiLoggerSettings settings)
    {
        if (Uri.TryCreate(settings.LokiBaseUrl, UriKind.Absolute, out var url) && url.Scheme is "http" or "https")
        {
            return settings.LokiBaseUrl;
        }

        throw new FatalLoggingException(
            $"{nameof(LoggingSettings.LokiLogger)}.{nameof(LokiLoggerSettings.LokiBaseUrl)} '{settings.LokiBaseUrl}' " +
            "is not an absolute http or https URL.");
    }

    private static string HostLabel(string? custom)
    {
        if (!string.IsNullOrWhiteSpace(custom))
        {
            return custom.Trim().ToLowerInvariant();
        }

        try
        {
            var name = Dns.GetHostName();
            if (!string.IsNullOrWhiteSpace(name))
            {
                return name.ToLowerInvariant();
            }

            var address = Dns.GetHostAddresses(name).FirstOrDefault(a => a.AddressFamily == AddressFamily.InterNetwork);
            return address?.ToString() ?? "unknown-host";
        }
        catch (SocketException)
        {
            return "unknown-host";
        }
    }

    private sealed record ConsoleSink(LogEventLevel Level, ExpressionTemplate Template);

    private sealed record FileSink(LogEventLevel Level, ExpressionTemplate Template, string Path);

    private sealed record LokiSink(LogEventLevel Level, string Url, IReadOnlyList<LokiLabel> Labels,
        LokiCredentials? Credentials, string? Tenant);
}
