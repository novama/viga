namespace Viga.Text;

/// <summary>
///     Standard names of text encodings, as accepted by <see cref="System.Text.Encoding.GetEncoding(string)" />
///     and used in <c>charset</c> parameters.
/// </summary>
public static class EncodingNames
{
    /// <summary>
    ///     UTF-8: 1 to 4 bytes per character, backward compatible with ASCII. The default for web and files.
    /// </summary>
    public const string Utf8 = "utf-8";

    /// <summary>
    ///     UTF-16: 2 or 4 bytes per character; the in-memory representation of .NET strings.
    /// </summary>
    public const string Utf16 = "utf-16";

    /// <summary>
    ///     UTF-32: exactly 4 bytes per character.
    /// </summary>
    public const string Utf32 = "utf-32";

    /// <summary>
    ///     "unicode", which .NET maps to UTF-16 little endian.
    /// </summary>
    public const string Unicode = "unicode";

    /// <summary>
    ///     ASCII: 1 byte per character, 128 characters only.
    /// </summary>
    public const string Ascii = "ascii";
}
