namespace Viga.Time;

/// <summary>
///     Extension members that answer "today"-based questions from a <see cref="TimeProvider" />, so code
///     that depends on the current date can be tested with a fake clock. Use
///     <see cref="TimeProvider.System" /> in production and inject the provider where possible.
/// </summary>
/// <remarks>
///     "Today" is the current date in the provider's <see cref="TimeProvider.LocalTimeZone" />, as a
///     <see cref="DateTime" /> at midnight with <see cref="DateTimeKind.Unspecified" /> kind.
/// </remarks>
public static class TimeProviderExtensions
{
    /// <param name="timeProvider">The clock to read.</param>
    extension(TimeProvider timeProvider)
    {
        /// <summary>
        ///     Gets the current date in the provider's local time zone.
        /// </summary>
        /// <exception cref="ArgumentNullException">The provider is null.</exception>
        public DateTime Today
        {
            get
            {
                ArgumentNullException.ThrowIfNull(timeProvider);

                return timeProvider.GetLocalNow().Date;
            }
        }

        /// <summary>
        ///     Gets the day before today.
        /// </summary>
        /// <exception cref="ArgumentNullException">The provider is null.</exception>
        /// <exception cref="ArgumentOutOfRangeException">Today is 0001-01-01.</exception>
        public DateTime Yesterday => timeProvider.Today.AddDays(-1);

        /// <summary>
        ///     Gets the day after today.
        /// </summary>
        /// <exception cref="ArgumentNullException">The provider is null.</exception>
        /// <exception cref="ArgumentOutOfRangeException">Today is 9999-12-31.</exception>
        public DateTime Tomorrow => timeProvider.Today.AddDays(1);

        /// <summary>
        ///     Gets the first day of the current month.
        /// </summary>
        /// <exception cref="ArgumentNullException">The provider is null.</exception>
        public DateTime FirstDayInTheCurrentMonth => timeProvider.Today.FirstDayInTheMonth();

        /// <summary>
        ///     Gets the last day of the current month.
        /// </summary>
        /// <exception cref="ArgumentNullException">The provider is null.</exception>
        public DateTime LastDayInTheCurrentMonth => timeProvider.Today.LastDayInTheMonth();

        /// <summary>
        ///     Gets the number of days in the current year.
        /// </summary>
        /// <exception cref="ArgumentNullException">The provider is null.</exception>
        public int DaysInCurrentYear => DateTime.DaysInYear(timeProvider.Today.Year);

        /// <summary>
        ///     Gets the first <paramref name="dayOfWeek" /> of the current month.
        /// </summary>
        /// <param name="dayOfWeek">The day of the week.</param>
        /// <returns>The first such day of the current month.</returns>
        /// <exception cref="ArgumentNullException">The provider is null.</exception>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="dayOfWeek" /> is not a defined value.</exception>
        public DateTime FirstDayOfWeekInTheCurrentMonth(DayOfWeek dayOfWeek)
        {
            return timeProvider.Today.FirstDayOfWeekInTheMonth(dayOfWeek);
        }

        /// <summary>
        ///     Gets the last <paramref name="dayOfWeek" /> of the current month.
        /// </summary>
        /// <param name="dayOfWeek">The day of the week.</param>
        /// <returns>The last such day of the current month.</returns>
        /// <exception cref="ArgumentNullException">The provider is null.</exception>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="dayOfWeek" /> is not a defined value.</exception>
        public DateTime LastDayOfWeekInTheCurrentMonth(DayOfWeek dayOfWeek)
        {
            return timeProvider.Today.LastDayOfWeekInTheMonth(dayOfWeek);
        }

        /// <summary>
        ///     Gets the zero-based <paramref name="index" />-th <paramref name="dayOfWeek" /> of the current
        ///     month. See <see cref="DateTimeExtensions.NthDayOfWeekInTheMonth(DateTime, DayOfWeek, int)" />.
        /// </summary>
        /// <param name="dayOfWeek">The day of the week.</param>
        /// <param name="index">The zero-based occurrence (0 to 4).</param>
        /// <returns>The requested day.</returns>
        /// <exception cref="ArgumentOutOfRangeException">The month has no such occurrence, or <paramref name="dayOfWeek" /> is not a defined value.</exception>
        /// <exception cref="ArgumentNullException">The provider is null.</exception>
        public DateTime NthDayOfWeekInTheCurrentMonth(DayOfWeek dayOfWeek, int index)
        {
            return timeProvider.Today.NthDayOfWeekInTheMonth(dayOfWeek, index);
        }

        /// <summary>
        ///     Counts the calendar days from today to <paramref name="targetDate" />.
        /// </summary>
        /// <param name="targetDate">The date to count to.</param>
        /// <returns>The number of days; negative if the date is in the past.</returns>
        /// <exception cref="ArgumentNullException">The provider is null.</exception>
        public int DaysTo(DateTime targetDate)
        {
            return timeProvider.Today.DaysBetween(targetDate);
        }

        /// <summary>
        ///     Counts the calendar days from <paramref name="sourceDate" /> to today.
        /// </summary>
        /// <param name="sourceDate">The date to count from.</param>
        /// <returns>The number of days; negative if the date is in the future.</returns>
        /// <exception cref="ArgumentNullException">The provider is null.</exception>
        public int DaysFrom(DateTime sourceDate)
        {
            return sourceDate.DaysBetween(timeProvider.Today);
        }

        /// <summary>
        ///     Gets a range of whole days around today. See
        ///     <see cref="DateTimeExtensions.GetDateRange(DateTime, uint, uint, DateRangeEnd)" /> for how
        ///     <paramref name="rangeEnd" /> sets the end.
        /// </summary>
        /// <param name="daysBefore">The days before today.</param>
        /// <param name="daysAfter">The days after today.</param>
        /// <param name="rangeEnd">Whether the end is excluded (half-open range, recommended) or included.</param>
        /// <returns>The range.</returns>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     The range reaches past <see cref="DateTime.MinValue" /> or <see cref="DateTime.MaxValue" />, or
        ///     <paramref name="rangeEnd" /> is not a defined value.
        /// </exception>
        /// <exception cref="ArgumentNullException">The provider is null.</exception>
        public DateRange GetDateRange(uint daysBefore, uint daysAfter,
            DateRangeEnd rangeEnd)
        {
            return timeProvider.Today.GetDateRange(daysBefore, daysAfter, rangeEnd);
        }

        /// <summary>
        ///     Gets the range from <paramref name="daysBefore" /> days ago to today at midnight.
        /// </summary>
        /// <param name="daysBefore">The length of the range in days.</param>
        /// <returns>The range.</returns>
        /// <exception cref="ArgumentNullException">The provider is null.</exception>
        /// <exception cref="ArgumentOutOfRangeException">The range would leave the calendar.</exception>
        public DateRange GetPastDateRange(uint daysBefore)
        {
            return timeProvider.Today.GetPastDateRange(daysBefore);
        }

        /// <summary>
        ///     Gets the range from today at midnight to <paramref name="daysAfter" /> days later.
        /// </summary>
        /// <param name="daysAfter">The length of the range in days.</param>
        /// <returns>The range.</returns>
        /// <exception cref="ArgumentNullException">The provider is null.</exception>
        /// <exception cref="ArgumentOutOfRangeException">The range would leave the calendar.</exception>
        public DateRange GetFutureDateRange(uint daysAfter)
        {
            return timeProvider.Today.GetFutureDateRange(daysAfter);
        }

        /// <summary>
        ///     Lists every date from today to <paramref name="endDate" /> (both included, in either order) that
        ///     falls on one of <paramref name="days" />.
        /// </summary>
        /// <param name="endDate">The other end of the range.</param>
        /// <param name="days">The days of the week to include.</param>
        /// <returns>The matching dates in ascending order.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="days" /> is null.</exception>
        public IReadOnlyList<DateTime> EveryDayOfWeekInRange(DateTime endDate, IEnumerable<DayOfWeek> days)
        {
            return timeProvider.Today.EveryDayOfWeekInRange(endDate, days);
        }

        /// <summary>
        ///     Lists every date from today to <paramref name="dayCount" /> days later (or earlier, if negative)
        ///     that falls on one of <paramref name="days" />.
        /// </summary>
        /// <param name="dayCount">The number of days from today.</param>
        /// <param name="days">The days of the week to include.</param>
        /// <returns>The matching dates in ascending order.</returns>
        /// <exception cref="ArgumentNullException">The provider or <paramref name="days" /> is null.</exception>
        /// <exception cref="ArgumentOutOfRangeException">The range would leave the calendar.</exception>
        public IReadOnlyList<DateTime> EveryDayOfWeekInRange(int dayCount, IEnumerable<DayOfWeek> days)
        {
            var today = timeProvider.Today;
            ArgumentOutOfRangeException.ThrowIfGreaterThan(dayCount, (DateTime.MaxValue.Date - today).Days);
            ArgumentOutOfRangeException.ThrowIfLessThan(dayCount, -(today - DateTime.MinValue).Days);
            return today.EveryDayOfWeekInRange(today.AddDays(dayCount), days);
        }
    }
}
