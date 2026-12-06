namespace Viga.Time;

/// <summary>
///     Common date and time format strings for <see cref="DateTime.ToString(string)" /> and parsing.
/// </summary>
/// <remarks>
///     The time separators are quoted (<c>':'</c>) so they stay colons in every culture; unquoted, fi-FI
///     would write <c>15.45</c>. The date and the AM/PM designator still follow the culture used to format:
///     the whole date uses the culture's calendar (th-TH writes 2569-12-01, ar-SA a Hijri date), so these
///     formats give ISO 8601 text only with a Gregorian culture. Pass
///     <see cref="System.Globalization.CultureInfo.InvariantCulture" /> when the text must be ISO 8601 or
///     machine-readable.
/// </remarks>
public static class DateTimeFormats
{
    /// <summary>
    ///     ISO 8601 date: <c>yyyy-MM-dd</c> (e.g. 2026-12-01).
    /// </summary>
    public const string ShortDate = "yyyy-MM-dd";

    /// <summary>
    ///     12-hour time with AM/PM designator: <c>hh:mm tt</c> (e.g. 03:45 PM).
    /// </summary>
    public const string ShortTime12 = "hh':'mm tt";

    /// <summary>
    ///     24-hour time: <c>HH:mm</c> (e.g. 15:45).
    /// </summary>
    public const string ShortTime24 = "HH':'mm";

    /// <summary>
    ///     ISO 8601 date with 24-hour time and seconds: <c>yyyy-MM-dd HH:mm:ss</c> (e.g. 2026-12-01 15:45:30).
    /// </summary>
    public const string DateTime24 = "yyyy-MM-dd HH':'mm':'ss";

    /// <summary>
    ///     ISO 8601 date with 12-hour time, seconds and AM/PM: <c>yyyy-MM-dd hh:mm:ss tt</c>.
    /// </summary>
    public const string DateTime12 = "yyyy-MM-dd hh':'mm':'ss tt";

    /// <summary>
    ///     Compact sortable timestamp safe for file names: <c>yyyyMMdd_HHmmss</c> (e.g. 20261201_154530).
    /// </summary>
    public const string FileNameTimestamp = "yyyyMMdd_HHmmss";
}
