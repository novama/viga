using System.Buffers;
using System.Diagnostics.CodeAnalysis;
using System.Text;

namespace Viga.IO.Paths;

/// <summary>
///     Checks and cleans file names so that they are valid on Windows, macOS and Linux.
/// </summary>
/// <remarks>
///     <para>
///         The rules are those of Windows, the strictest of the three, applied on every operating system, so a
///         name that passes can be copied between systems and archives. A valid file name:
///     </para>
///     <list type="bullet">
///         <item>is not empty;</item>
///         <item>
///             has none of the characters <c>" * / : &lt; &gt; ? \ |</c>, no control character (U+0000 to U+001F) and
///             no unpaired surrogate (half of an emoji or other character outside the Basic Multilingual Plane, which
///             cannot be written in UTF-8);
///         </item>
///         <item>does not end with a dot or a space, so it is not <c>.</c> or <c>..</c> either;</item>
///         <item>
///             is not a reserved device name of Windows (CON, PRN, AUX, NUL, COM0 to COM9, LPT0 to LPT9 and the
///             superscript forms such as COM¹), with or without an extension, in any letter case;
///         </item>
///         <item>takes at most <see cref="MaxFileNameLength" /> bytes in UTF-8, the limit of Linux and macOS.</item>
///     </list>
///     <para>These methods check text only; they do not read the file system.</para>
/// </remarks>
public static class FileNameExtensions
{
    /// <summary>
    ///     The longest file name, in UTF-8 bytes, that Windows, macOS and Linux all accept.
    /// </summary>
    public const int MaxFileNameLength = 255;

    private static readonly SearchValues<char> InvalidCharacters = SearchValues.Create(
        "\"*/:<>?\\|" + new string([.. Enumerable.Range(0, 32).Select(code => (char)code)]));

    extension([NotNullWhen(true)] string? name)
    {
        /// <summary>
        ///     Determines whether the string is a file name that is valid on Windows, macOS and Linux.
        /// </summary>
        /// <returns>
        ///     <see langword="true" /> if the string follows the rules of <see cref="FileNameExtensions" />;
        ///     <see langword="false" /> if it does not or is null. A path with separators is not a file name.
        /// </returns>
        public bool IsValidFileName() =>
            name is { Length: > 0 }
            && IndexOfInvalid(name) < 0
            && !EndsWithDotOrSpace(name)
            && !IsReservedDeviceName(name)
            && Encoding.UTF8.GetByteCount(name) <= MaxFileNameLength;
    }

    extension(string name)
    {
        /// <summary>
        ///     Determines whether the string has a character that is not allowed in a file name.
        /// </summary>
        /// <returns>
        ///     <see langword="true" /> if the string has one of <c>" * / : &lt; &gt; ? \ |</c>, a control character or an
        ///     unpaired surrogate.
        /// </returns>
        /// <exception cref="ArgumentNullException">The string is null.</exception>
        public bool ContainsInvalidFileNameChars()
        {
            ArgumentNullException.ThrowIfNull(name);
            return IndexOfInvalid(name) >= 0;
        }

        /// <summary>
        ///     Removes the characters that are not allowed in a file name.
        /// </summary>
        /// <returns>The string without <c>" * / : &lt; &gt; ? \ |</c>, control characters and unpaired surrogates.</returns>
        /// <remarks>
        ///     Only characters are removed. The result can still be invalid, for example empty or ending with a
        ///     dot; use <see cref="ToValidFileName" /> for a name that is always valid.
        /// </remarks>
        /// <exception cref="ArgumentNullException">The string is null.</exception>
        public string RemoveInvalidFileNameChars()
        {
            ArgumentNullException.ThrowIfNull(name);
            if (IndexOfInvalid(name) < 0)
            {
                return name;
            }

            var builder = new StringBuilder(name.Length);
            for (var index = 0; index < name.Length; index++)
            {
                var width = ValidWidthAt(name, index);
                if (width > 0)
                {
                    builder.Append(name, index, width);
                    index += width - 1;
                }
            }

            return builder.ToString();
        }

        /// <summary>
        ///     Replaces the characters that are not allowed in a file name.
        /// </summary>
        /// <param name="replacement">The character to put in their place.</param>
        /// <returns>The string with each invalid character replaced.</returns>
        /// <remarks>
        ///     Only characters are replaced. The result can still be invalid, for example ending with a dot; use
        ///     <see cref="ToValidFileName" /> for a name that is always valid.
        /// </remarks>
        /// <exception cref="ArgumentNullException">The string is null.</exception>
        /// <exception cref="ArgumentException">
        ///     <paramref name="replacement" /> is itself not allowed in a file name, or is half of a surrogate pair.
        /// </exception>
        public string ReplaceInvalidFileNameChars(char replacement)
        {
            ArgumentNullException.ThrowIfNull(name);
            if (InvalidCharacters.Contains(replacement) || char.IsSurrogate(replacement))
            {
                throw new ArgumentException("The replacement is not allowed in a file name.", nameof(replacement));
            }

            return ReplaceInvalid(name, replacement);
        }

        /// <summary>
        ///     Turns the string into a file name that is valid on Windows, macOS and Linux.
        /// </summary>
        /// <param name="replacement">
        ///     The character that replaces invalid characters, and dots and spaces at the end. It cannot be a dot,
        ///     a space, half of a surrogate pair or a character that is not allowed in a file name; <c>_</c> is a common
        ///     choice.
        /// </param>
        /// <returns>
        ///     The string itself when it is already valid. Otherwise: invalid characters replaced, dots and spaces
        ///     at the end replaced, <paramref name="replacement" /> added in front of a reserved device name
        ///     (<c>CON.txt</c> becomes <c>_CON.txt</c>), and a name over <see cref="MaxFileNameLength" /> bytes
        ///     shortened, keeping the extension.
        /// </returns>
        /// <exception cref="ArgumentNullException">The string is null.</exception>
        /// <exception cref="ArgumentException">
        ///     The string is empty, or <paramref name="replacement" /> is a dot, a space or not allowed in a file name.
        /// </exception>
        public string ToValidFileName(char replacement)
        {
            ArgumentException.ThrowIfNullOrEmpty(name);
            ThrowIfInvalidReplacement(replacement);
            if (name.IsValidFileName())
            {
                return name;
            }

            var result = ReplaceTrailingDotsAndSpaces(ReplaceInvalid(name, replacement), replacement);

            // Shortening can leave a device name ("COM1x.txt" cut to "COM1.txt") and the prefix that fixes a device
            // name adds length, so repeat until both rules hold. A prefixed name cannot become a device name again,
            // so this ends after a few rounds.
            while (true)
            {
                if (IsReservedDeviceName(result))
                {
                    result = replacement + result;
                }

                if (Encoding.UTF8.GetByteCount(result) <= MaxFileNameLength)
                {
                    return result;
                }

                result = Shorten(result, replacement);
            }
        }
    }

    internal static void ThrowIfInvalidReplacement(char replacement)
    {
        if (InvalidCharacters.Contains(replacement) || char.IsSurrogate(replacement) || replacement is '.' or ' ')
        {
            throw new ArgumentException(
                "The replacement must be allowed in a file name and cannot be a dot, a space or half of a surrogate pair.",
                nameof(replacement));
        }
    }

    // The index of the first character that is not allowed: an invalid character or an unpaired surrogate.
    private static int IndexOfInvalid(string name)
    {
        var invalid = name.AsSpan().IndexOfAny(InvalidCharacters);
        var firstSurrogate = name.AsSpan().IndexOfAnyInRange((char)0xD800, (char)0xDFFF);
        if (firstSurrogate < 0 || (invalid >= 0 && invalid < firstSurrogate))
        {
            return invalid;
        }

        for (var index = firstSurrogate; index < name.Length && (invalid < 0 || index < invalid); index++)
        {
            var width = ValidWidthAt(name, index);
            if (width == 0)
            {
                return index;
            }

            index += width - 1;
        }

        return invalid;
    }

    // 1 or 2 (a surrogate pair) when the character at the index is allowed in a file name; 0 when it is not.
    private static int ValidWidthAt(string name, int index)
    {
        var character = name[index];
        if (char.IsHighSurrogate(character) && index + 1 < name.Length && char.IsLowSurrogate(name[index + 1]))
        {
            return 2;
        }

        return char.IsSurrogate(character) || InvalidCharacters.Contains(character) ? 0 : 1;
    }

    private static string ReplaceInvalid(string name, char replacement)
    {
        if (IndexOfInvalid(name) < 0)
        {
            return name;
        }

        var builder = new StringBuilder(name.Length);
        for (var index = 0; index < name.Length; index++)
        {
            var width = ValidWidthAt(name, index);
            if (width == 0)
            {
                builder.Append(replacement);
            }
            else
            {
                builder.Append(name, index, width);
                index += width - 1;
            }
        }

        return builder.ToString();
    }

    private static bool EndsWithDotOrSpace(string name) => name[^1] is '.' or ' ';

    private static string ReplaceTrailingDotsAndSpaces(string name, char replacement)
    {
        var end = name.Length;
        while (end > 0 && name[end - 1] is '.' or ' ')
        {
            end--;
        }

        return end == name.Length ? name : string.Concat(name.AsSpan(0, end), new string(replacement, name.Length - end));
    }

    // Windows treats these names as devices whatever the extension: "nul.txt" and "NUL .tar.gz" are NUL.
    private static bool IsReservedDeviceName(string name)
    {
        var dot = name.AsSpan().IndexOf('.');
        var stem = (dot < 0 ? name.AsSpan() : name.AsSpan(0, dot)).TrimEnd(' ');
        return stem.Length switch
        {
            3 => stem.Equals("CON", StringComparison.OrdinalIgnoreCase)
                 || stem.Equals("PRN", StringComparison.OrdinalIgnoreCase)
                 || stem.Equals("AUX", StringComparison.OrdinalIgnoreCase)
                 || stem.Equals("NUL", StringComparison.OrdinalIgnoreCase),
            4 => (stem[..3].Equals("COM", StringComparison.OrdinalIgnoreCase)
                  || stem[..3].Equals("LPT", StringComparison.OrdinalIgnoreCase))
                 && (char.IsAsciiDigit(stem[3]) || stem[3] is (char)0xB9 or (char)0xB2 or (char)0xB3),
            _ => false,
        };
    }

    // Cuts the name to MaxFileNameLength UTF-8 bytes on a character boundary, keeping a short extension.
    private static string Shorten(string name, char replacement)
    {
        var dot = name.AsSpan().LastIndexOf('.');
        var extension = dot > 0 ? name[dot..] : string.Empty;
        if (Encoding.UTF8.GetByteCount(extension) > MaxFileNameLength - 4)
        {
            extension = string.Empty;
        }

        var stem = name[..^extension.Length];
        var budget = MaxFileNameLength - Encoding.UTF8.GetByteCount(extension);
        var length = 0;
        var bytes = 0;
        while (length < stem.Length)
        {
            _ = Rune.DecodeFromUtf16(stem.AsSpan(length), out var rune, out var consumed);
            if (bytes + rune.Utf8SequenceLength > budget)
            {
                break;
            }

            bytes += rune.Utf8SequenceLength;
            length += consumed;
        }

        // Replacing a dot or a space at the new end with a longer character can go over the limit; cut further.
        while (true)
        {
            var result = ReplaceTrailingDotsAndSpaces(stem[..length] + extension, replacement);
            if (Encoding.UTF8.GetByteCount(result) <= MaxFileNameLength || length == 0)
            {
                return result;
            }

            length -= length >= 2 && char.IsLowSurrogate(stem[length - 1]) && char.IsHighSurrogate(stem[length - 2]) ? 2 : 1;
        }
    }
}
