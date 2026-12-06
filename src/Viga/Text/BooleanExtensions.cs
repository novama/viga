namespace Viga.Text;

/// <summary>
///     Extension members to write booleans as text.
/// </summary>
public static class BooleanExtensions
{
    /// <param name="value">The boolean value.</param>
    extension(bool value)
    {
        /// <summary>
        ///     Writes the value as <c>"Yes"</c> or <c>"No"</c> (English). Use
        ///     <see cref="ToYesNo(bool, string, string)" /> for localized text.
        /// </summary>
        /// <returns><c>"Yes"</c> if the value is <see langword="true" />; otherwise <c>"No"</c>.</returns>
        public string ToYesNo()
        {
            return value ? "Yes" : "No";
        }

        /// <summary>
        ///     Writes the value with the given texts, for example localized ones.
        /// </summary>
        /// <param name="yesText">The text for <see langword="true" />.</param>
        /// <param name="noText">The text for <see langword="false" />.</param>
        /// <returns><paramref name="yesText" /> or <paramref name="noText" />.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="yesText" /> or <paramref name="noText" /> is null.</exception>
        public string ToYesNo(string yesText, string noText)
        {
            ArgumentNullException.ThrowIfNull(yesText);
            ArgumentNullException.ThrowIfNull(noText);

            return value ? yesText : noText;
        }
    }
}
