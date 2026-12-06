using Microsoft.Extensions.Configuration;

namespace Viga.Configuration;

/// <summary>
///     Adds key/value files (<c>KEY=value</c> lines, as in <c>.env</c> files) to a configuration.
/// </summary>
/// <remarks>
///     <para>The format:</para>
///     <list type="bullet">
///         <item>Empty lines and lines that start with <c>#</c> are skipped; an <c>export </c> prefix is ignored.</item>
///         <item>
///             <c>__</c> or <c>:</c> in a key separates sections, as in environment variable names:
///             <c>Database__Host=db</c> sets <c>Database:Host</c>. Keys ignore case; a repeated key keeps its last value.
///         </item>
///         <item>
///             An unquoted value is trimmed and ends at a <c>#</c> that follows a space, so <c>ab#cd</c> is kept whole.
///             <c>\n</c>, <c>\r</c>, <c>\t</c> and <c>\\</c> are escapes, so write a Windows path with <c>\\</c>.
///         </item>
///         <item>
///             A value in single or double quotes keeps its spaces and can span lines; <c>\"</c> and <c>\'</c> are also
///             escapes there. Only a comment can follow the closing quote.
///         </item>
///         <item>
///             Values are substituted as by <see cref="VariableSubstitutionExtensions.SubstituteVariables(IConfigurationBuilder)" />:
///             <c>${NAME}</c> refers to another key of the file, or else to an environment variable.
///         </item>
///     </list>
///     <para>
///         A line without <c>=</c> or key, a quote without its closing quote, or text after a closing quote is an error.
///         Errors in the file are thrown as <see cref="InvalidDataException" />, as for JSON files, with a
///         <see cref="ConfigurationException" /> naming the line as inner exception.
///     </para>
/// </remarks>
/// <example>
///     <code>
///     # creds.env
///     export Database__Password="p#ss \"quoted\""
///     Database__Url=postgres://${Database__Host:-localhost}/app
///     </code>
/// </example>
public static class KeyValueFileConfigurationExtensions
{
    extension(IConfigurationBuilder builder)
    {
        /// <summary>
        ///     Adds a key/value file that must exist.
        /// </summary>
        /// <param name="path">The path of the file, relative to the base path of the builder.</param>
        /// <returns>The builder, for chaining.</returns>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        /// <exception cref="ArgumentException"><paramref name="path" /> is empty.</exception>
        public IConfigurationBuilder AddKeyValueFile(string path) =>
            builder.AddKeyValueFile(path, optional: false, reloadOnChange: false);

        /// <summary>
        ///     Adds a key/value file.
        /// </summary>
        /// <param name="path">The path of the file, relative to the base path of the builder.</param>
        /// <param name="optional">Whether the file may be missing.</param>
        /// <returns>The builder, for chaining.</returns>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        /// <exception cref="ArgumentException"><paramref name="path" /> is empty.</exception>
        public IConfigurationBuilder AddKeyValueFile(string path, bool optional) =>
            builder.AddKeyValueFile(path, optional, reloadOnChange: false);

        /// <summary>
        ///     Adds a key/value file.
        /// </summary>
        /// <param name="path">The path of the file, relative to the base path of the builder.</param>
        /// <param name="optional">Whether the file may be missing.</param>
        /// <param name="reloadOnChange">Whether the configuration reloads when the file changes.</param>
        /// <returns>The builder, for chaining.</returns>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        /// <exception cref="ArgumentException"><paramref name="path" /> is empty.</exception>
        public IConfigurationBuilder AddKeyValueFile(string path, bool optional, bool reloadOnChange)
        {
            ArgumentException.ThrowIfNullOrEmpty(path);
            return builder.AddKeyValueFile(source =>
            {
                source.Path = path;
                source.Optional = optional;
                source.ReloadOnChange = reloadOnChange;
                source.ResolveFileProvider();
            });
        }

        /// <summary>
        ///     Adds a key/value file configured by the caller, for example with its own file provider.
        /// </summary>
        /// <param name="configureSource">Sets the path and other properties of the source.</param>
        /// <returns>The builder, for chaining.</returns>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        public IConfigurationBuilder AddKeyValueFile(Action<KeyValueFileConfigurationSource> configureSource)
        {
            ArgumentNullException.ThrowIfNull(builder);
            ArgumentNullException.ThrowIfNull(configureSource);
            var source = new KeyValueFileConfigurationSource();
            configureSource(source);
            return builder.Add(new VariableSubstitutionSource(source, Environment.GetEnvironmentVariable));
        }
    }
}
