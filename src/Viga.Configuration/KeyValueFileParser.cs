using System.Text;
using Microsoft.Extensions.Configuration;

namespace Viga.Configuration;

// Reads KEY=value lines. See KeyValueFileConfigurationExtensions for the format.
internal static class KeyValueFileParser
{
    public static Dictionary<string, string?> Parse(TextReader reader)
    {
        var lines = new List<string>();
        while (reader.ReadLine() is { } line)
        {
            lines.Add(line);
        }

        var data = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        for (var index = 0; index < lines.Count; index++)
        {
            var content = lines[index].TrimStart();
            if (content.Length == 0 || content[0] == '#')
            {
                continue;
            }

            var number = index + 1;
            content = WithoutExport(content);
            var separator = content.IndexOf('=', StringComparison.Ordinal);
            if (separator < 0)
            {
                throw new ConfigurationException($"Line {number} has no '=' between a key and a value.");
            }

            var key = content[..separator].Trim();
            if (key.Length == 0)
            {
                throw new ConfigurationException($"Line {number} has no key before '='.");
            }

            var value = content[(separator + 1)..].TrimStart();
            data[key.Replace("__", ConfigurationPath.KeyDelimiter, StringComparison.Ordinal)] =
                value.Length > 0 && value[0] is '"' or '\''
                    ? ReadQuoted(lines, ref index, value, key)
                    : ReadUnquoted(value);
        }

        return data;
    }

    private static string WithoutExport(string content) =>
        content.StartsWith("export", StringComparison.Ordinal) && content.Length > 6 && char.IsWhiteSpace(content[6])
            ? content[6..].TrimStart()
            : content;

    // An unquoted value ends at a # that follows a space, so a # inside a password is kept.
    private static string ReadUnquoted(string value)
    {
        for (var i = 1; i < value.Length; i++)
        {
            if (value[i] == '#' && char.IsWhiteSpace(value[i - 1]))
            {
                value = value[..i];
                break;
            }
        }

        return Unescape(value.TrimEnd(), quote: null);
    }

    // A quoted value can span lines; the line ends after the closing quote or with a comment.
    private static string ReadQuoted(List<string> lines, ref int index, string value, string key)
    {
        var quote = value[0];
        var first = index + 1;
        var builder = new StringBuilder();
        var text = value[1..];
        while (true)
        {
            var end = ClosingQuote(text, quote);
            if (end >= 0)
            {
                builder.Append(text, 0, end);
                var rest = text[(end + 1)..].Trim();
                if (rest.Length > 0 && rest[0] != '#')
                {
                    throw new ConfigurationException($"Line {index + 1} has text after the closing quote of '{key}'.");
                }

                return Unescape(builder.ToString(), quote);
            }

            builder.Append(text).Append('\n');
            if (++index >= lines.Count)
            {
                throw new ConfigurationException($"The value of '{key}' on line {first} has no closing quote.");
            }

            text = lines[index];
        }
    }

    private static int ClosingQuote(string text, char quote)
    {
        for (var i = 0; i < text.Length; i++)
        {
            if (text[i] == '\\')
            {
                i++;
            }
            else if (text[i] == quote)
            {
                return i;
            }
        }

        return -1;
    }

    // \n, \r, \t and \\ everywhere; \" and \' inside quotes. Other backslashes are kept.
    private static string Unescape(string value, char? quote)
    {
        if (!value.Contains('\\', StringComparison.Ordinal))
        {
            return value;
        }

        var builder = new StringBuilder(value.Length);
        for (var i = 0; i < value.Length; i++)
        {
            var c = value[i];
            if (c != '\\' || i + 1 == value.Length)
            {
                builder.Append(c);
                continue;
            }

            var next = value[i + 1];
            char? unescaped = next switch
            {
                'n' => '\n',
                'r' => '\r',
                't' => '\t',
                '\\' => '\\',
                '"' or '\'' when quote is not null => next,
                _ => null,
            };
            if (unescaped is { } replacement)
            {
                builder.Append(replacement);
                i++;
            }
            else
            {
                builder.Append(c);
            }
        }

        return builder.ToString();
    }
}
