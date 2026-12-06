namespace Viga.Logging;

/// <summary>
///     Settings of the console logger.
/// </summary>
public class ConsoleLoggerSettings : LoggerSettingsBase
{
    /// <summary>
    ///     Gets or sets the color theme of the console output: <c>Literate</c>, <c>Code</c> or <c>Grayscale</c>, in any
    ///     case. Empty means no colors; any other value is rejected when logging is set up.
    /// </summary>
    public string Theme { get; set; } = string.Empty;
}
