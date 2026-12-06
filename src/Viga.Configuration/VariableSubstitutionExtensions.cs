using Microsoft.Extensions.Configuration;

namespace Viga.Configuration;

/// <summary>
///     Substitutes <c>${NAME}</c> and <c>${NAME:-default}</c> in configuration values.
/// </summary>
/// <remarks>
///     <para>
///         Values are substituted after each source has read them, so a variable that contains quotes, backslashes or
///         JSON never changes the structure of a file. A name refers first to a key of the same source (with
///         <c>__</c> or <c>:</c> between sections), then to an environment variable. The default is used when the
///         variable is unset or empty; <c>$${</c> writes a literal <c>${</c>.
///     </para>
///     <para>
///         A variable without a value or default, a <c>${</c> without its <c>}</c>, or a key that refers to itself
///         throws <see cref="ConfigurationException" /> when the configuration is built. After a source reloads, the
///         same errors are thrown when the value is read.
///     </para>
/// </remarks>
/// <example>
///     <code>
///     // appsettings.json: { "Database": { "Password": "${DB_PASSWORD}", "Host": "${DB_HOST:-localhost}" } }
///     builder.Configuration.AddJsonFile("creds.json", optional: true).SubstituteVariables();
///     </code>
/// </example>
public static class VariableSubstitutionExtensions
{
    extension(IConfigurationBuilder builder)
    {
        /// <summary>
        ///     Substitutes variables in the values of every source added so far, from environment variables.
        /// </summary>
        /// <returns>The builder, for chaining.</returns>
        /// <remarks>Sources added later are not substituted; call it again after them if needed.</remarks>
        /// <exception cref="ArgumentNullException">The builder is null.</exception>
        public IConfigurationBuilder SubstituteVariables() =>
            builder.SubstituteVariables(Environment.GetEnvironmentVariable);

        /// <summary>
        ///     Substitutes variables in the values of every source added so far, from a lookup.
        /// </summary>
        /// <param name="variables">Gives the value of a variable, or null when it has none.</param>
        /// <returns>The builder, for chaining.</returns>
        /// <remarks>
        ///     Sources added later are not substituted, and a source already substituted keeps its lookup. Key/value
        ///     files are already substituted from environment variables.
        /// </remarks>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        public IConfigurationBuilder SubstituteVariables(Func<string, string?> variables)
        {
            ArgumentNullException.ThrowIfNull(builder);
            ArgumentNullException.ThrowIfNull(variables);
            for (var i = 0; i < builder.Sources.Count; i++)
            {
                if (builder.Sources[i] is not VariableSubstitutionSource)
                {
                    builder.Sources[i] = new VariableSubstitutionSource(builder.Sources[i], variables);
                }
            }

            return builder;
        }
    }
}
