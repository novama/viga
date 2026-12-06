using System.Text;
using System.Text.RegularExpressions;

namespace Viga.Logging.Redaction;

/// <summary>
///     Decides what is sensitive and replaces it: property names from <see cref="SensitiveDataSettings" />, and email
///     addresses, bearer tokens and card numbers in text. It depends on no logging library; the Serilog package applies
///     it to every log event.
/// </summary>
/// <remarks>
///     <para>
///         Names are compared ignoring case, underscores and hyphens. A value is always replaced whole, so no part of
///         it leaks.
///     </para>
///     <para>
///         Card numbers are 13 to 19 digits, together or in the groups printed on cards (4-4-4-4 or 4-6-5, separated
///         by spaces or hyphens), that pass the Luhn check, so most other long numbers are kept. The patterns run
///         without backtracking, in time linear in the length of the text, as log text is not trusted.
///     </para>
///     <para>Null arguments are rejected with <see cref="ArgumentNullException" />. The redactor is thread safe.</para>
/// </remarks>
public sealed class SensitiveValueRedactor
{
    private const RegexOptions PatternOptions =
        RegexOptions.NonBacktracking | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;

    private static readonly Regex Emails = new(@"\b[A-Z0-9._%+\-]+@[A-Z0-9.\-]+\.[A-Z]{2,}\b", PatternOptions);

    private static readonly Regex BearerTokens = new(@"(?<scheme>\bBearer\s+)[A-Z0-9\-._~+/]+=*", PatternOptions);

    private static readonly Regex CardNumbers = new(
        @"\b(?:\d{4}[ \-]){3}\d{4}\b|\b\d{4}[ \-]\d{6}[ \-]\d{5}\b|\b\d{13,19}\b", PatternOptions);

    private readonly HashSet<string> _names = new(StringComparer.OrdinalIgnoreCase);
    private readonly bool _redactPatterns;

    /// <summary>
    ///     Initializes a new instance of the <see cref="SensitiveValueRedactor" /> class from settings. Later changes to
    ///     the settings do not affect it.
    /// </summary>
    /// <param name="settings">
    ///     The names to redact, the redaction text and whether to search text for patterns. Whether redaction is
    ///     <see cref="SensitiveDataSettings.Enabled" /> is for the caller to decide.
    /// </param>
    /// <exception cref="ArgumentNullException"><paramref name="settings" /> is null.</exception>
    public SensitiveValueRedactor(SensitiveDataSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var names = settings.UseDefaultPropertyNames
            ? SensitiveDataSettings.DefaultPropertyNames.Concat(settings.PropertyNamesToRedact)
            : settings.PropertyNamesToRedact;
        foreach (var name in names.Select(Normalize))
        {
            if (!string.IsNullOrWhiteSpace(name))
            {
                _names.Add(name);
            }
        }

        RedactionText = string.IsNullOrWhiteSpace(settings.RedactionText)
            ? SensitiveDataSettings.DefaultRedactionText
            : settings.RedactionText;
        _redactPatterns = settings.EnablePatternRedactionInStrings;
    }

    /// <summary>
    ///     Gets the text that replaces a redacted value.
    /// </summary>
    public string RedactionText { get; }

    /// <summary>
    ///     Tells whether a property with this name holds sensitive data.
    /// </summary>
    /// <param name="name">The property name.</param>
    /// <returns>Whether the name is one of the names to redact, ignoring case, underscores and hyphens.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="name" /> is null.</exception>
    public bool IsSensitivePropertyName(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        return _names.Contains(Normalize(name));
    }

    /// <summary>
    ///     Replaces the email addresses, bearer tokens and card numbers in a text, unless pattern redaction is off.
    /// </summary>
    /// <param name="value">The text.</param>
    /// <returns>The text with each match replaced with <see cref="RedactionText" />; for a bearer token, only the token.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="value" /> is null.</exception>
    public string RedactString(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        if (!_redactPatterns || value.Length == 0)
        {
            return value;
        }

        var redacted = BearerTokens.Replace(value, match => match.Groups["scheme"].Value + RedactionText);
        redacted = Emails.Replace(redacted, RedactionText);
        return CardNumbers.Replace(redacted, match => PassesLuhnCheck(match.ValueSpan) ? RedactionText : match.Value);
    }

    private static string Normalize(string name)
    {
        var builder = new StringBuilder(name.Length);
        foreach (var c in name)
        {
            if (c is not ('_' or '-'))
            {
                builder.Append(c);
            }
        }

        return builder.ToString();
    }

    private static bool PassesLuhnCheck(ReadOnlySpan<char> number)
    {
        var sum = 0;
        var doubled = false;
        for (var i = number.Length - 1; i >= 0; i--)
        {
            if (!char.IsAsciiDigit(number[i]))
            {
                continue;
            }

            var digit = number[i] - '0';
            if (doubled)
            {
                digit *= 2;
                if (digit > 9)
                {
                    digit -= 9;
                }
            }

            sum += digit;
            doubled = !doubled;
        }

        return sum % 10 == 0;
    }
}
