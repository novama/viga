using System.Text.Json;
using System.Text.Json.Serialization;
using Viga.Time;

namespace Viga.Tests.Time;

// Edge cases found by the second pre-release review: overflow and the ends of the calendar.
public class TimeEdgeCaseTests
{
    private static readonly JsonSerializerOptions NoDuplicates = new() { AllowDuplicateProperties = false };

    private static readonly JsonSerializerOptions NoUnmappedMembers =
        new() { UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow };

    [Theory]
    [InlineData(5)]
    [InlineData(613_566_757)] // 7 * index overflowed to a small number and returned a wrong date.
    public void NthDayOfWeekInTheMonth_RejectsIndexesAboveFour(int index)
    {
        Should.Throw<ArgumentOutOfRangeException>(() =>
            new DateTime(2026, 12, 1).NthDayOfWeekInTheMonth(DayOfWeek.Monday, index));
    }

    [Fact]
    public void GetDateRange_WorksAtTheEndsOfTheCalendar()
    {
        var last = DateTime.MaxValue.GetDateRange(0, 0, DateRangeEnd.Inclusive);
        last.Start.ShouldBe(DateTime.MaxValue.Date);
        last.End.ShouldBe(new DateTime(9999, 12, 31, 23, 59, 59, 999));

        DateTime.MinValue.GetDateRange(0, 1, DateRangeEnd.Exclusive).End.ShouldBe(DateTime.MinValue.AddDays(2));
    }

    [Fact]
    public void GetDateRange_RejectsRangesOutsideTheCalendar()
    {
        Should.Throw<ArgumentOutOfRangeException>(() => DateTime.MaxValue.GetDateRange(0, 0, DateRangeEnd.Exclusive))
            .ParamName.ShouldBe("rangeEnd");
        Should.Throw<ArgumentOutOfRangeException>(() =>
            new DateTime(2026, 1, 1).GetDateRange(0, uint.MaxValue, DateRangeEnd.Inclusive)).ParamName.ShouldBe("daysAfter");
        Should.Throw<ArgumentOutOfRangeException>(() =>
            new DateTime(2026, 1, 1).GetDateRange(uint.MaxValue, 0, DateRangeEnd.Inclusive)).ParamName.ShouldBe("daysBefore");
    }

    [Fact]
    public void EveryDayOfWeekInRange_StopsAtTheLastDayOfTheCalendar()
    {
        var days = new DateTime(9999, 12, 25).EveryDayOfWeekInRange(DateTime.MaxValue, [DayOfWeek.Friday]);

        days.ShouldBe([new DateTime(9999, 12, 31)]);
    }

    [Fact]
    public void DateRange_RequiresEveryPropertyInJson()
    {
        const string withoutEndKind = """{"Start":"2026-01-01T00:00:00","End":"2026-01-02T00:00:00"}""";

        Should.Throw<JsonException>(() => JsonSerializer.Deserialize<DateRange>(withoutEndKind));
    }

    [Fact]
    public async Task DateRange_JsonStreamsWithUnknownPropertiesLargerThanTheBuffer()
    {
        const string item = """{"Start":"2026-01-01T00:00:00","Extra":{"a":[1,2]},"End":"2026-01-02T00:00:00","EndKind":"Exclusive"}""";
        var json = "[" + string.Join(",", Enumerable.Repeat(item, 400)) + "]";
        using var stream = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(json));

        var ranges = await JsonSerializer.DeserializeAsync<List<DateRange>>(stream,
            cancellationToken: TestContext.Current.CancellationToken);

        ranges!.Count.ShouldBe(400);
        ranges[399].EndKind.ShouldBe(DateRangeEnd.Exclusive);
    }

    [Fact]
    public void DateRange_JsonHonorsTheSerializerOptions()
    {
        var range = new DateRange(new DateTime(2026, 1, 1), new DateTime(2026, 1, 2), DateRangeEnd.Inclusive);

        var web = JsonSerializer.Serialize(range, JsonSerializerOptions.Web);
        web.ShouldBe("""{"start":"2026-01-01T00:00:00","end":"2026-01-02T00:00:00","endKind":"Inclusive"}""");
        const string mixedCase = """{"START":"2026-01-01T00:00:00","End":"2026-01-02T00:00:00","endkind":"Inclusive"}""";
        JsonSerializer.Deserialize<DateRange>(mixedCase, JsonSerializerOptions.Web).ShouldBe(range);

        const string duplicate = """{"Start":"2026-01-01T00:00:00","Start":"2025-01-01T00:00:00","End":"2026-01-02T00:00:00","EndKind":"Exclusive"}""";
        Should.Throw<JsonException>(() =>
            JsonSerializer.Deserialize<DateRange>(duplicate, NoDuplicates));

        const string extra = """{"Start":"2026-01-01T00:00:00","End":"2026-01-02T00:00:00","EndKind":"Exclusive","Extra":1}""";
        JsonSerializer.Deserialize<DateRange>(extra).EndKind.ShouldBe(DateRangeEnd.Exclusive);
        Should.Throw<JsonException>(() => JsonSerializer.Deserialize<DateRange>(extra,
            NoUnmappedMembers));
    }
}
