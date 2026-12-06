using Viga.Time;

namespace Viga.Tests.Time;

public class DateTimeExtensionsTests
{
    // February 2026 starts on a Sunday and ends on Saturday the 28th.
    private static readonly DateTime MidFebruary = new(2026, 2, 15, 10, 30, 0);

    [Fact]
    public void MonthBoundaries_KeepKindAndDropTime()
    {
        var utc = new DateTime(2026, 2, 15, 10, 0, 0, DateTimeKind.Utc);

        utc.FirstDayInTheMonth().ShouldBe(new DateTime(2026, 2, 1, 0, 0, 0, DateTimeKind.Utc));
        utc.FirstDayInTheMonth().Kind.ShouldBe(DateTimeKind.Utc);
        utc.LastDayInTheMonth().ShouldBe(new DateTime(2026, 2, 28));
        new DateTime(2024, 2, 10).LastDayInTheMonth().Day.ShouldBe(29);
    }

    [Theory]
    [InlineData(DayOfWeek.Sunday, 1)]
    [InlineData(DayOfWeek.Monday, 2)]
    [InlineData(DayOfWeek.Saturday, 7)]
    public void FirstDayOfWeekInTheMonth(DayOfWeek day, int expectedDay)
    {
        MidFebruary.FirstDayOfWeekInTheMonth(day).ShouldBe(new DateTime(2026, 2, expectedDay));
    }

    [Theory]
    [InlineData(DayOfWeek.Saturday, 28)]
    [InlineData(DayOfWeek.Friday, 27)]
    [InlineData(DayOfWeek.Sunday, 22)]
    public void LastDayOfWeekInTheMonth(DayOfWeek day, int expectedDay)
    {
        MidFebruary.LastDayOfWeekInTheMonth(day).ShouldBe(new DateTime(2026, 2, expectedDay));
    }

    [Fact]
    public void NthDayOfWeekInTheMonth_IsZeroBased()
    {
        MidFebruary.NthDayOfWeekInTheMonth(DayOfWeek.Monday, 0).ShouldBe(new DateTime(2026, 2, 2));
        MidFebruary.NthDayOfWeekInTheMonth(DayOfWeek.Monday, 3).ShouldBe(new DateTime(2026, 2, 23));
        Should.Throw<ArgumentOutOfRangeException>(() => MidFebruary.NthDayOfWeekInTheMonth(DayOfWeek.Monday, 4));
        Should.Throw<ArgumentOutOfRangeException>(() => MidFebruary.NthDayOfWeekInTheMonth(DayOfWeek.Monday, -1));
    }

    [Fact]
    public void DaysInYear_And_DaysBetween()
    {
        DateTime.DaysInYear(2024).ShouldBe(366);
        DateTime.DaysInYear(2026).ShouldBe(365);
        new DateTime(2026, 2, 27, 23, 0, 0).DaysBetween(new DateTime(2026, 3, 1, 1, 0, 0)).ShouldBe(2);
        new DateTime(2026, 3, 1).DaysBetween(new DateTime(2026, 2, 27)).ShouldBe(-2);
    }

    [Fact]
    public void DateRanges()
    {
        MidFebruary.GetDateRange(2, 1, DateRangeEnd.Exclusive).ShouldBe(
            new DateRange(new DateTime(2026, 2, 13), new DateTime(2026, 2, 17), DateRangeEnd.Exclusive));
        MidFebruary.GetDateRange(2, 1, DateRangeEnd.Inclusive).ShouldBe(
            new DateRange(new DateTime(2026, 2, 13), new DateTime(2026, 2, 16, 23, 59, 59, 999), DateRangeEnd.Inclusive));
        Should.Throw<ArgumentOutOfRangeException>(() => MidFebruary.GetDateRange(0, 0, (DateRangeEnd)7));

        var (from, to) = MidFebruary.GetDateRange(0, 0, DateRangeEnd.Exclusive);
        from.ShouldBe(new DateTime(2026, 2, 15));
        to.ShouldBe(new DateTime(2026, 2, 16));

        MidFebruary.GetPastDateRange(3).ShouldBe(
            new DateRange(new DateTime(2026, 2, 12, 10, 30, 0), MidFebruary, DateRangeEnd.Inclusive));
        MidFebruary.GetFutureDateRange(3).ShouldBe(
            new DateRange(MidFebruary, new DateTime(2026, 2, 18, 10, 30, 0), DateRangeEnd.Inclusive));
    }

    [Fact]
    public void EveryDayOfWeekInRange_AcceptsEitherOrder()
    {
        var weekend = new DateTime(2026, 2, 10).EveryDayOfWeekInRange(new DateTime(2026, 2, 1),
            [DayOfWeek.Saturday, DayOfWeek.Sunday]);

        weekend.ShouldBe([new DateTime(2026, 2, 1), new DateTime(2026, 2, 7), new DateTime(2026, 2, 8)]);
    }
}

public class TimeProviderExtensionsTests
{
    // 03:00 UTC on March 1st is still February 28th in UTC-6 (Costa Rica).
    private static readonly TimeProvider Clock = new FixedTimeProvider(
        new DateTimeOffset(2026, 3, 1, 3, 0, 0, TimeSpan.Zero),
        TimeZoneInfo.CreateCustomTimeZone("UTC-6", TimeSpan.FromHours(-6), "UTC-6", "UTC-6"));

    [Fact]
    public void Today_UsesTheProviderTimeZone()
    {
        Clock.Today.ShouldBe(new DateTime(2026, 2, 28));
        Clock.Yesterday.ShouldBe(new DateTime(2026, 2, 27));
        Clock.Tomorrow.ShouldBe(new DateTime(2026, 3, 1));
    }

    [Fact]
    public void CurrentMonthAndYear()
    {
        Clock.FirstDayInTheCurrentMonth.ShouldBe(new DateTime(2026, 2, 1));
        Clock.LastDayInTheCurrentMonth.ShouldBe(new DateTime(2026, 2, 28));
        Clock.DaysInCurrentYear.ShouldBe(365);
        Clock.FirstDayOfWeekInTheCurrentMonth(DayOfWeek.Monday).ShouldBe(new DateTime(2026, 2, 2));
        Clock.LastDayOfWeekInTheCurrentMonth(DayOfWeek.Friday).ShouldBe(new DateTime(2026, 2, 27));
        Clock.NthDayOfWeekInTheCurrentMonth(DayOfWeek.Monday, 1).ShouldBe(new DateTime(2026, 2, 9));
    }

    [Fact]
    public void DayCountsAndRanges()
    {
        Clock.DaysTo(new DateTime(2026, 3, 10)).ShouldBe(10);
        Clock.DaysFrom(new DateTime(2026, 2, 20)).ShouldBe(8);
        Clock.GetDateRange(1, 0, DateRangeEnd.Exclusive).ShouldBe(
            new DateRange(new DateTime(2026, 2, 27), new DateTime(2026, 3, 1), DateRangeEnd.Exclusive));
        Clock.GetDateRange(0, 0, DateRangeEnd.Inclusive).End.ShouldBe(new DateTime(2026, 2, 28, 23, 59, 59, 999));
        Clock.GetPastDateRange(7).Start.ShouldBe(new DateTime(2026, 2, 21));
        Clock.GetFutureDateRange(1).End.ShouldBe(new DateTime(2026, 3, 1));
        Clock.EveryDayOfWeekInRange(3, [DayOfWeek.Sunday]).ShouldBe([new DateTime(2026, 3, 1)]);
        Clock.EveryDayOfWeekInRange(new DateTime(2026, 2, 22), [DayOfWeek.Sunday])
            .ShouldBe([new DateTime(2026, 2, 22)]);
    }

    [Fact]
    public void Today_RejectsNullProvider()
    {
        TimeProvider? missing = null;
        Should.Throw<ArgumentNullException>(() => missing!.Today);
    }

    private sealed class FixedTimeProvider(DateTimeOffset utcNow, TimeZoneInfo zone) : TimeProvider
    {
        public override TimeZoneInfo LocalTimeZone => zone;

        public override DateTimeOffset GetUtcNow()
        {
            return utcNow;
        }
    }
}
