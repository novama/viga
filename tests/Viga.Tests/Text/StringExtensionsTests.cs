using System.Globalization;
using System.Text;
using Viga.Text;

namespace Viga.Tests.Text;

public class StringExtensionsTests
{
    [Fact]
    public void IsNotNullOrEmpty_And_IsNotNullOrWhiteSpace()
    {
        string? missing = null;
        missing.IsNotNullOrEmpty().ShouldBeFalse();
        " ".IsNotNullOrEmpty().ShouldBeTrue();
        " ".IsNotNullOrWhiteSpace().ShouldBeFalse();
        "a".IsNotNullOrWhiteSpace().ShouldBeTrue();
    }

    [Fact]
    public void ExtractDigits_KeepsDigitsAndExtras()
    {
        "ID-00 42x".ExtractDigits().ShouldBe("0042");
        "$1,234.50".ExtractDigits(".").ShouldBe("1234.50");
        ((string?)null).ExtractDigits().ShouldBeEmpty();
    }

    [Fact]
    public void TryExtractInteger_ParsesDigitsOnly()
    {
        "ID-0042".TryExtractInteger(out var number).ShouldBeTrue();
        number.ShouldBe(42);
        "none".TryExtractInteger(out number).ShouldBeFalse();
        "99999999999".TryExtractInteger(out number).ShouldBeFalse();
        number.ShouldBe(0);
    }

    [Fact]
    public void TryExtractDecimal_UsesInvariantCulture()
    {
        var previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("es-CR");
            "Total: $1,234.50".TryExtractDecimal(".,", out var amount).ShouldBeTrue();
            amount.ShouldBe(1234.50m);
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }

        "1.2.3".TryExtractDecimal(".", out _).ShouldBeFalse();
    }

    [Theory]
    [InlineData("1", true)]
    [InlineData("007", true)]
    [InlineData("0", false)]
    [InlineData("000", false)]
    [InlineData("-1", false)]
    [InlineData("1.5", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void IsNaturalNumber(string? value, bool expected)
    {
        value.IsNaturalNumber().ShouldBe(expected);
    }

    [Theory]
    [InlineData("0", true)]
    [InlineData("-42", true)]
    [InlineData("-", false)]
    [InlineData("4-2", false)]
    [InlineData("+1", false)]
    [InlineData(null, false)]
    public void IsIntegerNumber(string? value, bool expected)
    {
        value.IsIntegerNumber().ShouldBe(expected);
    }

    [Theory]
    [InlineData(" yes ", true)]
    [InlineData("ALLOW", true)]
    [InlineData("-1", true)]
    [InlineData("0", false)]
    [InlineData("false", false)]
    [InlineData("TRUE", true)]
    [InlineData("maybe", false)]
    [InlineData(null, false)]
    public void ParseAsBoolean_UsesDefaults(string? value, bool expected)
    {
        value.ParseAsBoolean().ShouldBe(expected);
    }

    [Fact]
    public void ParseAsBoolean_UsesCustomWords()
    {
        "sí".ParseAsBoolean(["Sí", "Verdadero"]).ShouldBeTrue();
        "yes".ParseAsBoolean(["Sí"]).ShouldBeFalse();
    }

    [Fact]
    public void SplitIntoSegments_SplitsBySize()
    {
        "abcdefg".SplitIntoSegments(3).ShouldBe(["abc", "def", "g"]);
        "abc".SplitIntoSegments(3).ShouldBe(["abc"]);
        ((string?)null).SplitIntoSegments(3).ShouldBe([string.Empty]);
        Should.Throw<ArgumentOutOfRangeException>(() => "a".SplitIntoSegments(0));
    }

    [Fact]
    public void AppendColon()
    {
        "Name".AppendColon().ShouldBe("Name:");
        "".AppendColon().ShouldBeEmpty();
    }

    [Fact]
    public void ContainsAnyOf_IgnoresCase()
    {
        "Final Invoice.pdf".ContainsAnyOf(["draft", "INVOICE"]).ShouldBeTrue();
        "Notes.txt".ContainsAnyOf(["draft", ""]).ShouldBeFalse();
    }

    [Fact]
    public void RankByPreferredWords_ReturnsIndexOrSentinel()
    {
        string[] words = ["final", "draft"];
        "Report DRAFT".RankByPreferredWords(words).ShouldBe(1);
        "Report final draft".RankByPreferredWords(words).ShouldBe(0);
        "Report".RankByPreferredWords(words).ShouldBe(20);
    }

    [Fact]
    public void UnescapeControlCharacters_UnescapesSequences()
    {
        @"a\tb\r\nc".UnescapeControlCharacters().ShouldBe("a\tb\r\nc");
    }

    [Fact]
    public void CharacterFilters()
    {
        "a b\tc".RemoveWhiteSpace().ShouldBe("abc");
        "a b".ReplaceWhiteSpace('_').ShouldBe("a_b");
        "a\u0001b".RemoveControlCharacters().ShouldBe("ab");
        "a\u0001b".ReplaceControlCharacters().ShouldBe("a b");
        "a1b2".RemoveCharacters(char.IsDigit).ShouldBe("ab");
        "a1b2".ReplaceCharacters('#', char.IsDigit).ShouldBe("a#b#");
        Should.Throw<ArgumentNullException>(() => "a".RemoveCharacters(null!));
    }

    [Fact]
    public void LineBreaks_AreHandledOnEveryPlatform()
    {
        "a\r\nb\nc\rd".RemoveLineBreaks().ShouldBe("abcd");
        "a\r\nb\nc\rd".ReplaceLineBreaks(' ').ShouldBe("a b c d");
    }

    [Fact]
    public void RemoveNullTerminator_CutsAtFirstNull()
    {
        "abc\0junk".RemoveNullTerminator().ShouldBe("abc");
        "abc".RemoveNullTerminator().ShouldBe("abc");
    }

    [Fact]
    public void CollapseRepeats_CollapsesAdjacentRepeats()
    {
        "a//b////c".CollapseRepeats("/").ShouldBe("a/b/c");
        "a//b".CollapseRepeats(null).ShouldBe("a//b");
    }

    [Fact]
    public void Quote_AddsOnlyMissingQuotes()
    {
        "abc".Quote().ShouldBe("\"abc\"");
        "\"abc".Quote().ShouldBe("\"abc\"");
        "abc".Quote('\'').ShouldBe("'abc'");
        "abc".Quote('\0').ShouldBe("abc");
        "".Quote().ShouldBeEmpty();
    }

    [Theory]
    [InlineData("ABC 1!", true, false)]
    [InlineData("abc 1!", false, true)]
    [InlineData("Abc", false, false)]
    [InlineData("  ", false, false)]
    public void AreAllCharactersUpperOrLower(string value, bool upper, bool lower)
    {
        value.AreAllCharactersUpper().ShouldBe(upper);
        value.AreAllCharactersLower().ShouldBe(lower);
    }

    [Fact]
    public void AreAllCharactersLetters()
    {
        " Peña ".AreAllCharactersLetters().ShouldBeTrue();
        "Hi!".AreAllCharactersLetters().ShouldBeFalse();
        "Hi!".AreAllCharactersLetters(true).ShouldBeTrue();
        "Hi 2".AreAllCharactersLetters(true).ShouldBeFalse();
    }

    [Fact]
    public void ParseUnicodeEscape_And_TryParseUnicodeEscape()
    {
        @"\u0041".ParseUnicodeEscape().ShouldBe('A');
        "0x00F1".ParseUnicodeEscape().ShouldBe('ñ');
        "41".ParseUnicodeEscape().ShouldBe('A');
        Should.Throw<FormatException>(() => "zz".ParseUnicodeEscape());

        @"\u00f1".TryParseUnicodeEscape(out var character).ShouldBeTrue();
        character.ShouldBe('ñ');
        "12345".TryParseUnicodeEscape(out _).ShouldBeFalse();
        ((string?)null).TryParseUnicodeEscape(out _).ShouldBeFalse();
    }

    [Fact]
    public void Base64_RoundTrips()
    {
        "Peña".Base64Encode(Encoding.UTF8).ShouldBe("UGXDsWE=");
        "UGXDsWE=".Base64Decode(Encoding.UTF8).ShouldBe("Peña");

        // Data written by Novutils 1.x (UTF-16) stays readable with Encoding.Unicode.
        "UABlAPEAYQA=".Base64Decode(Encoding.Unicode).ShouldBe("Peña");
        Should.Throw<ArgumentNullException>(() => "AB".Base64Encode(null!));
    }

    [Fact]
    public void CapitalizeFirstChar()
    {
        "élan vital".CapitalizeFirstChar().ShouldBe("Élan vital");
        "  ".CapitalizeFirstChar().ShouldBeEmpty();
    }

    [Theory]
    [InlineData("hello world", "helloWorld", "HelloWorld")]
    [InlineData("  hello_big-WORLD ", "helloBigWorld", "HelloBigWorld")]
    [InlineData("", "", "")]
    [InlineData("helloWorld", "helloWorld", "HelloWorld")]
    [InlineData("HTTPServer", "httpServer", "HttpServer")]
    [InlineData("HTTP_SERVER", "httpServer", "HttpServer")]
    public void CamelAndPascalCase(string input, string camel, string pascal)
    {
        input.ToCamelCase().ShouldBe(camel);
        input.ToPascalCase().ShouldBe(pascal);
    }

    [Fact]
    public void CamelAndPascalCase_CanKeepSeparators()
    {
        "hello world".ToCamelCase(false).ShouldBe("hello World");
        "hello world".ToPascalCase(false).ShouldBe("Hello World");
    }

    [Theory]
    [InlineData("Hello WorldWide", "hello_world_wide", "hello-world-wide")]
    [InlineData("userId2Name", "user_id2_name", "user-id2-name")]
    [InlineData("already_snake-kebab", "already_snake_kebab", "already-snake-kebab")]
    [InlineData("HTTPServer", "http_server", "http-server")]
    [InlineData("  a  b ", "a_b", "a-b")]
    public void SnakeAndKebabCase(string input, string snake, string kebab)
    {
        input.ToSnakeCase().ShouldBe(snake);
        input.ToKebabCase().ShouldBe(kebab);
    }

    [Fact]
    public void Truncate()
    {
        "abcdef".TruncateLeft(2).ShouldBe("ef");
        "abcdef".TruncateRight(2).ShouldBe("ab");
        "ab".TruncateRight(5).ShouldBe("ab");
        Should.Throw<ArgumentOutOfRangeException>(() => "a".TruncateLeft(-1));
    }

    [Fact]
    public void CenterText_BiasesLeftAndHandlesLines()
    {
        "ab".CenterText(5).ShouldBe(" ab  ");
        "abcdef".CenterText(3).ShouldBe("abc");
        "a\nbb\n".CenterText(4, '*').ShouldBe("*a**" + Environment.NewLine + "*bb*" + Environment.NewLine);
    }

    [Fact]
    public void EnsureStart()
    {
        "path".EnsureStart('/').ShouldBe("/path");
        "///path".EnsureStart('/').ShouldBe("///path");
        "///path".EnsureStart('/', true).ShouldBe("/path");
        "///".EnsureStart('/', true).ShouldBe("/");
        "path".EnsureStart("./").ShouldBe("./path");
        "./path".EnsureStart("./").ShouldBe("./path");
        "".EnsureStart('/').ShouldBeEmpty();
    }

    [Fact]
    public void EnsureEnd()
    {
        "dir".EnsureEnd('/').ShouldBe("dir/");
        "dir///".EnsureEnd('/', true).ShouldBe("dir/");
        "///".EnsureEnd('/', true).ShouldBe("/");
        "file".EnsureEnd(".txt").ShouldBe("file.txt");
        "file.txt".EnsureEnd(".txt").ShouldBe("file.txt");
    }

    [Fact]
    public void ReverseText_KeepsTextElementsTogether()
    {
        "abc".ReverseText().ShouldBe("cba");
        "an\u0303b".ReverseText().ShouldBe("bn\u0303a");
        "a\U0001F600b".ReverseText().ShouldBe("b\U0001F600a");
    }

    [Fact]
    public void IndexOfRepeatedChar()
    {
        "abccdd".IndexOfRepeatedChar().ShouldBe(2);
        "abccdd".IndexOfRepeatedChar(3).ShouldBe(4);
        "abccdd".IndexOfRepeatedChar('d').ShouldBe(4);
        "abccdd".IndexOfRepeatedChar('c', 3).ShouldBe(-1);
        "abc".IndexOfRepeatedChar().ShouldBe(-1);
        "aa".IndexOfRepeatedChar('\0').ShouldBe(-1);
    }

    [Fact]
    public void TrimWithEllipsis()
    {
        "abcdefghijkl".TruncateWithEllipsisInMiddle(10).ShouldBe("abcd...jkl");
        "abcdefghijkl".TruncateWithEllipsisInMiddle(11).ShouldBe("abcd...ijkl");
        "abcdefghijkl".TruncateWithEllipsis(8).ShouldBe("abcde...");
        "abcdefghijkl".TruncateWithEllipsis(1).ShouldBe("ab...");
        " short ".TruncateWithEllipsis(10).ShouldBe("short");
    }

    [Theory]
    [InlineData("ana.perez@example.co.cr", true)]
    [InlineData("first.last+tag@sub.example.com", true)]
    [InlineData("contact me at ana@example.com today", false)]
    [InlineData("no-at-sign.com", false)]
    [InlineData("ana@example.com\n", false)]
    [InlineData(null, false)]
    public void IsMailAddressValid(string? value, bool expected)
    {
        value.IsMailAddressValid().ShouldBe(expected);
    }

    [Theory]
    [InlineData("https://www.example.com/path?q=1", true)]
    [InlineData("http://example.co.cr:8080", true)]
    [InlineData("https://Example.com", true)]
    [InlineData("https://example.technology", true)]
    [InlineData("http://localhost:5000", true)]
    [InlineData("http://127.0.0.1/api", true)]
    [InlineData("http://192.168.1.10/api", true)]
    [InlineData("http://[::1]:8080/", true)]
    [InlineData("https://peña.cr", true)]
    [InlineData("http://intranet", false)]
    [InlineData("http://example.", false)]
    [InlineData(" https://example.com", false)]
    [InlineData("ftp://example.com", false)]
    [InlineData("example.com", false)]
    [InlineData("/relative/path", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void IsUrlValid(string? value, bool expected)
    {
        value.IsUrlValid().ShouldBe(expected);
    }

    [Fact]
    public void NormalizeUri_And_NormalizeUncPath()
    {
        @" https://host//a\\b//c ".NormalizeUri().ShouldBe("https://host/a/b/c");
        "a//b".NormalizeUri().ShouldBe("a/b");
        "https://a.com//login?next=https://b.com/x#a//b".NormalizeUri()
            .ShouldBe("https://a.com/login?next=https://b.com/x#a//b");
        "//server//share/dir".NormalizeUncPath().ShouldBe(@"\\server\share\dir");
        @"server\share".NormalizeUncPath().ShouldBe(@"\\server\share");
    }

    [Theory]
    [InlineData("FirstName", "First Name")]
    [InlineData("HTTPStatusCode", "HTTP Status Code")]
    [InlineData("camelCase", "camel Case")]
    [InlineData("HTTPStatusCode2Text", "HTTP Status Code2 Text")]
    [InlineData("snake_case-and kebab", "snake case and kebab")]
    public void SplitCamelCaseIntoWords(string value, string expected)
    {
        value.SplitCamelCaseIntoWords().ShouldBe(expected);
    }

    [Fact]
    public void RemoveSpecialCharacters_DropsAccentsAndSymbols()
    {
        " Peña & Ñandú #1 ".RemoveSpecialCharacters().ShouldBe("Pena  Nandu 1");
    }

    [Fact]
    public void ToHexString()
    {
        "AB".ToHexString(Encoding.UTF8).ShouldBe("4142");
        "ñ".ToHexString(Encoding.UTF8).ShouldBe("C3B1");
    }

    [Fact]
    public void AddRandomHexText_FillsToLength()
    {
        var appended = "abc".AddRandomHexText(10);
        appended.Length.ShouldBe(10);
        appended.ShouldStartWith("abc");
        appended[3..].ShouldBe(appended[3..].ToUpperInvariant());

        var before = "abcdefghij".AddRandomHexText(8, true, true);
        before.Length.ShouldBe(8);
        before.ShouldEndWith("abcd");
        before[..4].ShouldBe(before[..4].ToLowerInvariant());

        "x".AddRandomHexText(80).Length.ShouldBe(80);
        ((string?)null).AddRandomHexText(6).Length.ShouldBe(6);
    }

    [Fact]
    public void ToUpperAndLowerAll()
    {
        string[] values = ["iç", "Ab"];
        values.ToUpperInvariantAll().ShouldBe(["IÇ", "AB"]);
        new[] { "a", null }.ToUpperInvariantAll().ShouldBe(["A", ""]);
        values.ToLowerInvariantAll().ShouldBe(["iç", "ab"]);
        values.ToUpperAll(new CultureInfo("tr-TR")).First().ShouldBe("İÇ");
    }
}
