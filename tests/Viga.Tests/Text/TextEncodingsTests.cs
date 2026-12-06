using System.Text;
using Viga.Text;

namespace Viga.Tests.Text;

public sealed class TextEncodingsTests : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("viga-tests-").FullName;

    public void Dispose()
    {
        Directory.Delete(_directory, true);
    }

    [Theory]
    [InlineData("utf-8", true, "utf-8")]
    [InlineData("utf-16", true, "utf-16")]
    [InlineData("utf-16BE", true, "utf-16BE")]
    [InlineData("utf-32", true, "utf-32")]
    [InlineData("utf-8", false, "utf-8")]
    public void DetectFileEncoding_ReadsTheByteOrderMark(string writtenWith, bool withBom, string expected)
    {
        var encoding = Encoding.GetEncoding(writtenWith);
        var path = Path.Combine(_directory, "file.txt");
        var preamble = withBom ? encoding.GetPreamble() : [];
        File.WriteAllBytes(path, [.. preamble, .. encoding.GetBytes("Peña")]);

        var detected = TextEncodings.DetectFileEncoding(path);
        detected.WebName.ShouldBe(expected);

        // Writing the file back with the result keeps its byte order mark, or its lack of one.
        detected.GetPreamble().ShouldBe(preamble);
    }

    [Fact]
    public void DetectFileEncoding_ValidatesThePath()
    {
        Should.Throw<ArgumentException>(() => TextEncodings.DetectFileEncoding(""));
        Should.Throw<FileNotFoundException>(() => TextEncodings.DetectFileEncoding(Path.Combine(_directory, "missing.txt")));
        Should.Throw<DirectoryNotFoundException>(() =>
            TextEncodings.DetectFileEncoding(Path.Combine(_directory, "missing", "file.txt")));
    }

    [Fact]
    public void DetectFileEncoding_ReadsAFileOpenForWriting()
    {
        var path = Path.Combine(_directory, "log.txt");
        using var writer = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.ReadWrite);
        writer.Write(Encoding.UTF8.GetPreamble());
        writer.Flush();

        TextEncodings.DetectFileEncoding(path).GetPreamble().Length.ShouldBe(3);
    }
}
