using System.Globalization;

namespace Viga.Time;

/// <summary>
///     Extension members for <see cref="DateTime" />: month boundaries, days of the week within a month,
///     day counts, date ranges and lists of dates. These members never read the clock; for "today"-based
///     variants see <see cref="TimeProviderExtensions" />.
/// </summary>
/// <remarks>
///     Results keep the <see cref="DateTime.Kind" /> of the input date and have no time of day, except where
///     a member documents otherwise.
/// </remarks>
public static class DateTimeExtensions
{
    private static readonly TimeSpan LastMillisecondOfDay = TimeSpan.FromDays(1) - TimeSpan.FromMilliseconds(1);

    extension(DateTime)
    {
        /// <summary>
        ///     Gets the number of days in <paramref name="year" />: 366 for leap years, otherwise 365.
        /// </summary>
        /// <param name="year">The year, from 1 to 9999.</param>
        /// <returns>The number of days in the year.</returns>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="year" /> is outside 1–9999.</exception>
        public static int DaysInYear(int year)
        {
            return CultureInfo.InvariantCulture.Calendar.GetDaysInYear(year);
        }
    }

    /// <param name="date">The date.</param>
    extension(DateTime date)
    {
        /// <summary>
        ///     Gets the first day of the date's month.
        /// </summary>
        /// <returns>The first day of the month, at midnight.</returns>
        public DateTime FirstDayInTheMonth()
        {
            return new DateTime(date.Year, date.Month, 1, 0, 0, 0, date.Kind);
        }

        /// <summary>
        ///     Gets the last day of the date's month.
        /// </summary>
        /// <returns>The last day of the month, at midnight.</returns>
        public DateTime LastDayInTheMonth()
        {
            return new DateTime(date.Year, date.Month, DateTime.DaysInMonth(date.Year, date.Month), 0, 0, 0,
                date.Kind);
        }

        /// <summary>
        ///     Gets the first <paramref name="dayOfWeek" /> of the date's month (for example its first Monday).
        /// </summary>
        /// <param name="dayOfWeek">The day of the week.</param>
        /// <returns>The first such day of the month, at midnight.</returns>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="dayOfWeek" /> is not a defined value.</exception>
        public DateTime FirstDayOfWeekInTheMonth(DayOfWeek dayOfWeek)
        {
            ThrowIfUndefined(dayOfWeek);
            var first = date.FirstDayInTheMonth();
            var offset = ((int)dayOfWeek - (int)first.DayOfWeek + 7) % 7;
            return first.AddDays(offset);
        }

        /// <summary>
        ///     Gets the last <paramref name="dayOfWeek" /> of the date's month (for example its last Friday).
        /// </summary>
        /// <param name="dayOfWeek">The day of the week.</param>
        /// <returns>The last such day of the month, at midnight.</returns>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="dayOfWeek" /> is not a defined value.</exception>
        public DateTime LastDayOfWeekInTheMonth(DayOfWeek dayOfWeek)
        {
            ThrowIfUndefined(dayOfWeek);
            var last = date.LastDayInTheMonth();
            var offset = ((int)last.DayOfWeek - (int)dayOfWeek + 7) % 7;
            return last.AddDays(-offset);
        }

        /// <summary>
        ///     Gets the <paramref name="dayOfWeek" /> number <paramref name="index" /> of the date's month,
        ///     counting from zero: index 0 is the first Monday, 1 the second, and so on.
        /// </summary>
        /// <param name="dayOfWeek">The day of the week.</param>
        /// <param name="index">The zero-based occurrence (0 to 4).</param>
        /// <returns>The requested day, at midnight.</returns>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     The month has no such occurrence, or <paramref name="dayOfWeek" /> is not a defined value.
        /// </exception>
        public DateTime NthDayOfWeekInTheMonth(DayOfWeek dayOfWeek, int index)
        {
            ThrowIfUndefined(dayOfWeek);
            ArgumentOutOfRangeException.ThrowIfNegative(index);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(index, 4); // Before 7 * index can overflow.

            var first = date.FirstDayOfWeekInTheMonth(dayOfWeek);
            var days = 7 * index;
            if (first.Day + days > DateTime.DaysInMonth(first.Year, first.Month))
            {
                throw new ArgumentOutOfRangeException(nameof(index), index,
                    string.Create(CultureInfo.InvariantCulture,
                        $"{first:yyyy-MM} has no {dayOfWeek} number {index} (zero-based)."));
            }

            return first.AddDays(days);
        }

        /// <summary>
        ///     Counts the calendar days from this date to <paramref name="endDate" />, ignoring the time of day.
        /// </summary>
        /// <param name="endDate">The end date.</param>
        /// <returns>The number of days; negative if <paramref name="endDate" /> is earlier.</returns>
        public int DaysBetween(DateTime endDate)
        {
            return (endDate.Date - date.Date).Days;
        }

        /// <summary>
        ///     Gets a range of whole days around the date. <see cref="DateRange.Start" /> is midnight
        ///     <paramref name="daysBefore" /> days earlier and is always included. <see cref="DateRange.End" />
        ///     depends on <paramref name="rangeEnd" />:
        ///     <list type="bullet">
        ///         <item>
        ///             <see cref="DateRangeEnd.Exclusive" /> (recommended): midnight after the day
        ///             <paramref name="daysAfter" /> days later, not included (<c>Start &lt;= value &lt; End</c>).
        ///         </item>
        ///         <item>
        ///             <see cref="DateRangeEnd.Inclusive" /> (Novutils 1.x): <c>23:59:59.999</c> of that day,
        ///             included (<c>Start &lt;= value &lt;= End</c>).
        ///         </item>
        ///     </list>
        ///     <see cref="DateRange.Contains(DateTime)" /> applies the right comparison either way.
        /// </summary>
        /// <param name="daysBefore">The days before the date.</param>
        /// <param name="daysAfter">The days after the date.</param>
        /// <param name="rangeEnd">Whether the end is excluded (half-open range) or included.</param>
        /// <returns>The range.</returns>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     <paramref name="daysBefore" /> or <paramref name="daysAfter" /> reaches past
        ///     <see cref="DateTime.MinValue" /> or <see cref="DateTime.MaxValue" />; <paramref name="rangeEnd" />
        ///     is not a defined value; or it is <see cref="DateRangeEnd.Exclusive" /> and the last day is
        ///     9999-12-31, which has no next midnight (use <see cref="DateRangeEnd.Inclusive" />).
        /// </exception>
        /// <example>
        ///     <code>
        ///     var day = invoiceDate.GetDateRange(0, 0, DateRangeEnd.Exclusive); // the whole day
        ///     var invoices = db.Invoices.Where(i => i.CreatedAt &gt;= day.Start &amp;&amp; i.CreatedAt &lt; day.End);
        ///     var isToday = day.Contains(paidAt);
        ///     </code>
        /// </example>
        public DateRange GetDateRange(uint daysBefore, uint daysAfter, DateRangeEnd rangeEnd)
        {
            var origin = date.Date;
            ArgumentOutOfRangeException.ThrowIfGreaterThan(daysBefore, (uint)(origin - DateTime.MinValue).Days);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(daysAfter, (uint)(DateTime.MaxValue.Date - origin).Days);

            var start = origin.AddDays(-(double)daysBefore);
            var lastDay = origin.AddDays(daysAfter);
            return rangeEnd switch
            {
                DateRangeEnd.Exclusive when lastDay == DateTime.MaxValue.Date => throw new ArgumentOutOfRangeException(
                    nameof(rangeEnd), rangeEnd, "9999-12-31 has no next midnight; use DateRangeEnd.Inclusive."),
                DateRangeEnd.Exclusive => new DateRange(start, lastDay.AddDays(1), rangeEnd),
                DateRangeEnd.Inclusive => new DateRange(start, lastDay.Add(LastMillisecondOfDay), rangeEnd),
                _ => throw new ArgumentOutOfRangeException(nameof(rangeEnd), rangeEnd, null),
            };
        }

        /// <summary>
        ///     Gets the range that ends at this date and time (included) and starts <paramref name="daysBefore" />
        ///     days earlier. The time of day is kept.
        /// </summary>
        /// <param name="daysBefore">The length of the range in days.</param>
        /// <returns>The range, with an <see cref="DateRangeEnd.Inclusive" /> end.</returns>
        /// <exception cref="ArgumentOutOfRangeException">The start would be before <see cref="DateTime.MinValue" />.</exception>
        public DateRange GetPastDateRange(uint daysBefore)
        {
            ArgumentOutOfRangeException.ThrowIfGreaterThan(daysBefore, (uint)(date - DateTime.MinValue).Days);
            return new DateRange(date.AddDays(-(double)daysBefore), date, DateRangeEnd.Inclusive);
        }

        /// <summary>
        ///     Gets the range that starts at this date and time and ends <paramref name="daysAfter" /> days
        ///     later (included). The time of day is kept.
        /// </summary>
        /// <param name="daysAfter">The length of the range in days.</param>
        /// <returns>The range, with an <see cref="DateRangeEnd.Inclusive" /> end.</returns>
        /// <exception cref="ArgumentOutOfRangeException">The end would be after <see cref="DateTime.MaxValue" />.</exception>
        public DateRange GetFutureDateRange(uint daysAfter)
        {
            ArgumentOutOfRangeException.ThrowIfGreaterThan(daysAfter, (uint)(DateTime.MaxValue - date).Days);
            return new DateRange(date, date.AddDays(daysAfter), DateRangeEnd.Inclusive);
        }

        /// <summary>
        ///     Lists every date between this date and <paramref name="endDate" /> (both included, in either
        ///     order) that falls on one of <paramref name="days" />.
        /// </summary>
        /// <param name="endDate">The other end of the range.</param>
        /// <param name="days">The days of the week to include.</param>
        /// <returns>The matching dates in ascending order, at midnight.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="days" /> is null.</exception>
        public IReadOnlyList<DateTime> EveryDayOfWeekInRange(DateTime endDate, IEnumerable<DayOfWeek> days)
        {
            ArgumentNullException.ThrowIfNull(days);

            var wanted = days.ToHashSet();
            // Both ends take this date's Kind, so the results keep it whichever end comes first.
            var other = DateTime.SpecifyKind(endDate.Date, date.Kind);
            var (start, end) = date.Date <= other ? (date.Date, other) : (other, date.Date);
            var result = new List<DateTime>();
            for (var day = start; ; day = day.AddDays(1))
            {
                if (wanted.Contains(day.DayOfWeek))
                {
                    result.Add(day);
                }

                // Stop before AddDays, which cannot step past 9999-12-31.
                if (day == end)
                {
                    return result;
                }
            }
        }
    }

    private static void ThrowIfUndefined(DayOfWeek dayOfWeek)
    {
        if (dayOfWeek is < DayOfWeek.Sunday or > DayOfWeek.Saturday)
        {
            throw new ArgumentOutOfRangeException(nameof(dayOfWeek), dayOfWeek, "Not a day of the week.");
        }
    }
}
