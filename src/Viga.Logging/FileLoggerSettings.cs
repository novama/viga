namespace Viga.Logging;

/// <summary>
///     Settings of the file logger, which starts a new file when the current one reaches a size.
/// </summary>
public class FileLoggerSettings : LoggerSettingsBase
{
    /// <summary>
    ///     Gets or sets the folder of the log files. Empty means the working directory of the process.
    /// </summary>
    public string LogFolder { get; set; } = string.Empty;

    /// <summary>
    ///     Gets or sets the name of the log file. Empty means the application name in lowercase, with <c>.log</c>.
    /// </summary>
    public string LogFileName { get; set; } = string.Empty;

    /// <summary>
    ///     Gets or sets the size, in bytes, at which a new file is started. The default is 5 MB; zero or less means no
    ///     limit, so a single file grows without end.
    /// </summary>
    public int LogFileMaxBytes { get; set; } = 5 * 1024 * 1024;

    /// <summary>
    ///     Gets or sets how many files are kept, the current one included; older ones are deleted. The default is 10;
    ///     zero or less keeps every file.
    /// </summary>
    public int LogFileBackupCount { get; set; } = 10;
}
