using System.Text.Json.Serialization;

namespace Viga.Time;

/// <summary>
///     Whether the end of a <see cref="DateRange" /> is part of the range. Serialized by System.Text.Json
///     by name (<c>"Exclusive"</c>, <c>"Inclusive"</c>).
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<DateRangeEnd>))]
public enum DateRangeEnd
{
    /// <summary>
    ///     The end is not part of the range (a half-open range): a value is inside when
    ///     <c>Start &lt;= value &lt; End</c>. For whole days, <c>End</c> is midnight after the last day.
    ///     Recommended: it covers every instant of the last day at any precision, including SQL Server
    ///     <c>datetime</c>.
    /// </summary>
    Exclusive = 0,

    /// <summary>
    ///     The end is part of the range: a value is inside when <c>Start &lt;= value &lt;= End</c>. For whole
    ///     days, <see cref="DateTimeExtensions.GetDateRange(DateTime, uint, uint, DateRangeEnd)" /> sets
    ///     <c>End</c> to <c>23:59:59.999</c> of the last day, as Novutils 1.x did; that misses the last
    ///     fraction of a millisecond, and SQL Server <c>datetime</c> rounds <c>.999</c> up to the next day.
    /// </summary>
    Inclusive = 1,
}
