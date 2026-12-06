using System.Globalization;
using System.Text;

namespace Viga.Text;

/// <summary>
///     Extension members for characters: classification and encoding helpers.
/// </summary>
public static class CharExtensions
{

    /// <param name="value">The character.</param>
    extension(char value)
    {
        /// <summary>
        ///     Encodes the character as a Unicode escape, as written in C#, JSON and regular expressions:
        ///     <c>'A'</c> gives <c>\u0041</c>.
        ///     See <see cref="StringExtensions.ParseUnicodeEscape(string)" />.
        /// </summary>
        /// <returns>The escape sequence, with four lower-case hexadecimal digits.</returns>
        public string ToUnicodeEscape()
        {
            return "\\u" + ((int)value).ToString("x4", CultureInfo.InvariantCulture);
        }

        /// <summary>
        ///     Determines whether the character ends a word: punctuation, white space, symbols, control
        ///     characters and the separators <c>" / \ &lt; &gt; = { } ( ) [ ] @ *</c>.
        /// </summary>
        /// <returns><see langword="true" /> if the character ends a word.</returns>
        public bool IsWordTerminator()
        {
            return char.IsPunctuation(value) || char.IsWhiteSpace(value) || char.IsSymbol(value) ||
                   char.IsControl(value); // The listed separators are all punctuation or symbols.
        }

        /// <summary>
        ///     Determines whether the character can be part of a written number: a decimal digit
        ///     (<see cref="char.IsDigit(char)" />) or one of <c>- + , .</c>.
        /// </summary>
        /// <returns><see langword="true" /> if the character can be part of a number.</returns>
        public bool IsNumeric()
        {
            return char.IsDigit(value) || value is '-' or '+' or ',' or '.';
        }

        /// <summary>
        ///     Determines whether the character is one of the given characters.
        /// </summary>
        /// <param name="candidates">The characters to compare with.</param>
        /// <returns><see langword="true" /> if the character is among them.</returns>
        public bool IsAnyOf(params ReadOnlySpan<char> candidates)
        {
            return candidates.Contains(value);
        }

        /// <summary>
        ///     Determines whether the character is one of the given characters.
        /// </summary>
        /// <param name="candidates">The characters to compare with.</param>
        /// <returns><see langword="true" /> if the character is among them.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="candidates" /> is null.</exception>
        public bool IsAnyOf(IEnumerable<char> candidates)
        {
            ArgumentNullException.ThrowIfNull(candidates);

            return candidates.Contains(value);
        }

        /// <summary>
        ///     Encodes the character with <paramref name="encoding" /> and returns the bytes as upper-case
        ///     hexadecimal pairs separated by hyphens: <c>'ñ'</c> in UTF-8 gives <c>"C3-B1"</c>.
        /// </summary>
        /// <param name="encoding">The text encoding.</param>
        /// <returns>The hexadecimal representation.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="encoding" /> is null.</exception>
        public string ToHyphenatedHex(Encoding encoding)
        {
            return new[] { value }.ToHyphenatedHex(encoding);
        }
    }

    /// <param name="values">The characters.</param>
    extension(char[] values)
    {
        /// <summary>
        ///     Encodes the characters with <paramref name="encoding" /> and returns the bytes as upper-case
        ///     hexadecimal pairs separated by hyphens: <c>"AB"</c> in UTF-8 gives <c>"41-42"</c>.
        /// </summary>
        /// <param name="encoding">The text encoding.</param>
        /// <returns>The hexadecimal representation.</returns>
        /// <exception cref="ArgumentNullException">The array or <paramref name="encoding" /> is null.</exception>
        public string ToHyphenatedHex(Encoding encoding)
        {
            ArgumentNullException.ThrowIfNull(values);
            ArgumentNullException.ThrowIfNull(encoding);

            return BitConverter.ToString(encoding.GetBytes(values));
        }
    }
}
