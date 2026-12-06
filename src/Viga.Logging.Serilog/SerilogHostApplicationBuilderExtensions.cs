using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Serilog;

namespace Viga.Logging.Serilog;

/// <summary>
///     Makes Serilog, configured from <see cref="LoggingSettings" />, the logger of a host.
/// </summary>
/// <remarks>
///     <para>
///         The settings are read from configuration. A blank <see cref="LoggingSettings.AppName" /> or
///         <see cref="LoggingSettings.AppEnvironment" /> takes the application or environment name of the host. A missing
///         section, a key <see cref="LoggingSettings" /> does not have, or a value that does not convert throws
///         <see cref="FatalLoggingException" />, as invalid settings do in <see cref="LoggerConfigurator" />.
///     </para>
///     <para>
///         The other logging providers of the host (console, debug, event log) are removed, so events are not written
///         twice. Serilog receives every level and the levels in the settings decide; the <c>Logging</c> section of the
///         configuration does not filter it. The logger is disposed with the host, which sends the events still queued
///         for Loki.
///     </para>
/// </remarks>
/// <example>
///     <code>
///     var builder = Host.CreateApplicationBuilder(args);
///     builder.AddSerilogFromSettings();
///     </code>
/// </example>
public static class SerilogHostApplicationBuilderExtensions
{
    extension(IHostApplicationBuilder builder)
    {
        /// <summary>
        ///     Makes Serilog the logger of the host, configured from the <c>LoggingSettings</c> section.
        /// </summary>
        /// <returns>The builder, for chaining.</returns>
        /// <exception cref="ArgumentNullException">The builder is null.</exception>
        /// <exception cref="FatalLoggingException">The section is missing or a setting is not valid.</exception>
        public IHostApplicationBuilder AddSerilogFromSettings() =>
            AddSerilogFromSettings(builder, LoggingSettings.DefaultSectionName, lokiHandler: null);

        /// <summary>
        ///     Makes Serilog the logger of the host, configured from a section.
        /// </summary>
        /// <param name="sectionName">The key of the section with the <see cref="LoggingSettings" />.</param>
        /// <returns>The builder, for chaining.</returns>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        /// <exception cref="ArgumentException"><paramref name="sectionName" /> is empty or white space.</exception>
        /// <exception cref="FatalLoggingException">The section is missing or a setting is not valid.</exception>
        public IHostApplicationBuilder AddSerilogFromSettings(string sectionName) =>
            AddSerilogFromSettings(builder, sectionName, lokiHandler: null);
    }

    // Tests pass a handler to see what is sent to Loki.
    internal static IHostApplicationBuilder AddSerilogFromSettings(IHostApplicationBuilder builder, string sectionName,
        HttpMessageHandler? lokiHandler)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentException.ThrowIfNullOrWhiteSpace(sectionName);

        var settings = ReadSettings(builder.Configuration, sectionName);
        if (string.IsNullOrWhiteSpace(settings.AppName))
        {
            settings.AppName = builder.Environment.ApplicationName;
        }

        if (string.IsNullOrWhiteSpace(settings.AppEnvironment))
        {
            settings.AppEnvironment = builder.Environment.EnvironmentName;
        }

        var logger = LoggerConfigurator.SetupLogging(new LoggerConfiguration(), settings, lokiHandler).CreateLogger();
        builder.Logging.ClearProviders();
        builder.Logging.AddSerilog(logger, dispose: true);
        return builder;
    }

    private static LoggingSettings ReadSettings(IConfiguration configuration, string sectionName)
    {
        var section = configuration.GetSection(sectionName);
        if (!section.Exists())
        {
            throw new FatalLoggingException($"Configuration section '{sectionName}' was not found.");
        }

        try
        {
            return section.Get<LoggingSettings>(options => options.ErrorOnUnknownConfiguration = true)!;
        }
        catch (InvalidOperationException exception)
        {
            throw new FatalLoggingException(
                $"Configuration section '{sectionName}' cannot be read as {nameof(LoggingSettings)}: {exception.Message}",
                exception);
        }
    }
}
