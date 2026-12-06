using System.Text;
using Viga.Text;

namespace Viga.Tests.Text;

public class CharAndBooleanExtensionsTests
{
    [Fact]
    public void ToUnicodeEscape_RoundTripsWithRegexDecode()
    {
        'A'.ToUnicodeEscape().ShouldBe(@"\u0041");
        'ñ'.ToUnicodeEscape().ParseUnicodeEscape().ShouldBe('ñ');
    }

    [Theory]
    [InlineData(' ', true)]
    [InlineData(',', true)]
    [InlineData('=', true)]
    [InlineData('a', false)]
    [InlineData('7', false)]
    public void IsWordTerminator(char value, bool expected)
    {
        value.IsWordTerminator().ShouldBe(expected);
    }

    [Theory]
    [InlineData('5', true)]
    [InlineData('-', true)]
    [InlineData('.', true)]
    [InlineData('a', false)]
    public void IsNumeric(char value, bool expected)
    {
        value.IsNumeric().ShouldBe(expected);
    }

    [Fact]
    public void IsAnyOf_AcceptsSpansArraysStringsAndSequences()
    {
        'b'.IsAnyOf('a', 'b').ShouldBeTrue();
        'b'.IsAnyOf("abc").ShouldBeTrue();
        char[] vowels = ['a', 'e'];
        'z'.IsAnyOf(vowels).ShouldBeFalse();
        'e'.IsAnyOf(new List<char> { 'e' }).ShouldBeTrue();
    }

    [Fact]
    public void Hex_UsesEncodingAndHyphens()
    {
        'ñ'.ToHyphenatedHex(Encoding.UTF8).ShouldBe("C3-B1");
        "AB".ToCharArray().ToHyphenatedHex(Encoding.UTF8).ShouldBe("41-42");
        Should.Throw<ArgumentNullException>(() => 'a'.ToHyphenatedHex(null!));
    }

    [Fact]
    public void ToYesNo()
    {
        true.ToYesNo().ShouldBe("Yes");
        false.ToYesNo().ShouldBe("No");
        true.ToYesNo("Sí", "No").ShouldBe("Sí");
    }
}
