namespace Viga.Logging;

/// <summary>
///     Settings of the Grafana Loki logger. Events are sent as JSON with the labels <c>host</c>, <c>application</c>,
///     <c>environment</c> and, when set, <c>service</c>; <see cref="LoggerSettingsBase.LogMsgFormat" /> does not apply.
/// </summary>
public class LokiLoggerSettings : LoggerSettingsBase
{
    /// <summary>
    ///     Gets or sets the absolute URL of the Loki server, for example <c>http://loki:3100</c>.
    /// </summary>
    public string LokiBaseUrl { get; set; } = string.Empty;

    /// <summary>
    ///     Gets or sets the tenant, for a Loki server with several. Empty sends no tenant.
    /// </summary>
    public string LokiTenant { get; set; } = string.Empty;

    /// <summary>
    ///     Gets or sets the value of the <c>host</c> label. Empty means the machine name, or its IPv4 address when the
    ///     name cannot be read.
    /// </summary>
    public string LokiCustomHostLabel { get; set; } = string.Empty;

    /// <summary>
    ///     Gets or sets the user name for basic authentication. Empty sends no credentials.
    /// </summary>
    public string LokiUsername { get; set; } = string.Empty;

    /// <summary>
    ///     Gets or sets the password for basic authentication, used only with <see cref="LokiUsername" />. Keep it out of
    ///     settings files in source control: environment variables or a secret store bind the same way.
    /// </summary>
    public string LokiPassword { get; set; } = string.Empty;
}
