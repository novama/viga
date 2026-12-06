using Viga.Comparisons;

namespace Viga.Tests.Comparisons;

public class ValueExtensionsTests
{
    [Fact]
    public void NotZero_WorksForAnyNumericType()
    {
        0.NotZero().ShouldBe(-1);
        5.NotZero().ShouldBe(5);
        0m.NotZero().ShouldBe(-1m);
        0.0.NotZero(1.5).ShouldBe(1.5);
        0u.NotZero(10u).ShouldBe(10u);
        ((short)0).NotZero().ShouldBe((short)-1);
    }

    [Fact]
    public void NotEqualTo_ReplacesTheUnwantedValue()
    {
        "N/A".NotEqualTo("N/A", "").ShouldBe("");
        "ok".NotEqualTo("N/A", "").ShouldBe("ok");
        (-1).NotEqualTo(-1, 0).ShouldBe(0);
    }

    [Theory]
    [InlineData(5, 10, 10)]
    [InlineData(15, 10, 15)]
    [InlineData(10, 10, 10)]
    public void NotLessThan_IsALowerBound(int value, int minimum, int expected)
    {
        value.NotLessThan(minimum).ShouldBe(expected);
    }

    [Theory]
    [InlineData(5, 10, 5)]
    [InlineData(15, 10, 10)]
    [InlineData(10, 10, 10)]
    public void NotGreaterThan_IsAnUpperBound(int value, int maximum, int expected)
    {
        value.NotGreaterThan(maximum).ShouldBe(expected);
    }

    [Fact]
    public void AlternateValues()
    {
        5.NotLessThan(10, 0).ShouldBe(0);
        10.NotLessThan(10, 0).ShouldBe(10);
        10.NotLessThanOrEqualTo(10, 0).ShouldBe(0);
        11.NotLessThanOrEqualTo(10, 0).ShouldBe(11);
        15.NotGreaterThan(10, 99).ShouldBe(99);
        10.NotGreaterThanOrEqualTo(10, 99).ShouldBe(99);
        9.NotGreaterThanOrEqualTo(10, 99).ShouldBe(9);
    }

    [Fact]
    public void Comparisons_WorkForDatesAndStrings()
    {
        var floor = new DateTime(2026, 1, 1);
        new DateTime(2025, 6, 1).NotLessThan(floor).ShouldBe(floor);
        "b".NotGreaterThan("a").ShouldBe("a");
        "b".NotLessThan("a").ShouldBe("b");
    }
}
