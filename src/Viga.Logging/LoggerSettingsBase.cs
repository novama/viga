namespace Viga.Logging;

/// <summary>
///     Settings shared by every logger: whether it is enabled, its minimum level and its message format.
/// </summary>
/// <remarks>
///     The property names are the configuration keys of Novutils 1.x, kept so existing settings files still bind: the
///     configuration binder ignores keys it does not know, so a renamed key would turn a logger off without an error.
/// </remarks>
public abstract class LoggerSettingsBase
{
    /// <summary>
    ///     The message format used when <see cref="LogMsgFormat" /> is empty: time, level, source and message, then the
    ///     exception on the next line. It is a Serilog expression template.
    /// </summary>
    public const string DefaultLogMsgFormat =
        "{@t:yyyy-MM-dd HH:mm:ss.fff} [{@l:u4}] [{SourceContext}] {@m:lj}\n{@x}";

    /// <summary>
    ///     The level used when <see cref="LogLevel" /> is empty.
    /// </summary>
    public const string DefaultLogLevel = "INFO";

    /// <summary>
    ///     Gets or sets whether this logger writes anything. The default is <see langword="false" />.
    /// </summary>
    public bool LogEnabled { get; set; }

    /// <summary>
    ///     Gets or sets the lowest level this logger writes. The default is <c>INFO</c>.
    /// </summary>
    /// <remarks>
    ///     Accepted, in any case: <c>VERBOSE</c> or <c>TRACE</c>; <c>DEBUG</c>; <c>INFO</c> or <c>INFORMATION</c>;
    ///     <c>WARNING</c> or <c>WARN</c>; <c>ERROR</c>; <c>FATAL</c> or <c>CRITICAL</c>. An empty value means the
    ///     default; any other value is rejected when logging is set up.
    /// </remarks>
    public string LogLevel { get; set; } = DefaultLogLevel;

    /// <summary>
    ///     Gets or sets the format of each message, as a Serilog expression template. Empty means
    ///     <see cref="DefaultLogMsgFormat" />.
    /// </summary>
    public string LogMsgFormat { get; set; } = DefaultLogMsgFormat;
}
