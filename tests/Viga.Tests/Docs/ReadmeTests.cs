using System.Text.RegularExpressions;
using ReadmeSamples;

namespace Viga.Tests.Docs;

public partial class ReadmeTests
{
    [Fact]
    public void ReadmeCodeBlocks_MatchTheCompiledExamples()
    {
        var root = FindRepositoryRoot();
        var readme = File.ReadAllText(Path.Combine(root, "src", "Viga", "README.md"));
        readme += "\n" + File.ReadAllText(Path.Combine(root, "docs", "packages", "core.md"));
        var compiled = File.ReadAllLines(Path.Combine(root, "tests", "Viga.Tests", "Docs", "ReadmeExamples.cs"))
            .Select(line => line.Trim())
            .ToList();

        var blocks = CodeBlockRegex().Matches(readme);
        blocks.Count.ShouldBeGreaterThan(0);

        // Each README block must appear in ReadmeExamples.cs line by line and in the same order; a README
        // line that is missing or moved is untested documentation.
        var missing = new List<string>();
        foreach (Match block in blocks)
        {
            var position = 0;
            foreach (var line in block.Groups["code"].Value.Split('\n').Select(line => line.Trim()))
            {
                if (line.Length == 0)
                {
                    continue;
                }

                var found = compiled.IndexOf(line, position);
                if (found < 0)
                {
                    missing.Add(line);
                }
                else
                {
                    position = found + 1;
                }
            }
        }

        missing.ShouldBeEmpty();
    }

    [Fact]
    public void Examples_ProduceWhatTheReadmeSays()
    {
        ReadmeExamples.QuickStart().ShouldBe("Listening on 8080");

        var invoice = new Invoice(new DateTime(2026, 2, 15, 9, 0, 0), new DateTime(2026, 2, 15, 23, 30, 0));
        var (day, paidSameDay, lastFriday) = ReadmeExamples.Dates(invoice, TimeProvider.System);
        day.Start.ShouldBe(new DateTime(2026, 2, 15));
        day.End.ShouldBe(new DateTime(2026, 2, 16));
        paidSameDay.ShouldBeTrue();
        lastFriday.DayOfWeek.ShouldBe(DayOfWeek.Friday);

        var (_, code) = ReadmeExamples.Metadata();
        code.Length.ShouldBe(6);
        code.ShouldAllBe(character => char.IsAsciiDigit(character));
    }

    private static string FindRepositoryRoot()
    {
        // Walk up from the test output folder; source paths are remapped in CI builds.
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Viga.slnx")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new InvalidOperationException("The repository root was not found.");
    }

    [GeneratedRegex(@"```csharp\r?\n(?<code>.*?)```", RegexOptions.Singleline)]
    private static partial Regex CodeBlockRegex();
}
