using System.Diagnostics;
using System.Globalization;
using System.Text;
using Viga.Text;
using Viga.Time;

namespace Viga.Tests.Text;

// Edge cases found by the second pre-release review: overflow at int.MaxValue, untrusted input,
// surrogate pairs and culture-dependent formats.
public class StringEdgeCaseTests
{
    private static readonly string Emoji = char.ConvertFromUtf32(0x1F600);

    [Fact]
    public void IsMailAddressValid_IsFastOnLongCraftedInput()
    {
        // The backtracking engine took about 20 s on 64 KB of "a.a.a...!" in the domain part.
        var crafted = "a@" + string.Concat(Enumerable.Repeat("a.", 32_000)) + "!";
        var withinLimit = "a@" + string.Concat(Enumerable.Repeat("a.", 120)) + "!";
        var watch = Stopwatch.StartNew();

        crafted.IsMailAddressValid().ShouldBeFalse();
        withinLimit.IsMailAddressValid().ShouldBeFalse();

        watch.Elapsed.ShouldBeLessThan(TimeSpan.FromSeconds(1));
    }

    [Fact]
    public void IsMailAddressValid_RejectsAddressesLongerThan254Characters()
    {
        var domain = "@example.com";
        (new string('a', 254 - domain.Length) + domain).IsMailAddressValid().ShouldBeTrue();
        (new string('a', 255 - domain.Length) + domain).IsMailAddressValid().ShouldBeFalse();
    }

    [Fact]
    public void IndexArithmetic_DoesNotOverflowAtIntMaxValue()
    {
        "aa".IndexOfRepeatedChar(int.MaxValue).ShouldBe(-1);
        "aa".IndexOfRepeatedChar('a', int.MaxValue).ShouldBe(-1);
        "aab".IndexOfRepeatedChar(1).ShouldBe(-1);
        "ab".SplitIntoSegments(int.MaxValue).ShouldBe(["ab"]);
    }

    [Theory]
    [InlineData("10000000000", true)]
    [InlineData("-00000000000000000000001", true)]
    [InlineData("+0", false)]
    [InlineData("1.0", false)]
    public void ParseAsBoolean_TreatsIntegersOfAnyLength(string value, bool expected)
    {
        value.ParseAsBoolean().ShouldBe(expected);
    }

    [Fact]
    public void Quote_TreatsALoneQuoteAsTheOpeningOne()
    {
        "\"".Quote().ShouldBe("\"\"");
        "\"a\"".Quote().ShouldBe("\"a\"");
    }

    [Fact]
    public void Truncation_NeverSplitsASurrogatePair()
    {
        var text = "a" + Emoji + "b";

        ("a" + Emoji).TruncateRight(2).ShouldBe("a");
        text.TruncateLeft(2).ShouldBe("b");
        ("abcdef" + Emoji + "ghij").TruncateWithEllipsis(10).ShouldBe("abcdef...");
        ("a" + Emoji + "cdefghij").TruncateWithEllipsisInMiddle(7).ShouldBe("a...hij");
        ("abcdefgh" + Emoji + "j").TruncateWithEllipsisInMiddle(7).ShouldBe("abc...j");
        foreach (var result in new[] { ("a" + Emoji).TruncateRight(2), text.TruncateLeft(2) })
        {
            result.EnumerateRunes().ShouldNotContain(Rune.ReplacementChar);
        }
    }

    [Fact]
    public void RemoveSpecialCharacters_DropsLettersWithoutAnUnaccentedForm()
    {
        "Øresund Łódź straße Peña".RemoveSpecialCharacters().ShouldBe("resund odz strae Pena");
    }

    [Fact]
    public void DateTimeFormats_KeepColonsInEveryCulture()
    {
        // fi-FI uses "." as its time separator, which an unquoted ":" in a format string turns into.
        var finnish = CultureInfo.GetCultureInfo("fi-FI");
        var moment = new DateTime(2026, 12, 1, 15, 45, 30, DateTimeKind.Unspecified);

        moment.ToString(DateTimeFormats.DateTime24, finnish).ShouldBe("2026-12-01 15:45:30");
        moment.ToString(DateTimeFormats.ShortTime24, finnish).ShouldBe("15:45");
    }

    [Theory]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    [InlineData(8)]
    [InlineData(9)]
    public void TruncateWithEllipsisInMiddle_LosesAtMostOneCharacterOnSurrogatePairs(int length)
    {
        var emojis = string.Concat(Enumerable.Repeat(Emoji, 8));

        var result = emojis.TruncateWithEllipsisInMiddle(length);

        result.Length.ShouldBeInRange(length - 1, length);
        result.ShouldContain("...");
        result.Replace("...", string.Empty, StringComparison.Ordinal).ShouldNotBeEmpty();
        result.EnumerateRunes().ShouldNotContain(Rune.ReplacementChar);
    }

    [Theory]
    [InlineData("_hello", "_hello", "_Hello")]
    [InlineData("__a__b__", "__a__B__", "__A__B__")]
    [InlineData("-x-y-", "-x-Y-", "-X-Y-")]
    [InlineData("hello_", "hello_", "Hello_")]
    public void CamelAndPascalCase_KeepLeadingAndTrailingSeparators(string input, string camel, string pascal)
    {
        input.ToCamelCase(false).ShouldBe(camel);
        input.ToPascalCase(false).ShouldBe(pascal);
    }

    [Theory]
    [InlineData("//server//share", "//server/share")]
    [InlineData(@"\\server\\share", "//server/share")]
    public void NormalizeUri_KeepsALeadingDoubleSlash(string value, string expected)
    {
        value.NormalizeUri().ShouldBe(expected);
    }

    [Theory]
    [InlineData("http://1.2")]
    [InlineData("http://0x7f.1")]
    [InlineData(@"http:\\example.com")]
    [InlineData("http://example.com/a b")]
    [InlineData("http://\u00A0example.com")]
    public void IsUrlValid_RejectsTextThatUriOnlyAcceptsAfterRewriting(string value)
    {
        value.IsUrlValid().ShouldBeFalse();
    }
}
