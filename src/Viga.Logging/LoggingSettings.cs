namespace Viga.Logging;

/// <summary>
///     The logging settings of an application: who logs, and to which loggers. It binds from configuration, for example
///     a <c>LoggingSettings</c> section of <c>appsettings.json</c>.
/// </summary>
/// <example>
///     <code>
///     "LoggingSettings": {
///       "AppName": "Billing",
///       "AppEnvironment": "Production",
///       "ConsoleLogger": { "LogEnabled": true, "LogLevel": "DEBUG", "Theme": "Literate" },
///       "FileLogger": { "LogEnabled": true, "LogFolder": "logs" },
///       "LokiLogger": { "LogEnabled": true, "LokiBaseUrl": "http://loki:3100" }
///     }
///     </code>
/// </example>
public class LoggingSettings
{
    /// <summary>
    ///     The name of the configuration section these settings are read from by default: <c>LoggingSettings</c>.
    /// </summary>
    public const string DefaultSectionName = "LoggingSettings";

    /// <summary>
    ///     Gets or sets the application name. Required; it names the log file and the <c>application</c> Loki label.
    /// </summary>
    public string AppName { get; set; } = string.Empty;

    /// <summary>
    ///     Gets or sets the environment the application runs in. Required. The common names are shortened for the
    ///     <c>environment</c> Loki label: Production to <c>prod</c>, Staging to <c>stg</c>, Development to <c>dev</c>,
    ///     Testing to <c>qa</c>; any other name is used in lowercase.
    /// </summary>
    public string AppEnvironment { get; set; } = string.Empty;

    /// <summary>
    ///     Gets or sets the service within the application, for the <c>service</c> Loki label. Optional.
    /// </summary>
    public string AppService { get; set; } = string.Empty;

    /// <summary>
    ///     Gets or sets the console logger settings.
    /// </summary>
    public ConsoleLoggerSettings ConsoleLogger { get; set; } = new();

    /// <summary>
    ///     Gets or sets the file logger settings.
    /// </summary>
    public FileLoggerSettings FileLogger { get; set; } = new();

    /// <summary>
    ///     Gets or sets the Loki logger settings.
    /// </summary>
    public LokiLoggerSettings LokiLogger { get; set; } = new();

    /// <summary>
    ///     Gets or sets how sensitive data is kept out of the logs. Redaction is on by default.
    /// </summary>
    public SensitiveDataSettings SensitiveData { get; set; } = new();
}
