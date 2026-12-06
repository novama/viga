using Viga.IO.Paths;

namespace Viga.IO.Tests.Paths;

public class FilePathsTests
{
    private static readonly char Separator = Path.DirectorySeparatorChar;
    private static readonly string Emoji = char.ConvertFromUtf32(0x1F600);

    [Theory]
    [InlineData(@"C:\data\report.pdf")]
    [InlineData("/var/log/app.log")]
    [InlineData("relative/dir/../file.txt")]
    [InlineData(@"\\server\share\file.txt")]
    [InlineData("dir/")]
    [InlineData("C:")]
    [InlineData("./a")]
    [InlineData("a//b")]
    public void IsValidPath_AcceptsPortablePaths(string path) => FilePaths.IsValidPath(path).ShouldBeTrue();

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(@"C:\da:ta\x")]
    [InlineData("a/CON/b")]
    [InlineData("a/b./c")]
    [InlineData("a/<x>")]
    [InlineData("1:/x")]
    [InlineData(@"\\?\C:\x")]
    public void IsValidPath_RejectsPathsWithAnInvalidPart(string? path) => FilePaths.IsValidPath(path).ShouldBeFalse();

    [Theory]
    [InlineData(@"C:\da:ta\re?port.pdf", @"C:\da_ta\re_port.pdf")]
    [InlineData("a/./b/../c?", "a/./b/../c_")]
    [InlineData(@"/x\CON/y.", @"/x\_CON/y_")]
    [InlineData("//server/share/", "//server/share/")]
    public void ToValidPath_FixesEachPartAndKeepsTheSeparators(string path, string expected)
    {
        var result = FilePaths.ToValidPath(path, '_');

        result.ShouldBe(expected);
        FilePaths.IsValidPath(result).ShouldBeTrue();
    }

    [Fact]
    public void ToValidPath_RejectsEmptyPathsAndUnsafeReplacements()
    {
        Should.Throw<ArgumentNullException>(() => FilePaths.ToValidPath(null!, '_')).ParamName.ShouldBe("path");
        Should.Throw<ArgumentException>(() => FilePaths.ToValidPath("", '_')).ParamName.ShouldBe("path");

        // The replacement is checked even when the path needs no change.
        Should.Throw<ArgumentException>(() => FilePaths.ToValidPath("valid/path", '.')).ParamName.ShouldBe("replacement");
    }

    [Fact]
    public void EnsureTrailingSeparator_AddsOneOnlyWhenMissing()
    {
        FilePaths.EnsureTrailingSeparator("dir").ShouldBe("dir" + Separator);
        FilePaths.EnsureTrailingSeparator("dir" + Separator).ShouldBe("dir" + Separator);
        FilePaths.EnsureTrailingSeparator("dir/").ShouldBe("dir/");

        Should.Throw<ArgumentException>(() => FilePaths.EnsureTrailingSeparator("")).ParamName.ShouldBe("path");
        Should.Throw<ArgumentNullException>(() => FilePaths.EnsureTrailingSeparator(null!)).ParamName.ShouldBe("path");
    }

    [Fact]
    public void RemoveRoot_LeavesARelativePath()
    {
        var root = Path.GetPathRoot(Path.GetTempPath())!;

        FilePaths.RemoveRoot(Path.Combine(root, "a", "b")).ShouldBe(Path.Combine("a", "b"));
        FilePaths.RemoveRoot(Path.Combine("a", "b")).ShouldBe(Path.Combine("a", "b"));
        FilePaths.RemoveRoot(root).ShouldBe("");
        Should.Throw<ArgumentNullException>(() => FilePaths.RemoveRoot(null!)).ParamName.ShouldBe("path");
    }

    [Fact]
    public void RemoveRoot_RemovesWindowsDrivesAndShares()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Drive letters and UNC shares are Windows paths.");

        FilePaths.RemoveRoot(@"C:\a\b").ShouldBe(@"a\b");
        FilePaths.RemoveRoot(@"\\server\share\a\b").ShouldBe(@"a\b");
        FilePaths.RemoveRoot(@"C:a").ShouldBe("a");
    }

    [Fact]
    public void IsWithinDirectory_ChecksWholePartsAfterResolvingDotDot()
    {
        var directory = Path.Combine(Path.GetTempPath(), "viga-app");

        FilePaths.IsWithinDirectory(Path.Combine(directory, "x", "y.txt"), directory).ShouldBeTrue();
        FilePaths.IsWithinDirectory(directory, directory).ShouldBeTrue();
        FilePaths.IsWithinDirectory(directory + Separator, directory).ShouldBeTrue();
        FilePaths.IsWithinDirectory(directory, directory + Separator).ShouldBeTrue();
        FilePaths.IsWithinDirectory(Path.Combine(directory, "x", "..", "y"), directory).ShouldBeTrue();

        FilePaths.IsWithinDirectory(directory + "lication", directory).ShouldBeFalse();
        FilePaths.IsWithinDirectory(Path.Combine(directory, "..", "other"), directory).ShouldBeFalse();
        FilePaths.IsWithinDirectory(Path.Combine(directory, ".."), directory).ShouldBeFalse();
    }

    [Fact]
    public void IsWithinDirectory_AcceptsEverythingInsideTheRoot()
    {
        var root = Path.GetPathRoot(Path.GetTempPath())!;

        FilePaths.IsWithinDirectory(Path.Combine(root, "a"), root).ShouldBeTrue();
        FilePaths.IsWithinDirectory(root, root).ShouldBeTrue();
    }

    [Fact]
    public void IsWithinDirectory_FollowsTheLetterCaseRulesOfTheSystem()
    {
        var directory = Path.Combine(Path.GetTempPath(), "Viga-Case");
        var inside = Path.Combine(directory.ToUpperInvariant(), "file.txt");

        FilePaths.IsWithinDirectory(inside, directory).ShouldBe(OperatingSystem.IsWindows() || OperatingSystem.IsMacOS());
    }

    [Fact]
    public void IsWithinDirectory_RejectsEmptyArguments()
    {
        Should.Throw<ArgumentException>(() => FilePaths.IsWithinDirectory("", "dir")).ParamName.ShouldBe("path");
        Should.Throw<ArgumentException>(() => FilePaths.IsWithinDirectory("a", "")).ParamName.ShouldBe("directory");
        Should.Throw<ArgumentNullException>(() => FilePaths.IsWithinDirectory("a", null!)).ParamName.ShouldBe("directory");
    }

    [Fact]
    public void Abbreviate_KeepsTheFileNameAndTheStartOfTheDirectory()
    {
        var path = string.Join(Separator, "root", "folder1", "folder2", "report.pdf");

        FilePaths.Abbreviate(path, 100).ShouldBeSameAs(path);
        FilePaths.Abbreviate(path, path.Length).ShouldBe(path);
        FilePaths.Abbreviate(path, 20).ShouldBe($"root{Separator}f...{Separator}report.pdf");
    }

    [Theory]
    [InlineData("quarterly-report.pdf", 15, "quar...port.pdf")]
    [InlineData("averyveryverylongname.txt", 12, "ave...me.txt")]
    [InlineData("a.verylongextension", 8, "a.v...on")]
    [InlineData("abcdefghij", 5, "a...j")]
    public void Abbreviate_ShortensTheMiddleOfAFileName(string fileName, int maxLength, string expected) =>
        FilePaths.Abbreviate(fileName, maxLength).ShouldBe(expected);

    [Fact]
    public void Abbreviate_KeepsOneCharacterOfTheDirectory_WhenThatIsAllThatFits()
    {
        var path = "abcdef" + Separator + "x.txt";

        FilePaths.Abbreviate(path, 10).ShouldBe("a..." + Separator + "x.txt");
    }

    [Fact]
    public void Abbreviate_DropsAnExtensionThatLeavesOneCharacterOfTheName()
    {
        // Keeping ".txt" would leave "a...txt"; without it the name keeps more of itself.
        FilePaths.Abbreviate("abcdefgh.txt", 8).ShouldBe("abc...xt");
    }

    [Fact]
    public void Abbreviate_DoesNotStartTheTailInTheMiddleOfASurrogatePair()
    {
        var name = string.Concat(Enumerable.Repeat(Emoji, 6)) + ".txt";

        FilePaths.Abbreviate(name, 10).ShouldBe(Emoji + "....txt");
    }

    [Fact]
    public void Abbreviate_ShortensTheFileNameWhenTheDirectoryDoesNotFit()
    {
        var path = string.Join(Separator, "dir", "averyveryverylongname.txt");

        FilePaths.Abbreviate(path, 12).ShouldBe("ave...me.txt");
    }

    [Fact]
    public void Abbreviate_NeverExceedsTheLengthOrSplitsASurrogatePair()
    {
        var parts = new[] { "a", "dir", "longer-directory", "file.txt", Emoji + Emoji + "x", ".hidden", "x.y.z" };
        var random = new Random(5);
        for (var round = 0; round < 2_000; round++)
        {
            var path = string.Join(Separator, Enumerable.Range(0, random.Next(1, 6)).Select(_ => parts[random.Next(parts.Length)]));
            var maxLength = random.Next(5, 40);

            var result = FilePaths.Abbreviate(path, maxLength);

            result.Length.ShouldBeLessThanOrEqualTo(maxLength, path);
            HasLoneSurrogate(result).ShouldBeFalse($"'{path}' became '{result}'");
        }
    }

    [Fact]
    public void Abbreviate_RejectsALengthBelowFive()
    {
        Should.Throw<ArgumentOutOfRangeException>(() => FilePaths.Abbreviate("abcdefgh", 4)).ParamName.ShouldBe("maxLength");
        Should.Throw<ArgumentNullException>(() => FilePaths.Abbreviate(null!, 10)).ParamName.ShouldBe("path");
    }

    [Fact]
    public void GetUniqueFilePath_AddsTheLowestFreeNumber()
    {
        using var folder = new TemporaryDirectory();
        var path = Path.Combine(folder.Path, "report.pdf");

        FilePaths.GetUniqueFilePath(path).ShouldBe(path);

        folder.File("report.pdf");
        FilePaths.GetUniqueFilePath(path).ShouldBe(Path.Combine(folder.Path, "report (1).pdf"));

        folder.File("report (1).pdf");
        folder.File("report (2).pdf");
        FilePaths.GetUniqueFilePath(path).ShouldBe(Path.Combine(folder.Path, "report (3).pdf"));

        File.Delete(Path.Combine(folder.Path, "report (1).pdf"));
        FilePaths.GetUniqueFilePath(path).ShouldBe(Path.Combine(folder.Path, "report (1).pdf"));
    }

    [Fact]
    public void GetUniqueFilePath_TreatsDirectoriesAndNamesWithoutExtensionToo()
    {
        using var folder = new TemporaryDirectory();
        Directory.CreateDirectory(Path.Combine(folder.Path, "data"));
        folder.File(".gitignore");

        FilePaths.GetUniqueFilePath(Path.Combine(folder.Path, "data")).ShouldBe(Path.Combine(folder.Path, "data (1)"));
        FilePaths.GetUniqueFilePath(Path.Combine(folder.Path, ".gitignore"))
            .ShouldBe(Path.Combine(folder.Path, ".gitignore (1)"));
        FilePaths.GetUniqueFilePathByBinarySearch(Path.Combine(folder.Path, "data"))
            .ShouldBe(Path.Combine(folder.Path, "data (1)"));
    }

    [Fact]
    public void GetUniqueFilePath_KeepsThePathTextBeforeTheName()
    {
        using var folder = new TemporaryDirectory();
        folder.File("report.pdf");
        var path = folder.Path + Separator + Separator + "report.pdf";

        FilePaths.GetUniqueFilePath(path).ShouldBe(folder.Path + Separator + Separator + "report (1).pdf");
    }

    [Fact]
    public void GetUniqueFilePathByBinarySearch_FindsTheNextNumberAfterAContiguousRun()
    {
        using var folder = new TemporaryDirectory();
        var path = Path.Combine(folder.Path, "log.txt");
        FilePaths.GetUniqueFilePathByBinarySearch(path).ShouldBe(path);

        folder.File("log.txt");
        FilePaths.GetUniqueFilePathByBinarySearch(path).ShouldBe(Path.Combine(folder.Path, "log (1).txt"));

        for (var number = 1; number <= 10; number++)
        {
            folder.File($"log ({number}).txt");
            FilePaths.GetUniqueFilePathByBinarySearch(path)
                .ShouldBe(Path.Combine(folder.Path, $"log ({number + 1}).txt"), $"with {number} copies");
        }
    }

    [Fact]
    public void GetUniqueFilePathByBinarySearch_ReturnsAFreeNameAfterGaps()
    {
        using var folder = new TemporaryDirectory();
        folder.File("log.txt");
        foreach (var number in new[] { 1, 2, 4, 5, 6, 9, 13 })
        {
            folder.File($"log ({number}).txt");
        }

        var result = FilePaths.GetUniqueFilePathByBinarySearch(Path.Combine(folder.Path, "log.txt"));

        File.Exists(result).ShouldBeFalse();
        result.ShouldStartWith(Path.Combine(folder.Path, "log ("));
    }

    [Fact]
    public void GetUniqueFilePath_RejectsPathsWithoutAFileName()
    {
        foreach (var search in new Func<string, string>[] { FilePaths.GetUniqueFilePath, FilePaths.GetUniqueFilePathByBinarySearch })
        {
            Should.Throw<ArgumentNullException>(() => search(null!)).ParamName.ShouldBe("path");
            Should.Throw<ArgumentException>(() => search("")).ParamName.ShouldBe("path");
            Should.Throw<ArgumentException>(() => search("dir" + Separator)).ParamName.ShouldBe("path");
        }
    }

    private static bool HasLoneSurrogate(string text)
    {
        for (var index = 0; index < text.Length; index++)
        {
            if (char.IsHighSurrogate(text[index]) && index + 1 < text.Length && char.IsLowSurrogate(text[index + 1]))
            {
                index++;
            }
            else if (char.IsSurrogate(text[index]))
            {
                return true;
            }
        }

        return false;
    }
}
