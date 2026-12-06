using System.Globalization;
using System.Text.Json.Serialization;

namespace Viga.Time;

/// <summary>
///     A range of dates and times that knows whether its end is part of it, so the right comparison
///     travels with the value: use <see cref="Contains(DateTime)" /> instead of choosing between
///     <c>&lt;</c> and <c>&lt;=</c> by hand.
/// </summary>
/// <remarks>
///     <para>
///         Deconstructs into <c>(start, end)</c>, so <c>var (from, to) = date.GetDateRange(...)</c> works.
///         It serializes with System.Text.Json as
///         <c>{"Start":"…","End":"…","EndKind":"Exclusive"}</c> and deserializes back with validation:
///         all three properties are required, so the end kind is never assumed. Missing properties and
///         invalid values (an end before the start) throw <see cref="System.Text.Json.JsonException" />, with
///         the constructor's <see cref="ArgumentException" /> as the inner exception for invalid values.
///         Property names follow the serializer's naming policy.
///     </para>
///     <para>
///         The default value (<c>default(DateRange)</c>) is an empty range at <see cref="DateTime.MinValue" />.
///     </para>
///     <para>
///         <see cref="Start" /> and <see cref="End" /> keep their own <see cref="DateTime.Kind" />, and
///         comparisons ignore it, as <see cref="DateTime" /> comparisons do: a UTC start and a local end are
///         compared by their clock values. Build ranges from values of the same kind (JSON with offsets such
///         as <c>+05:00</c> gives local times). A local time within a day of <see cref="DateTime.MinValue" /> or
///         <see cref="DateTime.MaxValue" /> may not survive a JSON round trip, because its UTC offset can move
///         it outside the calendar.
///     </para>
/// </remarks>
[JsonConverter(typeof(DateRangeJsonConverter))]
public readonly record struct DateRange
{
    /// <summary>
    ///     Creates a range from <paramref name="start" /> (always included) to <paramref name="end" />.
    /// </summary>
    /// <param name="start">The first instant of the range; always part of it.</param>
    /// <param name="end">The end of the range; part of it only when <paramref name="endKind" /> is <see cref="DateRangeEnd.Inclusive" />.</param>
    /// <param name="endKind">Whether <paramref name="end" /> is excluded (half-open range) or included.</param>
    /// <exception cref="ArgumentException"><paramref name="end" /> is earlier than <paramref name="start" />.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="endKind" /> is not a defined value.</exception>
    public DateRange(DateTime start, DateTime end, DateRangeEnd endKind)
    {
        if (end < start)
        {
            throw new ArgumentException(
                string.Create(CultureInfo.InvariantCulture, $"The end ({end:O}) is earlier than the start ({start:O})."),
                nameof(end));
        }

        if (endKind is not (DateRangeEnd.Exclusive or DateRangeEnd.Inclusive))
        {
            throw new ArgumentOutOfRangeException(nameof(endKind), endKind, null);
        }

        Start = start;
        End = end;
        EndKind = endKind;
    }

    /// <summary>
    ///     Gets the first instant of the range; it is always part of the range.
    /// </summary>
    public DateTime Start { get; }

    /// <summary>
    ///     Gets the end of the range; see <see cref="EndKind" /> for whether it is part of the range.
    /// </summary>
    public DateTime End { get; }

    /// <summary>
    ///     Gets whether <see cref="End" /> is excluded (half-open range) or included.
    /// </summary>
    public DateRangeEnd EndKind { get; }

    /// <summary>
    ///     Gets whether the range contains no instant (an exclusive range whose end equals its start).
    /// </summary>
    public bool IsEmpty => EndKind == DateRangeEnd.Exclusive && End == Start;

    /// <summary>
    ///     Determines whether <paramref name="value" /> falls inside the range, comparing the end with
    ///     <c>&lt;</c> or <c>&lt;=</c> according to <see cref="EndKind" />.
    /// </summary>
    /// <param name="value">The date and time to test.</param>
    /// <returns><see langword="true" /> if the value is in the range.</returns>
    public bool Contains(DateTime value)
    {
        return value >= Start && (EndKind == DateRangeEnd.Exclusive ? value < End : value <= End);
    }

    /// <summary>
    ///     Deconstructs the range into its start and end, as in <c>var (from, to) = range;</c>.
    /// </summary>
    /// <param name="start">Receives <see cref="Start" />.</param>
    /// <param name="end">Receives <see cref="End" />.</param>
    public void Deconstruct(out DateTime start, out DateTime end)
    {
        start = Start;
        end = End;
    }

    /// <summary>
    ///     Returns the range in interval notation with invariant ISO dates:
    ///     <c>[2026-02-15T00:00:00, 2026-02-16T00:00:00)</c> for an exclusive end,
    ///     <c>[2026-02-15T00:00:00, 2026-02-15T23:59:59.999]</c> for an inclusive one.
    /// </summary>
    /// <returns>The range as text.</returns>
    public override string ToString()
    {
        const string format = "yyyy-MM-ddTHH:mm:ss.FFFFFFF";
        var close = EndKind == DateRangeEnd.Exclusive ? ')' : ']';
        return string.Create(CultureInfo.InvariantCulture, $"[{Start.ToString(format, CultureInfo.InvariantCulture)}, {End.ToString(format, CultureInfo.InvariantCulture)}{close}");
    }
}
