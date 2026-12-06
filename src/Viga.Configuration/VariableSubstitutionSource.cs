using Microsoft.Extensions.Configuration;

namespace Viga.Configuration;

internal sealed class VariableSubstitutionSource(IConfigurationSource inner, Func<string, string?> environment)
    : IConfigurationSource
{
    public IConfigurationProvider Build(IConfigurationBuilder builder) =>
        new VariableSubstitutionProvider(inner.Build(builder), environment);
}
