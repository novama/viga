using System.Text;

namespace Viga.Configuration;

// Expands ${NAME} and ${NAME:-default} in a configuration value; $${ writes a literal ${.
internal static class VariableTemplate
{
    public static string Expand(string text, string key, Func<string, string?> lookup)
    {
        var start = text.IndexOf('$', StringComparison.Ordinal);
        if (start < 0)
        {
            return text;
        }

        var builder = new StringBuilder(text.Length);
        var position = 0;
        while (start >= 0)
        {
            builder.Append(text, position, start - position);
            if (text.AsSpan(start).StartsWith("$${", StringComparison.Ordinal))
            {
                builder.Append("${");
                position = start + 3;
            }
            else if (text.AsSpan(start).StartsWith("${", StringComparison.Ordinal))
            {
                var end = text.IndexOf('}', start + 2);
                if (end < 0)
                {
                    throw new ConfigurationException(
                        $"The value of configuration key '{key}' has '${{' without a closing '}}'. Write '$${{' for a literal '${{'.");
                }

                builder.Append(Resolve(text.AsSpan(start + 2, end - start - 2), key, lookup));
                position = end + 1;
            }
            else
            {
                builder.Append('$');
                position = start + 1;
            }

            start = text.IndexOf('$', position);
        }

        builder.Append(text, position, text.Length - position);
        return builder.ToString();
    }

    private static string Resolve(ReadOnlySpan<char> body, string key, Func<string, string?> lookup)
    {
        var separator = body.IndexOf(":-", StringComparison.Ordinal);
        var name = (separator < 0 ? body : body[..separator]).Trim().ToString();
        if (name.Length == 0)
        {
            throw new ConfigurationException($"The value of configuration key '{key}' has a variable without a name.");
        }

        var value = lookup(name);
        if (!string.IsNullOrEmpty(value))
        {
            return value;
        }

        return separator >= 0
            ? body[(separator + 2)..].ToString()
            : throw new ConfigurationException(
                $"The variable '{name}' in configuration key '{key}' has no value. Set it, or give a default with " +
                $"'${{{name}:-default}}'.");
    }
}
