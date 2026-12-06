using System.Text;
using Viga.IO.Paths;

namespace Viga.IO.Tests.Paths;

public class FileNameExtensionsTests
{
    private static readonly string Emoji = char.ConvertFromUtf32(0x1F600);

    [Theory]
    [InlineData("report.pdf")]
    [InlineData("a")]
    [InlineData(".gitignore")]
    [InlineData("name with spaces.txt")]
    [InlineData(" leading space")]
    [InlineData("a.b.c")]
    [InlineData("COM10")]
    [InlineData("CONSOLE.txt")]
    [InlineData("LPT")]
    [InlineData("año-2026.csv")]
    public void IsValidFileName_AcceptsPortableNames(string name) => name.IsValidFileName().ShouldBeTrue();

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData(".")]
    [InlineData("..")]
    [InlineData("name.")]
    [InlineData("name ")]
    [InlineData("a/b")]
    [InlineData("a\\b")]
    [InlineData("a:b")]
    [InlineData("a*b")]
    [InlineData("a?b")]
    [InlineData("a\"b")]
    [InlineData("a<b")]
    [InlineData("a>b")]
    [InlineData("a|b")]
    [InlineData("a\tb")]
    [InlineData("CON")]
    [InlineData("con.txt")]
    [InlineData("Nul.tar.gz")]
    [InlineData("NUL .txt")]
    [InlineData("aux")]
    [InlineData("PRN.log")]
    [InlineData("COM1")]
    [InlineData("com0.txt")]
    [InlineData("lpt9.log")]
    public void IsValidFileName_RejectsNamesThatSomeSystemRefuses(string? name) => name.IsValidFileName().ShouldBeFalse();

    [Fact]
    public void IsValidFileName_RejectsControlCharactersAndSuperscriptDeviceNames()
    {
        for (var code = 0; code < 32; code++)
        {
            ("a" + (char)code).IsValidFileName().ShouldBeFalse($"U+{code:X4}");
        }

        ("COM" + (char)0xB9).IsValidFileName().ShouldBeFalse();
        ("lpt" + (char)0xB3 + ".txt").IsValidFileName().ShouldBeFalse();
    }

    [Fact]
    public void IsValidFileName_LimitsTheNameTo255Utf8Bytes()
    {
        new string('a', 255).IsValidFileName().ShouldBeTrue();
        new string('a', 256).IsValidFileName().ShouldBeFalse();

        // 128 characters, but 256 bytes in UTF-8.
        string.Concat(Enumerable.Repeat("é", 128)).IsValidFileName().ShouldBeFalse();
        string.Concat(Enumerable.Repeat("é", 127)).IsValidFileName().ShouldBeTrue();
    }

    [Fact]
    public void ContainsRemoveAndReplace_WorkOnInvalidCharactersOnly()
    {
        "a<b>c.txt".ContainsInvalidFileNameChars().ShouldBeTrue();
        "abc.txt.".ContainsInvalidFileNameChars().ShouldBeFalse();

        "a<b>c?.txt".RemoveInvalidFileNameChars().ShouldBe("abc.txt");
        "a<b>c?.txt".ReplaceInvalidFileNameChars('-').ShouldBe("a-b-c-.txt");
        "a/b".ReplaceInvalidFileNameChars('.').ShouldBe("a.b");

        const string valid = "clean.txt";
        valid.RemoveInvalidFileNameChars().ShouldBeSameAs(valid);
        valid.ReplaceInvalidFileNameChars('_').ShouldBeSameAs(valid);
    }

    [Fact]
    public void ContainsRemoveAndReplace_RejectNullAndAnInvalidReplacement()
    {
        string name = null!;
        Should.Throw<ArgumentNullException>(() => name.ContainsInvalidFileNameChars()).ParamName.ShouldBe("name");
        Should.Throw<ArgumentNullException>(() => name.RemoveInvalidFileNameChars()).ParamName.ShouldBe("name");
        Should.Throw<ArgumentNullException>(() => name.ReplaceInvalidFileNameChars('_')).ParamName.ShouldBe("name");
        Should.Throw<ArgumentException>(() => "a".ReplaceInvalidFileNameChars('/')).ParamName.ShouldBe("replacement");
        Should.Throw<ArgumentException>(() => "a".ReplaceInvalidFileNameChars('\0')).ParamName.ShouldBe("replacement");
    }

    [Theory]
    [InlineData("a/b", "a_b")]
    [InlineData("re:port?.pdf", "re_port_.pdf")]
    [InlineData("name.", "name_")]
    [InlineData("name. .", "name___")]
    [InlineData(".", "_")]
    [InlineData("..", "__")]
    [InlineData("a?.", "a__")]
    [InlineData("CON", "_CON")]
    [InlineData("con.txt", "_con.txt")]
    [InlineData("NUL .tar.gz", "_NUL .tar.gz")]
    [InlineData("CON.", "CON_")]
    public void ToValidFileName_FixesEachRule(string name, string expected)
    {
        var result = name.ToValidFileName('_');

        result.ShouldBe(expected);
        result.IsValidFileName().ShouldBeTrue();
    }

    [Fact]
    public void ToValidFileName_ReturnsAValidNameUnchanged()
    {
        const string name = "report.pdf";
        name.ToValidFileName('_').ShouldBeSameAs(name);
    }

    [Fact]
    public void ToValidFileName_ShortensLongNamesKeepingTheExtension()
    {
        (new string('a', 300) + ".txt").ToValidFileName('_').ShouldBe(new string('a', 251) + ".txt");

        // Two-byte characters: 251 bytes leave room for 125 of them.
        (string.Concat(Enumerable.Repeat("é", 200)) + ".txt").ToValidFileName('_')
            .ShouldBe(string.Concat(Enumerable.Repeat("é", 125)) + ".txt");
    }

    [Fact]
    public void ToValidFileName_NeverSplitsASurrogatePair()
    {
        var result = string.Concat(Enumerable.Repeat(Emoji, 100)).ToValidFileName('_');

        result.ShouldBe(string.Concat(Enumerable.Repeat(Emoji, 63)));
        Encoding.UTF8.GetByteCount(result).ShouldBe(252);
    }

    [Fact]
    public void ToValidFileName_DropsAnExtensionTooLongToKeep_AndFixesTheNewEnd()
    {
        ("a." + new string('b', 300)).ToValidFileName('_').ShouldBe("a." + new string('b', 253));

        // The cut lands right after a space, which must not end the name.
        (new string('a', 254) + " " + new string('b', 10)).ToValidFileName('_').ShouldBe(new string('a', 254) + "_");
    }

    [Fact]
    public void ToValidFileName_DropsAnExtensionThatLeavesNoRoomForTheName()
    {
        // The extension alone takes 254 bytes: keeping it would leave one byte for the name.
        ("abc." + new string('b', 253)).ToValidFileName('_').ShouldBe("abc." + new string('b', 251));
    }

    [Fact]
    public void ToValidFileName_AlwaysGivesAValidName()
    {
        const string alphabet = "ab. /\\:*?\"<>|\tCONPRNULX1é";
        var random = new Random(255);
        for (var round = 0; round < 2_000; round++)
        {
            var length = random.Next(1, round % 10 == 0 ? 400 : 12);
            var name = new string([.. Enumerable.Range(0, length).Select(_ => alphabet[random.Next(alphabet.Length)])]);
            if (round % 7 == 0)
            {
                name += Emoji;
            }

            var result = name.ToValidFileName('_');
            result.IsValidFileName().ShouldBeTrue($"'{name}' became '{result}'");
        }
    }

    [Fact]
    public void ToValidFileName_RejectsEmptyNamesAndUnsafeReplacements()
    {
        string name = null!;
        Should.Throw<ArgumentNullException>(() => name.ToValidFileName('_')).ParamName.ShouldBe("name");
        Should.Throw<ArgumentException>(() => string.Empty.ToValidFileName('_')).ParamName.ShouldBe("name");
        foreach (var replacement in new[] { '.', ' ', '/', ':', '\0' })
        {
            Should.Throw<ArgumentException>(() => "valid.txt".ToValidFileName(replacement)).ParamName.ShouldBe("replacement");
        }
    }
}
