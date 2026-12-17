using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging.Abstractions;
using Viga.IO.FileSystem;
using ReadmeSamples;

namespace Viga.IO.Tests.Docs;

public partial class ReadmeTests
{
    [Fact]
    public void ReadmeCodeBlocks_MatchTheCompiledExamples()
    {
        var root = FindRepositoryRoot();
        var readme = File.ReadAllText(Path.Combine(root, "src", "Viga.IO", "README.md"));
        readme += "\n" + File.ReadAllText(Path.Combine(root, "docs", "packages", "io.md"));
        var compiled = File.ReadAllLines(Path.Combine(root, "tests", "Viga.IO.Tests", "Docs", "ReadmeExamples.cs"))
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
    public async Task Examples_ProduceWhatTheReadmeSays()
    {
        ReadmeExamples.QuickStart().ShouldBe(((ushort)0xCDC5, 0x11E60398u, (ushort)0x29B1));

        using var inbox = new TemporaryDirectory();
        var csv = inbox.File("orders.csv");
        inbox.File("readme.txt");
        (await ReadmeExamples.WatchAsync(inbox.Path, NullLogger<FileWatcher>.Instance)).ShouldBe([csv]);

        using var queue = new TemporaryDirectory();
        var incoming = Directory.CreateDirectory(Path.Combine(queue.Path, "inbox")).FullName;
        var done = Directory.CreateDirectory(Path.Combine(queue.Path, "done")).FullName;
        (await ReadmeExamples.ProduceAndClaimAsync(incoming, Path.Combine(queue.Path, "processing"), done, "id;total",
            TestContext.Current.CancellationToken)).ShouldBe("id;total");
        File.Exists(Path.Combine(done, "orders.csv")).ShouldBeTrue();
        Directory.GetFileSystemEntries(incoming).ShouldBeEmpty();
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
