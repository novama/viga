using System.Text.Json;
using Viga.Time;

namespace Viga.Tests.Time;

public class DateRangeTests
{
    private static readonly DateTime Day = new(2026, 2, 15);
    private static readonly DateTime NextDay = new(2026, 2, 16);

    [Fact]
    public void Contains_ExcludesTheEndOfAnExclusiveRange()
    {
        var range = new DateRange(Day, NextDay, DateRangeEnd.Exclusive);

        range.Contains(Day).ShouldBeTrue();
        range.Contains(NextDay.AddTicks(-1)).ShouldBeTrue();
        range.Contains(NextDay).ShouldBeFalse();
        range.Contains(Day.AddTicks(-1)).ShouldBeFalse();
    }

    [Fact]
    public void Contains_IncludesTheEndOfAnInclusiveRange()
    {
        var lastMillisecond = NextDay.AddMilliseconds(-1);
        var range = new DateRange(Day, lastMillisecond, DateRangeEnd.Inclusive);

        range.Contains(lastMillisecond).ShouldBeTrue();
        range.Contains(NextDay).ShouldBeFalse();

        // The known gap of an inclusive end at .999: the last fraction of a millisecond is outside.
        range.Contains(NextDay.AddTicks(-1)).ShouldBeFalse();
    }

    [Fact]
    public void IsEmpty_OnlyForAnExclusiveRangeOfZeroLength()
    {
        new DateRange(Day, Day, DateRangeEnd.Exclusive).IsEmpty.ShouldBeTrue();
        new DateRange(Day, Day, DateRangeEnd.Inclusive).IsEmpty.ShouldBeFalse();
        new DateRange(Day, Day, DateRangeEnd.Inclusive).Contains(Day).ShouldBeTrue();
        default(DateRange).IsEmpty.ShouldBeTrue();
    }

    [Fact]
    public void Constructor_ValidatesTheRange()
    {
        Should.Throw<ArgumentException>(() => new DateRange(NextDay, Day, DateRangeEnd.Exclusive));
        Should.Throw<ArgumentOutOfRangeException>(() => new DateRange(Day, NextDay, (DateRangeEnd)9));
    }

    [Fact]
    public void Deconstruct_And_Equality()
    {
        var range = new DateRange(Day, NextDay, DateRangeEnd.Exclusive);
        var (start, end) = range;

        start.ShouldBe(Day);
        end.ShouldBe(NextDay);
        range.ShouldBe(new DateRange(Day, NextDay, DateRangeEnd.Exclusive));
        range.ShouldNotBe(new DateRange(Day, NextDay, DateRangeEnd.Inclusive));
    }

    [Fact]
    public void ToString_UsesIntervalNotation()
    {
        new DateRange(Day, NextDay, DateRangeEnd.Exclusive).ToString()
            .ShouldBe("[2026-02-15T00:00:00, 2026-02-16T00:00:00)");
        new DateRange(Day, NextDay.AddMilliseconds(-1), DateRangeEnd.Inclusive).ToString()
            .ShouldBe("[2026-02-15T00:00:00, 2026-02-15T23:59:59.999]");
    }

    [Fact]
    public void Json_RoundTripsWithNamesAndValidates()
    {
        var range = new DateRange(Day, NextDay, DateRangeEnd.Exclusive);

        var json = JsonSerializer.Serialize(range);
        json.ShouldBe("""{"Start":"2026-02-15T00:00:00","End":"2026-02-16T00:00:00","EndKind":"Exclusive"}""");
        JsonSerializer.Deserialize<DateRange>(json).ShouldBe(range);

        const string backwards = """{"Start":"2026-02-16T00:00:00","End":"2026-02-15T00:00:00","EndKind":"Inclusive"}""";
        Should.Throw<JsonException>(() => JsonSerializer.Deserialize<DateRange>(backwards))
            .InnerException.ShouldBeOfType<ArgumentException>();
        JsonSerializer.Serialize(range, JsonSerializerOptions.Web).ShouldStartWith("""{"start":""");
    }
}
