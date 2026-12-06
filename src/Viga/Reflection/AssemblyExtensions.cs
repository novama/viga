using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Resources;
using System.Runtime.InteropServices;
using System.Runtime.Loader;
using System.Xml;

namespace Viga.Reflection;

/// <summary>
///     Extension members for <see cref="Assembly" />: the common metadata attributes as properties,
///     embedded resources and reference loading.
/// </summary>
/// <remarks>
///     Text properties return an empty string when the attribute is missing. Attributes not covered here
///     can be read with <see cref="CustomAttributeExtensions.GetCustomAttribute{T}(Assembly)" />.
/// </remarks>
public static class AssemblyExtensions
{
    /// <param name="assembly">The assembly.</param>
    extension(Assembly assembly)
    {
        /// <summary>Gets the <see cref="AssemblyTitleAttribute" /> value.</summary>
        /// <exception cref="ArgumentNullException">The assembly is null.</exception>
        public string Title => Read<AssemblyTitleAttribute>(assembly, attribute => attribute.Title);

        /// <summary>Gets the <see cref="AssemblyDescriptionAttribute" /> value.</summary>
        /// <exception cref="ArgumentNullException">The assembly is null.</exception>
        public string Description => Read<AssemblyDescriptionAttribute>(assembly, attribute => attribute.Description);

        /// <summary>Gets the <see cref="AssemblyCompanyAttribute" /> value.</summary>
        /// <exception cref="ArgumentNullException">The assembly is null.</exception>
        public string Company => Read<AssemblyCompanyAttribute>(assembly, attribute => attribute.Company);

        /// <summary>Gets the <see cref="AssemblyProductAttribute" /> value.</summary>
        /// <exception cref="ArgumentNullException">The assembly is null.</exception>
        public string Product => Read<AssemblyProductAttribute>(assembly, attribute => attribute.Product);

        /// <summary>Gets the <see cref="AssemblyCopyrightAttribute" /> value.</summary>
        /// <exception cref="ArgumentNullException">The assembly is null.</exception>
        public string Copyright => Read<AssemblyCopyrightAttribute>(assembly, attribute => attribute.Copyright);

        /// <summary>Gets the <see cref="AssemblyTrademarkAttribute" /> value.</summary>
        /// <exception cref="ArgumentNullException">The assembly is null.</exception>
        public string Trademark => Read<AssemblyTrademarkAttribute>(assembly, attribute => attribute.Trademark);

        /// <summary>Gets the <see cref="AssemblyConfigurationAttribute" /> value, such as <c>Release</c>.</summary>
        /// <exception cref="ArgumentNullException">The assembly is null.</exception>
        public string Configuration =>
            Read<AssemblyConfigurationAttribute>(assembly, attribute => attribute.Configuration);

        /// <summary>Gets the <see cref="AssemblyFileVersionAttribute" /> value, such as <c>1.2.0.0</c>.</summary>
        /// <exception cref="ArgumentNullException">The assembly is null.</exception>
        public string FileVersion => Read<AssemblyFileVersionAttribute>(assembly, attribute => attribute.Version);

        /// <summary>
        ///     Gets the <see cref="AssemblyInformationalVersionAttribute" /> value, such as
        ///     <c>1.2.0-beta.1+5f3e9a1</c> (the part after <c>+</c> is build metadata, usually the commit).
        /// </summary>
        /// <exception cref="ArgumentNullException">The assembly is null.</exception>
        public string InformationalVersion =>
            Read<AssemblyInformationalVersionAttribute>(assembly, attribute => attribute.InformationalVersion);

        /// <summary>
        ///     Gets the version to show to people: the informational version without its build metadata
        ///     (<c>1.2.0-beta.1</c>), or the first three parts of the assembly version when there is no
        ///     informational version.
        /// </summary>
        /// <exception cref="ArgumentNullException">The assembly is null.</exception>
        public string SemanticVersion
        {
            get
            {
                var informational = assembly.InformationalVersion;
                if (informational.Length > 0)
                {
                    var metadata = informational.IndexOf('+', StringComparison.Ordinal);
                    return metadata < 0 ? informational : informational[..metadata];
                }

                return assembly.GetName().Version?.ToString(3) ?? string.Empty;
            }
        }

        /// <summary>
        ///     Gets the culture of the neutral resources (<see cref="NeutralResourcesLanguageAttribute" />, the
        ///     <c>NeutralLanguage</c> project property). Not to be confused with the assembly's own culture.
        /// </summary>
        /// <exception cref="ArgumentNullException">The assembly is null.</exception>
        public string NeutralResourcesLanguage =>
            Read<NeutralResourcesLanguageAttribute>(assembly, attribute => attribute.CultureName);

        /// <summary>Gets the COM type library ID (<see cref="GuidAttribute" /> value), the <c>Guid</c> of Novutils 1.x.</summary>
        /// <exception cref="ArgumentNullException">The assembly is null.</exception>
        public string TypeLibraryId => Read<GuidAttribute>(assembly, attribute => attribute.Value);

        /// <summary>Gets whether the assembly is marked <see cref="ComVisibleAttribute" /> <see langword="true" />.</summary>
        /// <exception cref="ArgumentNullException">The assembly is null.</exception>
        public bool ComVisible
        {
            get
            {
                ArgumentNullException.ThrowIfNull(assembly);

                return assembly.GetCustomAttribute<ComVisibleAttribute>()?.Value ?? false;
            }
        }

        /// <summary>Gets whether the assembly is marked <see cref="CLSCompliantAttribute" /> <see langword="true" />.</summary>
        /// <exception cref="ArgumentNullException">The assembly is null.</exception>
        public bool ClsCompliant
        {
            get
            {
                ArgumentNullException.ThrowIfNull(assembly);

                return assembly.GetCustomAttribute<CLSCompliantAttribute>()?.IsCompliant ?? false;
            }
        }

        /// <summary>
        ///     Gets when the assembly file was last written, in UTC. This is the file timestamp, not the build
        ///     time: copying, extracting a package or a container layer can change it.
        /// </summary>
        /// <value>The timestamp, or <see langword="null" /> when the assembly has no file (dynamic or single-file).</value>
        /// <exception cref="ArgumentNullException">The assembly is null.</exception>
        public DateTime? FileLastWriteTimeUtc
        {
            get
            {
                ArgumentNullException.ThrowIfNull(assembly);

                var location = GetLocation(assembly);
                return location.Length > 0 && File.Exists(location) ? File.GetLastWriteTimeUtc(location) : null;
            }
        }

        /// <summary>
        ///     Gets the main metadata as name/value pairs, for diagnostics and "about" screens. Keys: Full Name,
        ///     Name, Version, File Version, Informational Version, Image Runtime Version, Location, Title,
        ///     Description, Company, Product, Copyright, Trademark, Configuration, Neutral Resources Language,
        ///     Type Library Id, Com Visible, CLS Compliant.
        /// </summary>
        /// <returns>
        ///     The values in that order; missing attributes have empty values, and so do Location and Image
        ///     Runtime Version for dynamic assemblies; Location is also empty in single-file applications.
        /// </returns>
        /// <exception cref="ArgumentNullException">The assembly is null.</exception>
        public IReadOnlyDictionary<string, string> GetAttributes()
        {
            ArgumentNullException.ThrowIfNull(assembly);

            var name = assembly.GetName();
            return new Dictionary<string, string>
            {
                ["Full Name"] = assembly.FullName ?? string.Empty,
                ["Name"] = name.Name ?? string.Empty,
                ["Version"] = name.Version?.ToString() ?? string.Empty,
                ["File Version"] = assembly.FileVersion,
                ["Informational Version"] = assembly.InformationalVersion,
                ["Image Runtime Version"] = assembly.IsDynamic ? string.Empty : assembly.ImageRuntimeVersion,
                ["Location"] = GetLocation(assembly),
                ["Title"] = assembly.Title,
                ["Description"] = assembly.Description,
                ["Company"] = assembly.Company,
                ["Product"] = assembly.Product,
                ["Copyright"] = assembly.Copyright,
                ["Trademark"] = assembly.Trademark,
                ["Configuration"] = assembly.Configuration,
                ["Neutral Resources Language"] = assembly.NeutralResourcesLanguage,
                ["Type Library Id"] = assembly.TypeLibraryId,
                ["Com Visible"] = assembly.ComVisible.ToString(),
                ["CLS Compliant"] = assembly.ClsCompliant.ToString(),
            };
        }

        /// <summary>
        ///     Opens an embedded resource by its full manifest name (<c>MyLib.Data.cities.json</c>) or by the name
        ///     relative to the assembly name (<c>Data.cities.json</c>); the full name is tried first.
        /// </summary>
        /// <param name="resourceName">The full or relative resource name.</param>
        /// <returns>
        ///     The resource stream (the caller disposes it), or <see langword="null" /> if there is no such resource
        ///     (a dynamic assembly has none).
        /// </returns>
        /// <exception cref="ArgumentNullException">The assembly is null.</exception>
        /// <exception cref="ArgumentException"><paramref name="resourceName" /> is null, empty or contains a NUL character.</exception>
        public Stream? GetEmbeddedResource(string resourceName)
        {
            ArgumentNullException.ThrowIfNull(assembly);
            ArgumentException.ThrowIfNullOrEmpty(resourceName);
            if (resourceName.Contains('\0', StringComparison.Ordinal))
            {
                throw new ArgumentException("The resource name contains a NUL character.", nameof(resourceName));
            }

            if (assembly.IsDynamic)
            {
                return null; // AssemblyBuilder throws NotSupportedException instead of reporting no resources.
            }

            return assembly.GetManifestResourceStream(resourceName)
                   ?? assembly.GetManifestResourceStream($"{assembly.GetName().Name}.{resourceName}");
        }

        /// <summary>
        ///     Loads an embedded XML resource (see <see cref="GetEmbeddedResource(Assembly, string)" /> for the
        ///     name). DTDs are rejected, so the document cannot pull in external entities.
        /// </summary>
        /// <param name="resourceName">The full or relative resource name.</param>
        /// <returns>The document, or <see langword="null" /> if there is no such resource.</returns>
        /// <exception cref="ArgumentNullException">The assembly is null.</exception>
        /// <exception cref="ArgumentException"><paramref name="resourceName" /> is null, empty or contains a NUL character.</exception>
        /// <exception cref="XmlException">The resource is not valid XML or contains a DTD.</exception>
        public XmlDocument? GetEmbeddedXml(string resourceName)
        {
            using var stream = assembly.GetEmbeddedResource(resourceName);
            if (stream is null)
            {
                return null;
            }

            var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null };
            using var reader = XmlReader.Create(stream, settings);
            var document = new XmlDocument { XmlResolver = null };
            document.Load(reader);
            return document;
        }

        /// <summary>
        ///     Loads every assembly this assembly references, recursively, to find missing dependencies early
        ///     (for example at startup). See <see cref="TryLoadAllReferences(Assembly, out Exception)" />.
        /// </summary>
        /// <returns><see langword="true" /> if every reference loaded.</returns>
        /// <exception cref="ArgumentNullException">The assembly is null.</exception>
        public bool TryLoadAllReferences()
        {
            return assembly.TryLoadAllReferences(out _);
        }

        /// <summary>
        ///     Loads every assembly this assembly references, recursively, to find missing dependencies early
        ///     (for example at startup). Stops at the first reference that cannot be loaded.
        /// </summary>
        /// <remarks>
        ///     The whole dependency closure, framework assemblies included, is loaded and stays loaded (tens
        ///     of milliseconds for a typical application). References are resolved in the
        ///     <see cref="AssemblyLoadContext" /> of the assembly that declares them. An assembly loaded with
        ///     <see cref="Assembly.LoadFrom(string)" /> may report its own dependencies as missing, because
        ///     <c>LoadFrom</c> finds them only for calls made from that assembly.
        /// </remarks>
        /// <param name="error">
        ///     The load error (<see cref="FileNotFoundException" />, <see cref="FileLoadException" /> or
        ///     <see cref="BadImageFormatException" />, naming the assembly), or <see langword="null" /> on success.
        /// </param>
        /// <returns><see langword="true" /> if every reference loaded.</returns>
        /// <exception cref="ArgumentNullException">The assembly is null.</exception>
        public bool TryLoadAllReferences([NotNullWhen(false)] out Exception? error)
        {
            ArgumentNullException.ThrowIfNull(assembly);

            // Track what was checked, not what was loaded: an assembly that is already loaded can still
            // reference one that is missing, so its references must be walked too. Assembly.Load returns
            // an already loaded assembly without loading it again.
            var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { assembly.GetName().FullName };
            var pending = new Stack<Assembly>([assembly]);
            while (pending.Count > 0)
            {
                var current = pending.Pop();

                // Resolve in the context that loaded the assembly (a plugin's own AssemblyLoadContext), not
                // in the one that loaded Viga, or the plugin's private dependencies look missing.
                var context = AssemblyLoadContext.GetLoadContext(current) ?? AssemblyLoadContext.Default;
                foreach (var reference in current.GetReferencedAssemblies())
                {
                    if (!visited.Add(reference.FullName))
                    {
                        continue;
                    }

                    try
                    {
                        pending.Push(context.LoadFromAssemblyName(reference));
                    }
                    catch (Exception exception) when (exception is FileNotFoundException or FileLoadException
                                                          or BadImageFormatException)
                    {
                        error = exception;
                        return false;
                    }
                }
            }

            error = null;
            return true;
        }
    }

    private static string Read<TAttribute>(Assembly assembly, Func<TAttribute, string?> value)
        where TAttribute : Attribute
    {
        ArgumentNullException.ThrowIfNull(assembly);

        return assembly.GetCustomAttribute<TAttribute>() is { } attribute ? value(attribute) ?? string.Empty : string.Empty;
    }

    private static string GetLocation(Assembly assembly)
    {
        return assembly.IsDynamic ? string.Empty : assembly.Location;
    }
}
