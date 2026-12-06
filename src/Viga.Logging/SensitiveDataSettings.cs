namespace Viga.Logging;

/// <summary>
///     Settings that keep sensitive data out of the logs: values of properties with sensitive names, and email
///     addresses, bearer tokens and card numbers found in text.
/// </summary>
/// <remarks>
///     Names are compared ignoring case, underscores and hyphens, so <c>apiKey</c>, <c>api_key</c> and <c>API-KEY</c>
///     match. The text of an exception is not redacted: keep secrets out of exception messages.
/// </remarks>
public sealed class SensitiveDataSettings
{
    /// <summary>
    ///     The text that replaces a redacted value when <see cref="RedactionText" /> is empty.
    /// </summary>
    public const string DefaultRedactionText = "***REDACTED***";

    /// <summary>
    ///     Gets the property names redacted when <see cref="UseDefaultPropertyNames" /> is set: passwords, tokens,
    ///     secrets, keys, card data, bank account numbers, session cookies, headers and national identity numbers.
    /// </summary>
    public static IReadOnlyList<string> DefaultPropertyNames { get; } =
    [
        "authorization", "apiKey", "secret", "clientSecret", "privateKey", "connectionString",
        "creditCard", "creditCardNumber", "cardNumber", "pan", "cvv", "cvc",
        "headers", "requestHeaders", "responseHeaders",
        "iban", "swift",
        "password", "pwd", "pass", "passphrase",
        "sessionId", "cookie", "cookies", "set-cookie",
        "ssn", "sin",
        "token", "access_token", "refresh_token",
    ];

    /// <summary>
    ///     Gets or sets whether sensitive data is redacted. The default is <see langword="true" />.
    /// </summary>
    public bool Enabled { get; set; } = true;

    /// <summary>
    ///     Gets or sets the text that replaces a redacted value. The default is <see cref="DefaultRedactionText" />.
    /// </summary>
    public string RedactionText { get; set; } = DefaultRedactionText;

    /// <summary>
    ///     Gets or sets whether the names in <see cref="DefaultPropertyNames" /> are redacted. The default is
    ///     <see langword="true" />; set it to <see langword="false" /> to redact only <see cref="PropertyNamesToRedact" />.
    /// </summary>
    public bool UseDefaultPropertyNames { get; set; } = true;

    /// <summary>
    ///     Gets or sets more property names to redact, besides the default ones. Empty by default.
    /// </summary>
    /// <remarks>
    ///     The configuration binder adds the configured names to this list and never removes any, which is why the
    ///     default names are not in it: <see cref="UseDefaultPropertyNames" /> turns them off.
    /// </remarks>
    public List<string> PropertyNamesToRedact { get; set; } = [];

    /// <summary>
    ///     Gets or sets whether text is searched for email addresses, bearer tokens and card numbers that pass the Luhn
    ///     check, which are replaced. The default is <see langword="true" />.
    /// </summary>
    public bool EnablePatternRedactionInStrings { get; set; } = true;
}
