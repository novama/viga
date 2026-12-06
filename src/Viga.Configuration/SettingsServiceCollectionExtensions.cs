using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Viga.Configuration;

/// <summary>
///     Binds a configuration section to a settings class at startup, validates it and registers it.
/// </summary>
/// <remarks>
///     <para>
///         The section is bound immediately and the settings are returned, so they can configure other services. A key
///         the class does not have, a value that does not convert, or a failed data annotation (<c>[Required]</c>,
///         <c>[Range]</c>, <see cref="System.ComponentModel.DataAnnotations.IValidatableObject" />) throws
///         <see cref="ConfigurationException" /> naming the section, so a typo stops the application at start. Nested
///         objects are validated when their property has <c>[ValidateObjectMembers]</c>.
///     </para>
///     <para>
///         The settings are registered as their class (the values at startup) and as options, so
///         <see cref="IOptionsMonitor{TOptions}" /> follows reloads with the same binding and validation. As with any
///         validated options, the monitor recomputes the value when the configuration reloads, so a reload that makes the
///         section invalid throws there. No service provider is built.
///     </para>
///     <para>An empty section (<c>{}</c>) does not exist for Microsoft.Extensions.Configuration.</para>
/// </remarks>
/// <example>
///     <code>
///     var smtp = builder.Services.AddSettings&lt;SmtpSettings&gt;(builder.Configuration); // section "SmtpSettings"
///     </code>
/// </example>
public static class SettingsServiceCollectionExtensions
{
    extension(IServiceCollection services)
    {
        /// <summary>
        ///     Binds the section named after the settings class, validates it and registers it.
        /// </summary>
        /// <typeparam name="T">The settings class.</typeparam>
        /// <param name="configuration">The configuration that has the section.</param>
        /// <returns>The settings bound from the section.</returns>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        /// <exception cref="ConfigurationException">The section is missing or not valid.</exception>
        public T AddSettings<T>(IConfiguration configuration) where T : class, new() =>
            services.AddSettings<T>(configuration, typeof(T).Name);

        /// <summary>
        ///     Binds a section, validates it and registers it.
        /// </summary>
        /// <typeparam name="T">The settings class.</typeparam>
        /// <param name="configuration">The configuration that has the section.</param>
        /// <param name="sectionName">The key of the section, such as <c>Mail:Smtp</c>.</param>
        /// <returns>The settings bound from the section.</returns>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        /// <exception cref="ArgumentException"><paramref name="sectionName" /> is empty or white space.</exception>
        /// <exception cref="ConfigurationException">The section is missing or not valid.</exception>
        public T AddSettings<T>(IConfiguration configuration, string sectionName) where T : class, new() =>
            services.TryAddSettings<T>(configuration, sectionName, out var settings)
                ? settings
                : throw new ConfigurationException(
                    $"Configuration section '{sectionName}' was not found. {typeof(T).Name} requires it.");

        /// <summary>
        ///     Binds the section named after the settings class, validates it and registers it, if the section exists.
        /// </summary>
        /// <typeparam name="T">The settings class.</typeparam>
        /// <param name="configuration">The configuration that may have the section.</param>
        /// <param name="settings">The settings bound from the section, or null when it is missing.</param>
        /// <returns>Whether the section exists. A section that exists but is not valid throws.</returns>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        /// <exception cref="ConfigurationException">The section is not valid.</exception>
        public bool TryAddSettings<T>(IConfiguration configuration, [NotNullWhen(true)] out T? settings)
            where T : class, new() =>
            services.TryAddSettings(configuration, typeof(T).Name, out settings);

        /// <summary>
        ///     Binds a section, validates it and registers it, if the section exists.
        /// </summary>
        /// <typeparam name="T">The settings class.</typeparam>
        /// <param name="configuration">The configuration that may have the section.</param>
        /// <param name="sectionName">The key of the section, such as <c>Mail:Smtp</c>.</param>
        /// <param name="settings">The settings bound from the section, or null when it is missing.</param>
        /// <returns>Whether the section exists. A section that exists but is not valid throws.</returns>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        /// <exception cref="ArgumentException"><paramref name="sectionName" /> is empty or white space.</exception>
        /// <exception cref="ConfigurationException">The section is not valid.</exception>
        public bool TryAddSettings<T>(IConfiguration configuration, string sectionName,
            [NotNullWhen(true)] out T? settings) where T : class, new()
        {
            ArgumentNullException.ThrowIfNull(services);
            ArgumentNullException.ThrowIfNull(configuration);
            ArgumentException.ThrowIfNullOrWhiteSpace(sectionName);

            var section = configuration.GetSection(sectionName);
            if (!section.Exists())
            {
                settings = null;
                return false;
            }

            settings = Bind<T>(section, sectionName);
            services.AddSingleton(settings);
            services.AddOptions<T>()
                .Bind(section, options => options.ErrorOnUnknownConfiguration = true)
                .ValidateDataAnnotations();
            return true;
        }
    }

    private static T Bind<T>(IConfigurationSection section, string sectionName) where T : class, new()
    {
        var settings = new T();
        try
        {
            section.Bind(settings, options => options.ErrorOnUnknownConfiguration = true);
        }
        catch (InvalidOperationException exception)
        {
            throw new ConfigurationException(
                $"Configuration section '{sectionName}' cannot be read as {typeof(T).Name}: {exception.Message}",
                exception);
        }

        var result = new DataAnnotationValidateOptions<T>(Options.DefaultName).Validate(Options.DefaultName, settings);
        return result.Failed
            ? throw new ConfigurationException(
                $"Configuration section '{sectionName}' is not valid for {typeof(T).Name}: {result.FailureMessage}")
            : settings;
    }
}
