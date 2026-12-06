using System.Collections.ObjectModel;
using Viga.Security;

namespace Viga.Tests.Security;

public class RandomGeneratorTests
{
    private const int Draws = 400;

    [Fact]
    public void GetInt32Inclusive_IncludesTheUpperBoundEvenAtIntMaxValue()
    {
        var values = Draw(() => RandomGenerator.GetInt32Inclusive(int.MaxValue - 1, int.MaxValue));

        values.ShouldAllBe(value => value >= int.MaxValue - 1);
        values.ShouldContain(int.MaxValue);
        values.ShouldContain(int.MaxValue - 1);
    }

    [Fact]
    public void GetInt32Inclusive_HandlesEveryEdge()
    {
        RandomGenerator.GetInt32Inclusive(5, 5).ShouldBe(5);
        Draw(() => RandomGenerator.GetInt32Inclusive(int.MinValue, int.MinValue + 1)).ShouldContain(int.MinValue);
        Should.NotThrow(() => RandomGenerator.GetInt32Inclusive(int.MinValue, int.MaxValue));
        Should.Throw<ArgumentOutOfRangeException>(() => RandomGenerator.GetInt32Inclusive(2, 1));
    }

    [Fact]
    public void GetInt32Inclusive_CoversTheWholeRange()
    {
        Draw(() => RandomGenerator.GetInt32Inclusive(0, 9)).Distinct().Count().ShouldBe(10);
    }

    [Fact]
    public void GetNumericCode_FormatsWithTheInvariantCulture()
    {
        var codes = Draw(() => RandomGenerator.GetNumericCode(0, 999_999, "D6"));

        codes.ShouldAllBe(code => code.Length == 6 && code.All(char.IsAsciiDigit));
        int.Parse(RandomGenerator.GetNumericCode(10, 20), System.Globalization.CultureInfo.InvariantCulture)
            .ShouldBeInRange(10, 20);
        Should.Throw<FormatException>(() => RandomGenerator.GetNumericCode(1, 2, "Z"));
    }

    [Fact]
    public void RandomStrings_UseTheirAlphabet()
    {
        RandomGenerator.GetAlphanumericString(64).ShouldAllBe(c => char.IsAsciiLetterOrDigit(c));
        RandomGenerator.GetAlphabeticString(64).ShouldAllBe(c => char.IsAsciiLetter(c));
        RandomGenerator.GetNumericString(64).ShouldAllBe(c => char.IsAsciiDigit(c));
        RandomGenerator.GetNumericString(12).Length.ShouldBe(12);
        Should.Throw<ArgumentOutOfRangeException>(() => RandomGenerator.GetAlphanumericString(0));
    }

    [Fact]
    public void GetBoolean_ReturnsBothValues()
    {
        Draw(RandomGenerator.GetBoolean).Distinct().Count().ShouldBe(2);
    }

    [Fact]
    public void GetDouble_StaysInRange()
    {
        Draw(RandomGenerator.GetDouble).ShouldAllBe(value => value >= 0 && value < 1);
        Draw(() => RandomGenerator.GetDouble(-2.5, 2.5)).ShouldAllBe(value => value >= -2.5 && value < 2.5);
    }

    [Fact]
    public void GetDouble_HandlesTheWidestRange()
    {
        Draw(() => RandomGenerator.GetDouble(double.MinValue, double.MaxValue))
            .ShouldAllBe(value => double.IsFinite(value) && value < double.MaxValue);
    }

    [Fact]
    public void GetDouble_ValidatesTheBounds()
    {
        Should.Throw<ArgumentOutOfRangeException>(() => RandomGenerator.GetDouble(1, 1));
        Should.Throw<ArgumentOutOfRangeException>(() => RandomGenerator.GetDouble(double.NaN, 1));
        Should.Throw<ArgumentOutOfRangeException>(() => RandomGenerator.GetDouble(0, double.PositiveInfinity));
    }

    [Fact]
    public void Shuffle_KeepsTheItemsOfAnyList()
    {
        IList<int> list = new Collection<int>([.. Enumerable.Range(0, 50)]);

        RandomGenerator.Shuffle(list);

        list.Order().ShouldBe(Enumerable.Range(0, 50));
        Should.Throw<NotSupportedException>(() => RandomGenerator.Shuffle(new ReadOnlyCollection<int>([1, 2, 3])));
    }

    private static List<T> Draw<T>(Func<T> next)
    {
        return [.. Enumerable.Range(0, Draws).Select(_ => next())];
    }

    [Fact]
    public void Shuffle_RejectsReadOnlyListsOfAnySize()
    {
        Should.Throw<NotSupportedException>(() => RandomGenerator.Shuffle(new ReadOnlyCollection<int>([])));
        Should.Throw<NotSupportedException>(() => RandomGenerator.Shuffle(new ReadOnlyCollection<int>([1])));
    }
}
