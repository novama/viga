using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Primitives;

namespace Viga.Configuration;

// Substitutes variables in the values of another provider when they are read, so a file that reloads is substituted
// again. Load reads every value once, so a missing variable stops the application at startup.
internal sealed class VariableSubstitutionProvider(IConfigurationProvider inner, Func<string, string?> environment)
    : IConfigurationProvider, IDisposable
{
    public bool TryGet(string key, out string? value)
    {
        if (!inner.TryGet(key, out var raw))
        {
            value = null;
            return false;
        }

        value = Expand(key, raw, visiting: null);
        return true;
    }

    public void Set(string key, string? value) => inner.Set(key, value);

    public IChangeToken GetReloadToken() => inner.GetReloadToken();

    public void Load()
    {
        inner.Load();
        foreach (var key in Keys(parentPath: null))
        {
            TryGet(key, out _);
        }
    }

    public IEnumerable<string> GetChildKeys(IEnumerable<string> earlierKeys, string? parentPath) =>
        inner.GetChildKeys(earlierKeys, parentPath);

    public void Dispose() => (inner as IDisposable)?.Dispose();

    public override string ToString() => $"{inner} with variables";

    private string? Expand(string key, string? raw, HashSet<string>? visiting)
    {
        if (raw is null || !raw.Contains('$', StringComparison.Ordinal))
        {
            return raw;
        }

        visiting ??= new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (!visiting.Add(key))
        {
            throw new ConfigurationException($"Configuration key '{key}' refers to itself through its variables.");
        }

        try
        {
            return VariableTemplate.Expand(raw, key, name => Lookup(name, visiting));
        }
        finally
        {
            visiting.Remove(key);
        }
    }

    // A key of the same source first (__ separates sections, as in environment variable names), then the environment.
    private string? Lookup(string name, HashSet<string> visiting)
    {
        var key = name.Replace("__", ConfigurationPath.KeyDelimiter, StringComparison.Ordinal);
        return inner.TryGet(key, out var raw) ? Expand(key, raw, visiting) : environment(name);
    }

    // A provider lists a child once per key under it; Distinct reads each value once.
    private IEnumerable<string> Keys(string? parentPath)
    {
        foreach (var child in inner.GetChildKeys([], parentPath).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var path = parentPath is null ? child : ConfigurationPath.Combine(parentPath, child);
            yield return path;
            foreach (var descendant in Keys(path))
            {
                yield return descendant;
            }
        }
    }
}
