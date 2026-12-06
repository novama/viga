using Microsoft.Extensions.Configuration;

namespace Viga.Configuration;

/// <summary>
///     A key/value file (<c>KEY=value</c> lines, as in <c>.env</c> files) as a configuration source.
/// </summary>
/// <remarks>
///     Usually added with <see cref="KeyValueFileConfigurationExtensions.AddKeyValueFile(IConfigurationBuilder, string)" />,
///     which also substitutes its variables. The format is described there.
/// </remarks>
public sealed class KeyValueFileConfigurationSource : FileConfigurationSource
{
    /// <inheritdoc />
    public override IConfigurationProvider Build(IConfigurationBuilder builder)
    {
        EnsureDefaults(builder);
        return new KeyValueFileConfigurationProvider(this);
    }
}

internal sealed class KeyValueFileConfigurationProvider(KeyValueFileConfigurationSource source)
    : FileConfigurationProvider(source)
{
    public override void Load(Stream stream)
    {
        using var reader = new StreamReader(stream);
        Data = KeyValueFileParser.Parse(reader);
    }
}
