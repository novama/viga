using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Viga.Text;

/// <summary>
///     Extension members for strings: validation, parsing, character filtering, casing, padding,
///     truncation and encoding helpers.
/// </summary>
/// <remarks>
///     Unless a member documents otherwise, a <see langword="null" /> string is treated as empty:
///     members that return text return <see cref="string.Empty" />, predicates return
///     <see langword="false" /> and searches return <c>-1</c>.
/// </remarks>
public static partial class StringExtensions
{
    private const int MaxMailAddressLength = 254;

    /// <summary>
    ///     Gets the words that <see cref="ParseAsBoolean(string)" /> interprets as <see langword="true" />
    ///     when no custom list is given (compared ordinally, ignoring case).
    /// </summary>
    public static IReadOnlyList<string> DefaultValuesInterpretedAsBooleanTrue { get; } =
    [
        "True", "Yes", "On", "Enable", "Active", "Checked", "1", "Positive", "Success", "Ok", "Accept", "Allow",
    ];

    /// <param name="value">The string to test; may be <see langword="null" />.</param>
    extension([NotNullWhen(true)] string? value)
    {
        /// <summary>
        ///     Indicates whether the string is neither <see langword="null" /> nor empty.
        /// </summary>
        /// <returns><see langword="true" /> if the string has at least one character.</returns>
        public bool IsNotNullOrEmpty()
        {
            return !string.IsNullOrEmpty(value);
        }

        /// <summary>
        ///     Indicates whether the string is not <see langword="null" />, not empty and not only white space.
        /// </summary>
        /// <returns><see langword="true" /> if the string has at least one non-white-space character.</returns>
        public bool IsNotNullOrWhiteSpace()
        {
            return !string.IsNullOrWhiteSpace(value);
        }
    }

    /// <param name="value">The string to process; <see langword="null" /> is treated as empty.</param>
    extension(string? value)
    {
        /// <summary>
        ///     Keeps only the ASCII digits of the string.
        /// </summary>
        /// <returns>The digits, in order; empty if there are none.</returns>
        public string ExtractDigits()
        {
            return value.ExtractDigits([]);
        }

        /// <summary>
        ///     Keeps only the ASCII digits of the string and the given extra characters (for example a
        ///     decimal point).
        /// </summary>
        /// <param name="alsoKeep">Characters to keep besides the digits.</param>
        /// <returns>The kept characters, in order; empty if there are none.</returns>
        public string ExtractDigits(ReadOnlySpan<char> alsoKeep)
        {
            if (string.IsNullOrEmpty(value))
            {
                return string.Empty;
            }

            var builder = new StringBuilder(value.Length);
            foreach (var character in value)
            {
                if (char.IsAsciiDigit(character) || alsoKeep.Contains(character))
                {
                    builder.Append(character);
                }
            }

            return builder.ToString();
        }

        /// <summary>
        ///     Extracts the ASCII digits of the string (see <see cref="ExtractDigits(string)" />) and parses
        ///     them as an integer. Signs and separators are ignored: <c>"ID-0042"</c> gives <c>42</c>.
        /// </summary>
        /// <param name="number">The parsed number, or zero when the method returns <see langword="false" />.</param>
        /// <returns><see langword="true" /> if there were digits and they fit in an <see cref="int" />.</returns>
        public bool TryExtractInteger(out int number)
        {
            return int.TryParse(value.ExtractDigits(), NumberStyles.None, CultureInfo.InvariantCulture, out number);
        }

        /// <summary>
        ///     Extracts the ASCII digits of the string plus <paramref name="alsoKeep" /> and parses the result
        ///     as a decimal number with the invariant culture (<c>.</c> is the decimal point, <c>,</c> the
        ///     group separator). <c>"Total: $1,234.50".TryExtractDecimal(".", out var n)</c> gives <c>1234.50</c>.
        /// </summary>
        /// <param name="alsoKeep">Characters to keep besides the digits, such as <c>.</c> or <c>-</c>.</param>
        /// <param name="number">The parsed number, or zero when the method returns <see langword="false" />.</param>
        /// <returns><see langword="true" /> if the kept characters form a valid number.</returns>
        public bool TryExtractDecimal(ReadOnlySpan<char> alsoKeep, out decimal number)
        {
            return decimal.TryParse(value.ExtractDigits(alsoKeep), NumberStyles.Number, CultureInfo.InvariantCulture,
                out number);
        }

        /// <summary>
        ///     Determines whether the string is a natural number written with ASCII digits only
        ///     (1, 2, 3...; leading zeros allowed, zero itself excluded).
        /// </summary>
        /// <returns><see langword="true" /> if the string is a natural number.</returns>
        public bool IsNaturalNumber()
        {
            if (string.IsNullOrEmpty(value))
            {
                return false;
            }

            var span = value.AsSpan();
            return !span.ContainsAnyExceptInRange('0', '9') && span.ContainsAnyInRange('1', '9');
        }

        /// <summary>
        ///     Determines whether the string is an integer written with ASCII digits and an optional leading
        ///     minus sign. Only the format is checked; the value may not fit in any numeric type.
        /// </summary>
        /// <returns><see langword="true" /> if the string is an integer.</returns>
        public bool IsIntegerNumber()
        {
            if (string.IsNullOrEmpty(value))
            {
                return false;
            }

            var digits = value[0] == '-' ? value.AsSpan(1) : value.AsSpan();
            return digits.Length > 0 && !digits.ContainsAnyExceptInRange('0', '9');
        }

        /// <summary>
        ///     Interprets the string as a boolean using
        ///     <see cref="DefaultValuesInterpretedAsBooleanTrue" />. See
        ///     <see cref="ParseAsBoolean(string, IEnumerable{string})" />.
        /// </summary>
        /// <returns>The interpreted value; <see langword="false" /> for anything not recognized.</returns>
        public bool ParseAsBoolean()
        {
            return value.ParseAsBoolean(DefaultValuesInterpretedAsBooleanTrue);
        }

        /// <summary>
        ///     Interprets the string as a boolean. Unlike <see cref="bool.Parse(string)" /> it never throws:
        ///     integers (ASCII digits with an optional sign, any length) are <see langword="true" /> when
        ///     non-zero, other numbers such as <c>"1.0"</c> are not recognized, <c>"true"</c>/<c>"false"</c>
        ///     parse as usual, and any of <paramref name="valuesInterpretedAsTrue" /> (ordinal, ignoring case) is
        ///     <see langword="true" />. The string is trimmed first.
        /// </summary>
        /// <param name="valuesInterpretedAsTrue">The words to interpret as <see langword="true" />.</param>
        /// <returns>The interpreted value; <see langword="false" /> for anything not recognized.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="valuesInterpretedAsTrue" /> is null.</exception>
        public bool ParseAsBoolean(IEnumerable<string> valuesInterpretedAsTrue)
        {
            ArgumentNullException.ThrowIfNull(valuesInterpretedAsTrue);

            if (string.IsNullOrWhiteSpace(value))
            {
                return false;
            }

            var text = value.Trim();
            var digits = text[0] is '-' or '+' ? text.AsSpan(1) : text.AsSpan();
            if (digits.Length > 0 && !digits.ContainsAnyExceptInRange('0', '9'))
            {
                // Any length: "10000000000" is a non-zero integer even though it does not fit in an int.
                return digits.ContainsAnyInRange('1', '9');
            }

            if (bool.TryParse(text, out var result))
            {
                return result;
            }

            return valuesInterpretedAsTrue.Any(word => string.Equals(word, text, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>
        ///     Splits the string into consecutive segments of at most <paramref name="segmentSize" />
        ///     characters, for parsing or display. A UTF-16 surrogate pair (most emoji) is never split: the
        ///     segment before it ends one character early, and with a size of 1 the pair is a segment of 2.
        ///     Joining the segments gives the string back.
        /// </summary>
        /// <param name="segmentSize">The maximum length of each segment.</param>
        /// <returns>The segments; a single empty segment if the string is null or empty.</returns>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="segmentSize" /> is zero or negative.</exception>
        public string[] SplitIntoSegments(int segmentSize)
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(segmentSize);

            if (string.IsNullOrEmpty(value))
            {
                return [string.Empty];
            }

            // A segment that would end inside a surrogate pair ends one character earlier, and the pair
            // starts the next segment; joining the segments gives the string back.
            var segments = new List<string>((value.Length - 1) / segmentSize + 1);
            for (var start = 0; start < value.Length;)
            {
                var length = Math.Min(segmentSize, value.Length - start);
                var safe = SafeHeadLength(value, start + length) - start;
                length = safe > 0 ? safe : Math.Min(2, value.Length - start);
                segments.Add(value.Substring(start, length));
                start += length;
            }

            return [.. segments];
        }

        /// <summary>
        ///     Appends a colon (<c>:</c>) to the string, typically to build a label.
        /// </summary>
        /// <returns>The string followed by a colon; empty if the string is null or empty.</returns>
        public string AppendColon()
        {
            return string.IsNullOrEmpty(value) ? string.Empty : value + ":";
        }

        /// <summary>
        ///     Determines whether the string contains any of the given words as a substring (ordinal,
        ///     ignoring case). Null or empty words are ignored.
        /// </summary>
        /// <param name="preferredWords">The words to look for.</param>
        /// <returns><see langword="true" /> if any word is found.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="preferredWords" /> is null.</exception>
        public bool ContainsAnyOf(IEnumerable<string> preferredWords)
        {
            ArgumentNullException.ThrowIfNull(preferredWords);

            if (string.IsNullOrEmpty(value))
            {
                return false;
            }

            return preferredWords.Any(word =>
                !string.IsNullOrEmpty(word) && value.Contains(word, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>
        ///     Ranks the string by the first of the given words it contains (ordinal, ignoring case): the
        ///     result is the word's index, so lower is better. Useful as a sort key.
        /// </summary>
        /// <param name="preferredWords">The words to look for, most preferred first.</param>
        /// <returns>
        ///     The index of the first word found, or <c>preferredWords.Count * 10</c> if none is found (so that
        ///     strings without any word sort last).
        /// </returns>
        /// <exception cref="ArgumentNullException"><paramref name="preferredWords" /> is null.</exception>
        public int RankByPreferredWords(IReadOnlyList<string> preferredWords)
        {
            ArgumentNullException.ThrowIfNull(preferredWords);

            if (!string.IsNullOrEmpty(value))
            {
                for (var i = 0; i < preferredWords.Count; i++)
                {
                    var word = preferredWords[i];
                    if (!string.IsNullOrEmpty(word) && value.Contains(word, StringComparison.OrdinalIgnoreCase))
                    {
                        return i;
                    }
                }
            }

            return preferredWords.Count * 10;
        }

        /// <summary>
        ///     Turns the escape sequences <c>\a</c>, <c>\b</c>, <c>\f</c>, <c>\n</c>, <c>\r</c>, <c>\t</c> and
        ///     <c>\v</c> written as two characters into the control characters they represent.
        /// </summary>
        /// <returns>The string with the control characters.</returns>
        public string UnescapeControlCharacters()
        {
            if (string.IsNullOrEmpty(value))
            {
                return string.Empty;
            }

            return value
                .Replace("\\a", "\a", StringComparison.Ordinal)
                .Replace("\\b", "\b", StringComparison.Ordinal)
                .Replace("\\f", "\f", StringComparison.Ordinal)
                .Replace("\\n", "\n", StringComparison.Ordinal)
                .Replace("\\r", "\r", StringComparison.Ordinal)
                .Replace("\\t", "\t", StringComparison.Ordinal)
                .Replace("\\v", "\v", StringComparison.Ordinal);
        }

        /// <summary>
        ///     Replaces every character that passes a test with <paramref name="replacementCharacter" />.
        /// </summary>
        /// <param name="replacementCharacter">The character to put in place of each matching character.</param>
        /// <param name="characterTest">Returns <see langword="true" /> for characters to replace.</param>
        /// <returns>The string with the matching characters replaced.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="characterTest" /> is null.</exception>
        public string ReplaceCharacters(char replacementCharacter, Func<char, bool> characterTest)
        {
            ArgumentNullException.ThrowIfNull(characterTest);

            if (string.IsNullOrEmpty(value))
            {
                return string.Empty;
            }

            var builder = new StringBuilder(value.Length);
            foreach (var character in value)
            {
                builder.Append(characterTest(character) ? replacementCharacter : character);
            }

            return builder.ToString();
        }

        /// <summary>
        ///     Removes every character that passes a test.
        /// </summary>
        /// <param name="characterTest">Returns <see langword="true" /> for characters to remove.</param>
        /// <returns>The string without the matching characters.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="characterTest" /> is null.</exception>
        public string RemoveCharacters(Func<char, bool> characterTest)
        {
            ArgumentNullException.ThrowIfNull(characterTest);

            if (string.IsNullOrEmpty(value))
            {
                return string.Empty;
            }

            var builder = new StringBuilder(value.Length);
            foreach (var character in value)
            {
                if (!characterTest(character))
                {
                    builder.Append(character);
                }
            }

            return builder.ToString();
        }

        /// <summary>
        ///     Removes all white space (as defined by <see cref="char.IsWhiteSpace(char)" />).
        /// </summary>
        /// <returns>The string without white space.</returns>
        public string RemoveWhiteSpace()
        {
            return value.RemoveCharacters(char.IsWhiteSpace);
        }

        /// <summary>
        ///     Replaces every white-space character (as defined by <see cref="char.IsWhiteSpace(char)" />)
        ///     with <paramref name="replacementCharacter" />, for example a non-breaking space (<c>'\u00A0'</c>).
        /// </summary>
        /// <param name="replacementCharacter">The character to put in place of white space.</param>
        /// <returns>The string with white space replaced.</returns>
        public string ReplaceWhiteSpace(char replacementCharacter)
        {
            return value.ReplaceCharacters(replacementCharacter, char.IsWhiteSpace);
        }

        /// <summary>
        ///     Removes all control characters (as defined by <see cref="char.IsControl(char)" />).
        /// </summary>
        /// <returns>The string without control characters.</returns>
        public string RemoveControlCharacters()
        {
            return value.RemoveCharacters(char.IsControl);
        }

        /// <summary>
        ///     Replaces every control character with a space.
        /// </summary>
        /// <returns>The string with control characters replaced.</returns>
        public string ReplaceControlCharacters()
        {
            return value.ReplaceControlCharacters(' ');
        }

        /// <summary>
        ///     Replaces every control character (as defined by <see cref="char.IsControl(char)" />) with
        ///     <paramref name="replacementCharacter" />.
        /// </summary>
        /// <param name="replacementCharacter">The character to put in place of control characters.</param>
        /// <returns>The string with control characters replaced.</returns>
        public string ReplaceControlCharacters(char replacementCharacter)
        {
            return value.ReplaceCharacters(replacementCharacter, char.IsControl);
        }

        /// <summary>
        ///     Removes all carriage returns (<c>\r</c>) and line feeds (<c>\n</c>).
        /// </summary>
        /// <returns>The string without line breaks.</returns>
        public string RemoveLineBreaks()
        {
            return value.RemoveCharacters(static character => character is '\r' or '\n');
        }

        /// <summary>
        ///     Replaces each line break with <paramref name="replacementCharacter" />: a <c>\r\n</c> pair
        ///     becomes one character, and so does a lone <c>\r</c> or <c>\n</c>, on every platform.
        /// </summary>
        /// <param name="replacementCharacter">The character to put in place of each line break.</param>
        /// <returns>The string with line breaks replaced.</returns>
        public string ReplaceLineBreaks(char replacementCharacter)
        {
            if (string.IsNullOrEmpty(value))
            {
                return string.Empty;
            }

            return value
                .Replace("\r\n", "\n", StringComparison.Ordinal)
                .ReplaceCharacters(replacementCharacter, static character => character is '\r' or '\n');
        }

        /// <summary>
        ///     Cuts a null-terminated string at its first <c>'\0'</c>.
        /// </summary>
        /// <returns>The characters before the first <c>'\0'</c>, or the whole string if there is none.</returns>
        public string RemoveNullTerminator()
        {
            if (string.IsNullOrEmpty(value))
            {
                return string.Empty;
            }

            var index = value.IndexOf('\0', StringComparison.Ordinal);
            return index >= 0 ? value[..index] : value;
        }

        /// <summary>
        ///     Collapses adjacent repetitions of <paramref name="duplicatedValue" /> into one:
        ///     <c>"a//b///c".CollapseRepeats("/")</c> gives <c>"a/b/c"</c>.
        /// </summary>
        /// <param name="duplicatedValue">The text whose adjacent repetitions are collapsed.</param>
        /// <returns>The string without adjacent repetitions; unchanged if <paramref name="duplicatedValue" /> is null or empty.</returns>
        public string CollapseRepeats(string? duplicatedValue)
        {
            if (string.IsNullOrEmpty(value))
            {
                return string.Empty;
            }

            if (string.IsNullOrEmpty(duplicatedValue))
            {
                return value;
            }

            var duplicate = duplicatedValue + duplicatedValue;
            var result = value;
            while (result.Contains(duplicate, StringComparison.Ordinal))
            {
                result = result.Replace(duplicate, duplicatedValue, StringComparison.Ordinal);
            }

            return result;
        }

        /// <summary>
        ///     Wraps the string in double quotes, adding only the quotes that are missing.
        /// </summary>
        /// <returns>The quoted string; empty if the string is null or empty.</returns>
        public string Quote()
        {
            return value.Quote('"');
        }

        /// <summary>
        ///     Wraps the string in <paramref name="quoteChar" />, adding only the quotes that are missing.
        /// </summary>
        /// <param name="quoteChar">The quote character; <c>'\0'</c> leaves the string unchanged.</param>
        /// <returns>The quoted string; empty if the string is null or empty.</returns>
        public string Quote(char quoteChar)
        {
            if (string.IsNullOrEmpty(value))
            {
                return string.Empty;
            }

            if (quoteChar == '\0')
            {
                return value;
            }

            var builder = new StringBuilder(value.Length + 2);
            if (value[0] != quoteChar)
            {
                builder.Append(quoteChar);
            }

            builder.Append(value);

            // A string that is just one quote character has an opening quote but no closing one.
            if (value.Length == 1 || value[^1] != quoteChar)
            {
                builder.Append(quoteChar);
            }

            return builder.ToString();
        }

        /// <summary>
        ///     Determines whether every letter in the string is upper case. The string is trimmed first;
        ///     characters that are not letters are ignored.
        /// </summary>
        /// <returns><see langword="true" /> if no letter is lower case; <see langword="false" /> for blank strings.</returns>
        public bool AreAllCharactersUpper()
        {
            return value.AllTrimmedCharacters(static character => !char.IsLetter(character) || char.IsUpper(character));
        }

        /// <summary>
        ///     Determines whether every letter in the string is lower case. The string is trimmed first;
        ///     characters that are not letters are ignored.
        /// </summary>
        /// <returns><see langword="true" /> if no letter is upper case; <see langword="false" /> for blank strings.</returns>
        public bool AreAllCharactersLower()
        {
            return value.AllTrimmedCharacters(static character => !char.IsLetter(character) || char.IsLower(character));
        }

        /// <summary>
        ///     Determines whether the trimmed string contains only letters.
        /// </summary>
        /// <returns><see langword="true" /> if every character is a letter; <see langword="false" /> for blank strings.</returns>
        public bool AreAllCharactersLetters()
        {
            return value.AreAllCharactersLetters(false);
        }

        /// <summary>
        ///     Determines whether the trimmed string contains only letters, optionally allowing punctuation.
        /// </summary>
        /// <param name="ignorePunctuation"><see langword="true" /> to accept punctuation marks as well.</param>
        /// <returns><see langword="true" /> if every character is accepted; <see langword="false" /> for blank strings.</returns>
        public bool AreAllCharactersLetters(bool ignorePunctuation)
        {
            return ignorePunctuation
                ? value.AllTrimmedCharacters(static character => char.IsLetter(character) || char.IsPunctuation(character))
                : value.AllTrimmedCharacters(char.IsLetter);
        }

        /// <summary>
        ///     Tries to decode a Unicode escape (<c>\u0041</c>, <c>0x41</c> or <c>41</c>)
        ///     into the character it represents. See <see cref="CharExtensions.ToUnicodeEscape(char)" />.
        /// </summary>
        /// <param name="character">The decoded character, or <c>'\0'</c> when the method returns <see langword="false" />.</param>
        /// <returns><see langword="true" /> if the string is a valid escape.</returns>
        public bool TryParseUnicodeEscape(out char character)
        {
            if (value is not null && ushort.TryParse(StripHexPrefix(value), NumberStyles.AllowHexSpecifier,
                    CultureInfo.InvariantCulture, out var code))
            {
                character = (char)code;
                return true;
            }

            character = '\0';
            return false;
        }

        /// <summary>
        ///     Upper-cases the first character (invariant culture) and leaves the rest unchanged.
        /// </summary>
        /// <returns>The capitalized string; empty if the string is null, empty or white space.</returns>
        public string CapitalizeFirstChar()
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return string.Empty;
            }

            return ReplaceFirstChar(value, char.ToUpperInvariant(value[0]));
        }

        /// <summary>
        ///     Converts the string to camel case and removes word separators: <c>"hello world"</c> becomes
        ///     <c>"helloWorld"</c>. See <see cref="ToCamelCase(string, bool)" />.
        /// </summary>
        /// <returns>The camel-case string.</returns>
        public string ToCamelCase()
        {
            return value.ToCamelCase(true);
        }

        /// <summary>
        ///     Converts the string to camel case: like <see cref="ToPascalCase(string, bool)" />, but the first
        ///     character is lower-cased. <c>"HTTPServer"</c> becomes <c>"httpServer"</c>.
        /// </summary>
        /// <param name="removeWordSeparators"><see langword="true" /> to remove spaces, underscores and hyphens.</param>
        /// <returns>The camel-case string.</returns>
        public string ToCamelCase(bool removeWordSeparators)
        {
            var pascal = value.ToPascalCase(removeWordSeparators);

            // The first word may come after kept separators ("_hello" gives "_Hello" in Pascal case).
            var first = 0;
            while (first < pascal.Length && IsWordSeparator(pascal[first]))
            {
                first++;
            }

            return first == pascal.Length
                ? pascal
                : string.Concat(pascal.AsSpan(0, first), [char.ToLowerInvariant(pascal[first])], pascal.AsSpan(first + 1));
        }

        /// <summary>
        ///     Converts the string to Pascal case and removes word separators: <c>"hello world"</c> becomes
        ///     <c>"HelloWorld"</c>. See <see cref="ToPascalCase(string, bool)" />.
        /// </summary>
        /// <returns>The Pascal-case string.</returns>
        public string ToPascalCase()
        {
            return value.ToPascalCase(true);
        }

        /// <summary>
        ///     Converts the string to Pascal case: the string is split into words as
        ///     <see cref="SplitCamelCaseIntoWords(string)" /> does, and each word gets a capital first letter
        ///     and lower-case rest (invariant culture). <c>"helloWorld"</c> becomes <c>"HelloWorld"</c> and
        ///     <c>"HTTP_SERVER"</c> becomes <c>"HttpServer"</c>. The string is trimmed first.
        /// </summary>
        /// <param name="removeWordSeparators">
        ///     <see langword="true" /> to remove the white space, underscores and hyphens between words;
        ///     <see langword="false" /> to keep them as they are.
        /// </param>
        /// <returns>The Pascal-case string.</returns>
        public string ToPascalCase(bool removeWordSeparators)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return string.Empty;
            }

            var text = value.Trim();
            var builder = new StringBuilder(text.Length);
            var previousEnd = 0;
            foreach (var word in SplitWords(text))
            {
                if (!removeWordSeparators)
                {
                    builder.Append(text, previousEnd, word.Start.Value - previousEnd);
                }

                var span = text.AsSpan(word);
                builder.Append(char.ToUpperInvariant(span[0]));
                foreach (var character in span[1..])
                {
                    builder.Append(char.ToLowerInvariant(character));
                }

                previousEnd = word.End.Value;
            }

            if (!removeWordSeparators)
            {
                builder.Append(text, previousEnd, text.Length - previousEnd);
            }

            return builder.ToString();
        }

        /// <summary>
        ///     Converts the string to snake case: the string is split into words as
        ///     <see cref="SplitCamelCaseIntoWords(string)" /> does, and the words are lower-cased and joined
        ///     with single underscores. <c>"Hello WorldWide"</c> becomes <c>"hello_world_wide"</c> and
        ///     <c>"HTTPServer"</c> becomes <c>"http_server"</c>. Other characters are kept.
        /// </summary>
        /// <returns>The snake-case string.</returns>
        public string ToSnakeCase()
        {
            return value.ToDelimitedCase('_');
        }

        /// <summary>
        ///     Converts the string to kebab case: like <see cref="ToSnakeCase(string)" />, with hyphens.
        ///     <c>"Hello WorldWide"</c> becomes <c>"hello-world-wide"</c>.
        /// </summary>
        /// <returns>The kebab-case string.</returns>
        public string ToKebabCase()
        {
            return value.ToDelimitedCase('-');
        }

        /// <summary>
        ///     Keeps the last <paramref name="maxLength" /> characters, cutting from the left. A UTF-16 surrogate
        ///     pair (most emoji) is never split, so the result can be one character shorter; sequences of
        ///     several characters, such as flags or a letter with a combining accent, can still be cut.
        /// </summary>
        /// <param name="maxLength">The maximum length of the result.</param>
        /// <returns>The truncated string, or the string itself if it is short enough.</returns>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="maxLength" /> is negative.</exception>
        public string TruncateLeft(int maxLength)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(maxLength);

            if (string.IsNullOrEmpty(value))
            {
                return string.Empty;
            }

            return value.Length > maxLength ? value[SafeTailStart(value, value.Length - maxLength)..] : value;
        }

        /// <summary>
        ///     Keeps the first <paramref name="maxLength" /> characters, cutting from the right. A UTF-16 surrogate
        ///     pair (most emoji) is never split, so the result can be one character shorter; sequences of
        ///     several characters, such as flags or a letter with a combining accent, can still be cut.
        /// </summary>
        /// <param name="maxLength">The maximum length of the result.</param>
        /// <returns>The truncated string, or the string itself if it is short enough.</returns>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="maxLength" /> is negative.</exception>
        public string TruncateRight(int maxLength)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(maxLength);

            if (string.IsNullOrEmpty(value))
            {
                return string.Empty;
            }

            return value.Length > maxLength ? value[..SafeHeadLength(value, maxLength)] : value;
        }

        /// <summary>
        ///     Centers each line of the string within <paramref name="maxLength" /> characters using spaces.
        ///     See <see cref="CenterText(string, int, char)" />.
        /// </summary>
        /// <param name="maxLength">The width to center within.</param>
        /// <returns>The centered text.</returns>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="maxLength" /> is negative.</exception>
        public string CenterText(int maxLength)
        {
            return value.CenterText(maxLength, ' ');
        }

        /// <summary>
        ///     Centers each line of the string within <paramref name="maxLength" /> characters, padding with
        ///     <paramref name="paddingCharacter" />. An odd leftover goes to the right (text is biased left);
        ///     longer lines are cut from the right. Lines may be separated by <c>\r\n</c> or <c>\n</c> and are
        ///     joined with <see cref="Environment.NewLine" />. A trailing blank line is not padded: the text ends
        ///     with the line break, as in the input. A cut never splits a UTF-16 surrogate pair, so such a line can be one character short.
        /// </summary>
        /// <param name="maxLength">The width to center within.</param>
        /// <param name="paddingCharacter">The character to pad with.</param>
        /// <returns>The centered text.</returns>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="maxLength" /> is negative.</exception>
        public string CenterText(int maxLength, char paddingCharacter)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(maxLength);

            if (string.IsNullOrEmpty(value))
            {
                return string.Empty;
            }

            var lines = value.Split(["\r\n", "\n"], StringSplitOptions.None);
            var lastIndex = lines.Length - 1;
            var builder = new StringBuilder();
            for (var i = 0; i <= lastIndex; i++)
            {
                var line = lines[i];
                if (i == lastIndex && string.IsNullOrWhiteSpace(line))
                {
                    continue; // The line break before it stays; the blank line itself is not padded.
                }

                if (line.Length >= maxLength)
                {
                    builder.Append(line, 0, SafeHeadLength(line, maxLength));
                }
                else
                {
                    var remaining = maxLength - line.Length;
                    var left = remaining / 2;
                    builder.Append(paddingCharacter, left).Append(line).Append(paddingCharacter, remaining - left);
                }

                if (i < lastIndex)
                {
                    builder.AppendLine();
                }
            }

            return builder.ToString();
        }

        /// <summary>
        ///     Ensures the string starts with <paramref name="startChar" />.
        /// </summary>
        /// <param name="startChar">The character the result must start with; <c>'\0'</c> leaves the string unchanged.</param>
        /// <returns>The string starting with the character; empty if the string is null or empty.</returns>
        public string EnsureStart(char startChar)
        {
            return value.EnsureStart(startChar, false);
        }

        /// <summary>
        ///     Ensures the string starts with <paramref name="startChar" />, optionally collapsing a leading
        ///     run of it into a single instance.
        /// </summary>
        /// <param name="startChar">The character the result must start with; <c>'\0'</c> leaves the string unchanged.</param>
        /// <param name="removeRepeatingChar"><see langword="true" /> to keep only one leading instance.</param>
        /// <returns>The string starting with the character; empty if the string is null or empty.</returns>
        public string EnsureStart(char startChar, bool removeRepeatingChar)
        {
            if (string.IsNullOrEmpty(value))
            {
                return string.Empty;
            }

            if (startChar == '\0')
            {
                return value;
            }

            if (value[0] != startChar)
            {
                return startChar + value;
            }

            if (!removeRepeatingChar)
            {
                return value;
            }

            var run = value.AsSpan().IndexOfAnyExcept(startChar);
            return run < 0 ? value[^1..] : value[(run - 1)..];
        }

        /// <summary>
        ///     Ensures the string starts with <paramref name="startString" /> (ordinal comparison).
        /// </summary>
        /// <param name="startString">The text the result must start with; null or empty leaves the string unchanged.</param>
        /// <returns>The string starting with the text; empty if the string is null or empty.</returns>
        public string EnsureStart(string? startString)
        {
            if (string.IsNullOrEmpty(value))
            {
                return string.Empty;
            }

            if (string.IsNullOrEmpty(startString) || value.StartsWith(startString, StringComparison.Ordinal))
            {
                return value;
            }

            return startString + value;
        }

        /// <summary>
        ///     Ensures the string ends with <paramref name="endChar" />.
        /// </summary>
        /// <param name="endChar">The character the result must end with; <c>'\0'</c> leaves the string unchanged.</param>
        /// <returns>The string ending with the character; empty if the string is null or empty.</returns>
        public string EnsureEnd(char endChar)
        {
            return value.EnsureEnd(endChar, false);
        }

        /// <summary>
        ///     Ensures the string ends with <paramref name="endChar" />, optionally collapsing a trailing run
        ///     of it into a single instance.
        /// </summary>
        /// <param name="endChar">The character the result must end with; <c>'\0'</c> leaves the string unchanged.</param>
        /// <param name="removeRepeatingChar"><see langword="true" /> to keep only one trailing instance.</param>
        /// <returns>The string ending with the character; empty if the string is null or empty.</returns>
        public string EnsureEnd(char endChar, bool removeRepeatingChar)
        {
            if (string.IsNullOrEmpty(value))
            {
                return string.Empty;
            }

            if (endChar == '\0')
            {
                return value;
            }

            if (value[^1] != endChar)
            {
                return value + endChar;
            }

            if (!removeRepeatingChar)
            {
                return value;
            }

            var lastOther = value.AsSpan().LastIndexOfAnyExcept(endChar);
            return value[..(lastOther + 2)];
        }

        /// <summary>
        ///     Ensures the string ends with <paramref name="endString" /> (ordinal comparison).
        /// </summary>
        /// <param name="endString">The text the result must end with; null or empty leaves the string unchanged.</param>
        /// <returns>The string ending with the text; empty if the string is null or empty.</returns>
        public string EnsureEnd(string? endString)
        {
            if (string.IsNullOrEmpty(value))
            {
                return string.Empty;
            }

            if (string.IsNullOrEmpty(endString) || value.EndsWith(endString, StringComparison.Ordinal))
            {
                return value;
            }

            return value + endString;
        }

        /// <summary>
        ///     Reverses the string by text element, so surrogate pairs and combining marks stay attached to
        ///     their base character (<c>"añb"</c> written with a combining tilde still shows <c>"bña"</c>).
        /// </summary>
        /// <returns>The reversed string.</returns>
        public string ReverseText()
        {
            if (string.IsNullOrEmpty(value))
            {
                return string.Empty;
            }

            var starts = StringInfo.ParseCombiningCharacters(value);
            var builder = new StringBuilder(value.Length);
            for (var i = starts.Length - 1; i >= 0; i--)
            {
                var end = i + 1 < starts.Length ? starts[i + 1] : value.Length;
                builder.Append(value, starts[i], end - starts[i]);
            }

            return builder.ToString();
        }

        /// <summary>
        ///     Finds the first place where <paramref name="characterToFind" /> appears twice in a row.
        /// </summary>
        /// <param name="characterToFind">The character to look for.</param>
        /// <returns>The index of the first of the two characters, or <c>-1</c>.</returns>
        public int IndexOfRepeatedChar(char characterToFind)
        {
            return value.IndexOfRepeatedChar(characterToFind, 0);
        }

        /// <summary>
        ///     Finds the first place, from <paramref name="startIndex" />, where
        ///     <paramref name="characterToFind" /> appears twice in a row.
        /// </summary>
        /// <param name="characterToFind">The character to look for; <c>'\0'</c> always gives <c>-1</c>.</param>
        /// <param name="startIndex">The index to start searching from; negative gives <c>-1</c>.</param>
        /// <returns>The index of the first of the two characters, or <c>-1</c>.</returns>
        public int IndexOfRepeatedChar(char characterToFind, int startIndex)
        {
            if (characterToFind == '\0')
            {
                return -1;
            }

            return value.IndexOfRepeatedChar(startIndex, characterToFind);
        }

        /// <summary>
        ///     Finds the first place where any character appears twice in a row.
        /// </summary>
        /// <returns>The index of the first of the two characters, or <c>-1</c>.</returns>
        public int IndexOfRepeatedChar()
        {
            return value.IndexOfRepeatedChar(0);
        }

        /// <summary>
        ///     Finds the first place, from <paramref name="startIndex" />, where any character appears twice
        ///     in a row.
        /// </summary>
        /// <param name="startIndex">The index to start searching from; negative gives <c>-1</c>.</param>
        /// <returns>The index of the first of the two characters, or <c>-1</c>.</returns>
        public int IndexOfRepeatedChar(int startIndex)
        {
            return value.IndexOfRepeatedChar(startIndex, null);
        }

        /// <summary>
        ///     Trims the string and, if it is longer than <paramref name="length" />, replaces its middle with
        ///     <c>...</c> so the result is <paramref name="length" /> characters long. A UTF-16 surrogate pair
        ///     (most emoji) is never split, so the result can be one character shorter; sequences of several
        ///     characters, such as flags or a letter with a combining accent, can still be cut.
        /// </summary>
        /// <param name="length">The maximum length of the result; values below 5 are treated as 5.</param>
        /// <returns>The shortened string; shorter strings are returned trimmed but not padded.</returns>
        public string TruncateWithEllipsisInMiddle(int length)
        {
            if (string.IsNullOrEmpty(value))
            {
                return string.Empty;
            }

            length = Math.Max(length, 5);
            var text = value.Trim();
            if (text.Length <= length)
            {
                return text;
            }

            // A cut that would split a surrogate pair moves by one; the character lost on one side goes to
            // the other, so the result is at most one character short.
            var budget = length - 3;
            var headLength = SafeHeadLength(text, (length / 2) - 1);
            var tailStart = SafeTailStart(text, text.Length - (budget - headLength));
            var unused = budget - headLength - (text.Length - tailStart);
            if (unused > 0)
            {
                headLength = SafeHeadLength(text, headLength + unused);
            }

            return string.Concat(text.AsSpan(0, headLength), "...", text.AsSpan(tailStart));
        }

        /// <summary>
        ///     Trims the string and, if it is longer than <paramref name="length" />, cuts it and ends it with
        ///     <c>...</c> so the result is <paramref name="length" /> characters long. A UTF-16 surrogate pair
        ///     (most emoji) is never split, so the result can be one character shorter; sequences of several
        ///     characters, such as flags or a letter with a combining accent, can still be cut.
        /// </summary>
        /// <param name="length">The maximum length of the result; values below 5 are treated as 5.</param>
        /// <returns>The shortened string; shorter strings are returned trimmed but not padded.</returns>
        public string TruncateWithEllipsis(int length)
        {
            if (string.IsNullOrEmpty(value))
            {
                return string.Empty;
            }

            length = Math.Max(length, 5);
            var text = value.Trim();
            return text.Length <= length
                ? text
                : string.Concat(text.AsSpan(0, SafeHeadLength(text, length - 3)), "...");
        }

        /// <summary>
        ///     Checks that the whole string looks like an e-mail address (<c>name@domain.tld</c>). This is a
        ///     format check, not a deliverability check. Addresses longer than 254 characters (the SMTP limit
        ///     of RFC 5321) are rejected, and matching takes linear time, so the method is safe on untrusted
        ///     input.
        /// </summary>
        /// <returns><see langword="true" /> if the string has an e-mail address format.</returns>
        public bool IsMailAddressValid()
        {
            return !string.IsNullOrEmpty(value) && value.Length <= MaxMailAddressLength &&
                   MailAddressRegex().IsMatch(value);
        }

        /// <summary>
        ///     Checks that the string is an absolute <c>http</c> or <c>https</c> URL whose host is a dotted
        ///     domain name (<c>example.com</c>), an IP address or <c>localhost</c>. Single-label intranet
        ///     names such as <c>http://intranet</c>, a host ending in a dot (<c>http://example.</c>), white
        ///     space anywhere, backslashes and short IPv4 forms (<c>http://1.2</c>) are rejected. Case, ports, paths and long or internationalized
        ///     top-level domains are accepted.
        /// </summary>
        /// <returns><see langword="true" /> if the string is such a web address.</returns>
        public bool IsUrlValid()
        {
            // Uri accepts and silently rewrites white space, backslashes and short IPv4 forms
            // (http://1.2 becomes http://1.0.0.2); none of them is a well-formed web address.
            if (string.IsNullOrEmpty(value) || value.Any(static character => char.IsWhiteSpace(character) || character == '\\') ||
                !Uri.TryCreate(value, UriKind.Absolute, out var uri) ||
                (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
            {
                return false;
            }

            if (uri.HostNameType == UriHostNameType.IPv4 &&
                !value.Contains("//" + uri.Host, StringComparison.Ordinal) &&
                !value.Contains('@' + uri.Host, StringComparison.Ordinal))
            {
                return false;
            }

            return uri.HostNameType is UriHostNameType.IPv4 or UriHostNameType.IPv6 ||
                   uri.IsLoopback ||
                   (uri.HostNameType == UriHostNameType.Dns && uri.Host.Contains('.', StringComparison.Ordinal) &&
                    !uri.Host.EndsWith('.'));
        }

        /// <summary>
        ///     Normalizes a URI or path: trims it, and in the part before any <c>?</c> or <c>#</c> turns
        ///     backslashes into slashes and collapses repeated slashes, keeping the <c>://</c> after a scheme
        ///     and a leading <c>//</c> (a network path or protocol-relative URL).
        ///     The query and fragment are left as they are, so URLs embedded in them survive.
        /// </summary>
        /// <returns>The normalized URI or path.</returns>
        public string NormalizeUri()
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return string.Empty;
            }

            var text = value.Trim();
            var suffixStart = text.AsSpan().IndexOfAny('?', '#');
            var path = (suffixStart < 0 ? text : text[..suffixStart]).Replace('\\', '/');
            var suffix = suffixStart < 0 ? string.Empty : text[suffixStart..];
            var parts = path.Split("://", 2);
            if (parts.Length == 2)
            {
                return $"{parts[0]}://{RepeatedSlashesRegex().Replace(parts[1], "/")}{suffix}";
            }

            // A leading "//" starts a network path or a protocol-relative URL; keep it.
            var collapsed = RepeatedSlashesRegex().Replace(path, "/");
            return (path.StartsWith("//", StringComparison.Ordinal) ? "/" + collapsed : collapsed) + suffix;
        }

        /// <summary>
        ///     Normalizes a Windows UNC path: trims it, turns slashes into backslashes, collapses repeated
        ///     backslashes after the start and makes sure it starts with <c>\\</c>.
        /// </summary>
        /// <returns>The normalized UNC path.</returns>
        public string NormalizeUncPath()
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return string.Empty;
            }

            var path = RepeatedInnerBackslashesRegex().Replace(value.Trim().Replace('/', '\\'), "\\");
            return path.StartsWith(@"\\", StringComparison.Ordinal) ? path : @"\\" + path.TrimStart('\\');
        }

        /// <summary>
        ///     Splits an identifier or phrase into words, keeping each word's case:
        ///     <c>"HTTPStatusCode2Text"</c> becomes <c>"HTTP Status Code2 Text"</c>. White space, underscores
        ///     and hyphens separate words; a new word also starts at a capital that follows a lower-case letter
        ///     or a digit (<c>helloWorld</c>, <c>Code2Text</c>) and at the last capital of an acronym followed
        ///     by a lower-case letter (<c>HTTPServer</c>). Digits stay with the word before them. The casing
        ///     members (<see cref="ToPascalCase(string, bool)" />, <see cref="ToSnakeCase(string)" /> and the
        ///     rest) use the same rules. Rules and casing work per UTF-16 character with the invariant
        ///     culture: a capital right after a combining accent or an emoji starts no word, letters outside
        ///     the Basic Multilingual Plane keep their case, and the Greek final sigma is not produced.
        /// </summary>
        /// <returns>The words separated by single spaces; empty if there are none.</returns>
        public string SplitCamelCaseIntoWords()
        {
            return string.IsNullOrEmpty(value) ? string.Empty : JoinWords(value, ' ', lowerCase: false);
        }

        /// <summary>
        ///     Removes accents (<c>"Peña"</c> becomes <c>"Pena"</c>) and then every character that is not an
        ///     ASCII letter, an ASCII digit or white space, and trims the result. Letters that have no
        ///     unaccented form (<c>ø</c>, <c>ł</c>, <c>ß</c>) and letters from non-Latin scripts are removed
        ///     as well: <c>"Øresund"</c> becomes <c>"resund"</c>.
        /// </summary>
        /// <returns>The cleaned string.</returns>
        public string RemoveSpecialCharacters()
        {
            if (string.IsNullOrEmpty(value))
            {
                return string.Empty;
            }

            // Surrogates are dropped first: they are never ASCII, and a lone one makes Normalize throw.
            var withoutAccents = value
                .RemoveCharacters(char.IsSurrogate)
                .Normalize(NormalizationForm.FormD)
                .RemoveCharacters(static character =>
                    CharUnicodeInfo.GetUnicodeCategory(character) == UnicodeCategory.NonSpacingMark)
                .Normalize(NormalizationForm.FormC);
            return NotAsciiAlphanumericOrSpaceRegex().Replace(withoutAccents, string.Empty).Trim();
        }

        private bool AllTrimmedCharacters(Func<char, bool> predicate)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return false;
            }

            foreach (var character in value.AsSpan().Trim())
            {
                if (!predicate(character))
                {
                    return false;
                }
            }

            return true;
        }

        private string ToDelimitedCase(char delimiter)
        {
            return string.IsNullOrEmpty(value) ? string.Empty : JoinWords(value, delimiter, lowerCase: true);
        }

        private int IndexOfRepeatedChar(int startIndex, char? characterToFind)
        {
            // The second check also keeps startIndex + 1 from overflowing at int.MaxValue.
            if (string.IsNullOrEmpty(value) || startIndex < 0 || startIndex >= value.Length - 1)
            {
                return -1;
            }

            for (var i = startIndex + 1; i < value.Length; i++)
            {
                if (value[i] == value[i - 1] && (characterToFind is null || value[i] == characterToFind))
                {
                    return i - 1;
                }
            }

            return -1;
        }

        /// <summary>
        ///     Adds upper-case random hexadecimal text after the string, up to <paramref name="length" />
        ///     characters. See <see cref="AddRandomHexText(string, int, bool, bool)" />.
        /// </summary>
        /// <param name="length">The length of the result.</param>
        /// <returns>The string with random text appended.</returns>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="length" /> is negative.</exception>
        public string AddRandomHexText(int length)
        {
            return value.AddRandomHexText(length, false, false);
        }

        /// <summary>
        ///     Adds upper-case random hexadecimal text to the string, up to <paramref name="length" />
        ///     characters. See <see cref="AddRandomHexText(string, int, bool, bool)" />.
        /// </summary>
        /// <param name="length">The length of the result.</param>
        /// <param name="atStart"><see langword="true" /> to put the random text before the string.</param>
        /// <returns>The string with random text added.</returns>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="length" /> is negative.</exception>
        public string AddRandomHexText(int length, bool atStart)
        {
            return value.AddRandomHexText(length, atStart, false);
        }

        /// <summary>
        ///     Adds random hexadecimal text (from <see cref="Guid.NewGuid" />; unique-ish, not secret) to the
        ///     string (<see langword="null" /> is treated as empty). If the string is longer than half of <paramref name="length" />, it is cut to half and
        ///     the random text fills the other half (for an odd length the result is one character shorter,
        ///     and one more when the cut would split a UTF-16 surrogate pair); otherwise the random text fills
        ///     the remaining length.
        /// </summary>
        /// <param name="length">The length of the result.</param>
        /// <param name="atStart"><see langword="true" /> to put the random text before the string.</param>
        /// <param name="lowerCase"><see langword="true" /> for lower-case random text.</param>
        /// <returns>The string with random text added.</returns>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="length" /> is negative.</exception>
        public string AddRandomHexText(int length, bool atStart, bool lowerCase)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(length);
            var text = value ?? string.Empty;

            var half = length / 2;
            var baseText = text.Length > half ? text[..SafeHeadLength(text, half)] : text;
            var randomLength = text.Length > half ? half : length - text.Length;

            var random = new StringBuilder(randomLength + 32);
            while (random.Length < randomLength)
            {
                random.Append(Guid.NewGuid().ToString("N", CultureInfo.InvariantCulture));
            }

            random.Length = randomLength;
            var randomText = lowerCase ? random.ToString() : random.ToString().ToUpperInvariant();
            return atStart ? randomText + baseText : baseText + randomText;
        }
    }

    /// <param name="value">The string to process.</param>
    extension(string value)
    {
        /// <summary>
        ///     Encodes the string with <paramref name="encoding" /> and returns the bytes as upper-case
        ///     hexadecimal without separators (<c>"AB"</c> in UTF-8 gives <c>"4142"</c>).
        /// </summary>
        /// <param name="encoding">The text encoding.</param>
        /// <returns>The hexadecimal representation.</returns>
        /// <exception cref="ArgumentNullException">The string or <paramref name="encoding" /> is null.</exception>
        public string ToHexString(Encoding encoding)
        {
            ArgumentNullException.ThrowIfNull(value);
            ArgumentNullException.ThrowIfNull(encoding);

            return Convert.ToHexString(encoding.GetBytes(value));
        }

        /// <summary>
        ///     Decodes a Unicode escape (<c>\u0041</c>, <c>0x41</c> or <c>41</c>) into the
        ///     character it represents. See <see cref="CharExtensions.ToUnicodeEscape(char)" />.
        /// </summary>
        /// <returns>The decoded character.</returns>
        /// <exception cref="ArgumentNullException">The string is null.</exception>
        /// <exception cref="FormatException">The string is not a hexadecimal code.</exception>
        /// <exception cref="OverflowException">The code is larger than <c>FFFF</c>.</exception>
        public char ParseUnicodeEscape()
        {
            ArgumentNullException.ThrowIfNull(value);

            return (char)ushort.Parse(StripHexPrefix(value), NumberStyles.AllowHexSpecifier,
                CultureInfo.InvariantCulture);
        }

        /// <summary>
        ///     Encodes the string with <paramref name="encoding" /> and returns the bytes as base 64. Use
        ///     <see cref="Encoding.UTF8" /> for new data; Novutils 1.x used <see cref="Encoding.Unicode" /> (UTF-16).
        /// </summary>
        /// <param name="encoding">The text encoding.</param>
        /// <returns>The base-64 text.</returns>
        /// <exception cref="ArgumentNullException">The string or <paramref name="encoding" /> is null.</exception>
        public string Base64Encode(Encoding encoding)
        {
            ArgumentNullException.ThrowIfNull(value);
            ArgumentNullException.ThrowIfNull(encoding);

            return Convert.ToBase64String(encoding.GetBytes(value));
        }

        /// <summary>
        ///     Decodes base-64 text into bytes and reads them as text with <paramref name="encoding" />. Data
        ///     written by Novutils 1.x <c>Base64Encode()</c> needs <see cref="Encoding.Unicode" /> (UTF-16).
        /// </summary>
        /// <param name="encoding">The text encoding the bytes were written with.</param>
        /// <returns>The decoded string.</returns>
        /// <exception cref="ArgumentNullException">The string or <paramref name="encoding" /> is null.</exception>
        /// <exception cref="FormatException">The string is not valid base 64.</exception>
        public string Base64Decode(Encoding encoding)
        {
            ArgumentNullException.ThrowIfNull(value);
            ArgumentNullException.ThrowIfNull(encoding);

            return encoding.GetString(Convert.FromBase64String(value));
        }
    }

    /// <param name="values">The strings to convert; <see langword="null" /> items become empty strings.</param>
    extension(IEnumerable<string?> values)
    {
        /// <summary>
        ///     Lazily converts every string to upper case with the given culture's rules. A
        ///     <see langword="null" /> item becomes <see cref="string.Empty" />.
        /// </summary>
        /// <param name="culture">The culture whose casing rules to use.</param>
        /// <returns>The upper-case strings.</returns>
        /// <exception cref="ArgumentNullException">The sequence or <paramref name="culture" /> is null.</exception>
        public IEnumerable<string> ToUpperAll(CultureInfo culture)
        {
            ArgumentNullException.ThrowIfNull(values);
            ArgumentNullException.ThrowIfNull(culture);

            return values.Select(text => text?.ToUpper(culture) ?? string.Empty);
        }

        /// <summary>
        ///     Lazily converts every string to upper case with the invariant culture's rules.
        /// </summary>
        /// <returns>The upper-case strings.</returns>
        /// <exception cref="ArgumentNullException">The sequence is null.</exception>
        public IEnumerable<string> ToUpperInvariantAll()
        {
            return values.ToUpperAll(CultureInfo.InvariantCulture);
        }

        /// <summary>
        ///     Lazily converts every string to lower case with the given culture's rules. A
        ///     <see langword="null" /> item becomes <see cref="string.Empty" />.
        /// </summary>
        /// <param name="culture">The culture whose casing rules to use.</param>
        /// <returns>The lower-case strings.</returns>
        /// <exception cref="ArgumentNullException">The sequence or <paramref name="culture" /> is null.</exception>
        public IEnumerable<string> ToLowerAll(CultureInfo culture)
        {
            ArgumentNullException.ThrowIfNull(values);
            ArgumentNullException.ThrowIfNull(culture);

            return values.Select(text => text?.ToLower(culture) ?? string.Empty);
        }

        /// <summary>
        ///     Lazily converts every string to lower case with the invariant culture's rules.
        /// </summary>
        /// <returns>The lower-case strings.</returns>
        /// <exception cref="ArgumentNullException">The sequence is null.</exception>
        public IEnumerable<string> ToLowerInvariantAll()
        {
            return values.ToLowerAll(CultureInfo.InvariantCulture);
        }
    }

    private static ReadOnlySpan<char> StripHexPrefix(string text)
    {
        var span = text.AsSpan().Trim();
        return span.StartsWith("\\u", StringComparison.OrdinalIgnoreCase) ||
               span.StartsWith("0x", StringComparison.OrdinalIgnoreCase)
            ? span[2..]
            : span;
    }

    private static string ReplaceFirstChar(string text, char first)
    {
        return string.Concat(new ReadOnlySpan<char>(in first), text.AsSpan(1));
    }

    // Shortens a head cut that would end between the two halves of a surrogate pair.
    private static int SafeHeadLength(string text, int length)
    {
        return length > 0 && length < text.Length && char.IsSurrogatePair(text[length - 1], text[length])
            ? length - 1
            : length;
    }

    // Moves a tail cut that would start between the two halves of a surrogate pair.
    private static int SafeTailStart(string text, int start)
    {
        return start > 0 && start < text.Length && char.IsSurrogatePair(text[start - 1], text[start])
            ? start + 1
            : start;
    }

    private static string JoinWords(string text, char separator, bool lowerCase)
    {
        var builder = new StringBuilder(text.Length + 8);
        foreach (var word in SplitWords(text))
        {
            if (builder.Length > 0)
            {
                builder.Append(separator);
            }

            if (lowerCase)
            {
                foreach (var character in text.AsSpan(word))
                {
                    builder.Append(char.ToLowerInvariant(character));
                }
            }
            else
            {
                builder.Append(text.AsSpan(word));
            }
        }

        return builder.ToString();
    }

    private static bool IsWordSeparator(char character)
    {
        return char.IsWhiteSpace(character) || character is '_' or '-';
    }

    // The single word-splitting rule behind SplitCamelCaseIntoWords and the casing members.
    private static List<Range> SplitWords(string text)
    {
        var words = new List<Range>();
        var start = -1;
        for (var i = 0; i < text.Length; i++)
        {
            var character = text[i];
            if (IsWordSeparator(character))
            {
                if (start >= 0)
                {
                    words.Add(start..i);
                    start = -1;
                }

                continue;
            }

            if (start < 0)
            {
                start = i;
            }
            else if (IsCasedUpper(character) && StartsWord(text, i))
            {
                words.Add(start..i);
                start = i;
            }
        }

        if (start >= 0)
        {
            words.Add(start..text.Length);
        }

        return words;

        static bool StartsWord(string text, int index)
        {
            var previous = text[index - 1];
            return char.IsLower(previous) || char.IsDigit(previous) ||
                   (IsCasedUpper(previous) && index + 1 < text.Length && char.IsLower(text[index + 1]));
        }

        // A capital with no lower-case form (U+2102) would still look like a capital after lower-casing, so
        // it never starts a word; that keeps ToSnakeCase(ToSnakeCase(x)) equal to ToSnakeCase(x).
        static bool IsCasedUpper(char character)
        {
            return char.IsUpper(character) && char.ToLowerInvariant(character) != character;
        }
    }

    // NonBacktracking keeps matching linear: the backtracking engine took seconds on long crafted input.
    [GeneratedRegex(@"^\w+([-+.']\w+)*@\w+([-.]\w+)*\.\w+([-.]\w+)*\z", RegexOptions.NonBacktracking)]
    private static partial Regex MailAddressRegex();

    [GeneratedRegex("/{2,}")]
    private static partial Regex RepeatedSlashesRegex();

    [GeneratedRegex(@"(?<!^)(\\{2,})")]
    private static partial Regex RepeatedInnerBackslashesRegex();

    [GeneratedRegex(@"[^a-zA-Z0-9\s]")]
    private static partial Regex NotAsciiAlphanumericOrSpaceRegex();
}
