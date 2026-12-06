using Viga.Logging.Redaction;
using Serilog;

namespace Viga.Logging.Serilog.Redaction;

/// <summary>
///     Adds the redaction of sensitive data to a Serilog configuration.
/// </summary>
public static class LoggerConfigurationRedactionExtensions
{
    extension(LoggerConfiguration configuration)
    {
        /// <summary>
        ///     Redacts sensitive data from every event, as <see cref="SensitiveDataSettings" /> describes: properties
        ///     with sensitive names or marked with <see cref="SensitiveAttribute" />, and patterns in text.
        /// </summary>
        /// <param name="settings">
        ///     The names, text and patterns to use. <see cref="SensitiveDataSettings.Enabled" /> is not checked: calling
        ///     this turns redaction on.
        /// </param>
        /// <returns>The configuration, for chaining.</returns>
        /// <remarks>
        ///     <see cref="LoggerConfigurator.SetupLogging(LoggerConfiguration, LoggingSettings)" /> calls it when
        ///     redaction is enabled; call it directly to redact without the other settings.
        /// </remarks>
        /// <exception cref="ArgumentNullException"><paramref name="settings" /> is null.</exception>
        public LoggerConfiguration RedactSensitiveData(SensitiveDataSettings settings)
        {
            ArgumentNullException.ThrowIfNull(settings);
            var redactor = new SensitiveValueRedactor(settings);
            return configuration
                .Destructure.With(new MaskingDestructuringPolicy(redactor))
                .Enrich.With(new SensitiveDataEnricher(redactor));
        }
    }
}
