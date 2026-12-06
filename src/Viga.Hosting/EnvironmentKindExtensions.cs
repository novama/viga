using Microsoft.Extensions.Hosting;

namespace Viga.Hosting;

/// <summary>
///     Tells the <see cref="EnvironmentKind" /> of an environment name, so code can check for production without listing
///     every name a team uses for it.
/// </summary>
/// <remarks>
///     Names are compared ignoring case and surrounding white space. <see cref="HostEnvironmentEnvExtensions.IsProduction" />
///     and its siblings accept only the full names (<c>Production</c>); these accept the short ones of Novutils 1.x too.
/// </remarks>
/// <example>
///     <code>
///     if (builder.Environment.Kind is EnvironmentKind.Production or EnvironmentKind.Acceptance) { ... }
///     </code>
/// </example>
public static class EnvironmentKindExtensions
{
    extension(EnvironmentKind)
    {
        /// <summary>
        ///     Gets the kind of an environment name.
        /// </summary>
        /// <param name="name">The environment name, such as <c>Prod</c>.</param>
        /// <returns>The kind, or <see cref="EnvironmentKind.Other" /> for a name that is none of the known ones.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="name" /> is null.</exception>
        public static EnvironmentKind FromName(string name)
        {
            ArgumentNullException.ThrowIfNull(name);
            var trimmed = name.Trim();
            if (trimmed.StartsWith("QA", StringComparison.OrdinalIgnoreCase))
            {
                return EnvironmentKind.Testing;
            }

            return trimmed.ToUpperInvariant() switch
            {
                "DEVELOPMENT" or "DEV" => EnvironmentKind.Development,
                "TESTING" => EnvironmentKind.Testing,
                "STAGING" or "STG" => EnvironmentKind.Staging,
                "UAT" => EnvironmentKind.Acceptance,
                "PRODUCTION" or "PROD" => EnvironmentKind.Production,
                _ => EnvironmentKind.Other,
            };
        }
    }

    extension(IHostEnvironment environment)
    {
        /// <summary>
        ///     Gets the kind of the environment, from its <see cref="IHostEnvironment.EnvironmentName" />.
        /// </summary>
        /// <exception cref="ArgumentNullException">The environment is null.</exception>
        public EnvironmentKind Kind
        {
            get
            {
                ArgumentNullException.ThrowIfNull(environment);
                return EnvironmentKind.FromName(environment.EnvironmentName ?? string.Empty);
            }
        }
    }
}
