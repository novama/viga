using System.Diagnostics;
using System.Text;
using Viga.IO.FileSystem;
using Viga.IO.Paths;
using Viga.IO.Streams;

namespace Viga.IO.Tests.Review;

// Findings of the first review of Viga.IO (contract audit and fuzzing); each test failed before its fix.
public class ReviewFindingsTests
{
    // Shorten runs after the reserved-name check, so cutting the stem can leave "COM1" or "NUL" before the extension.
    [Theory]
    [InlineData("COM1x")]
    [InlineData("NUL\u4E2D")]
    public void ToValidFileName_WhenShorteningLeavesADeviceName_ReturnsAValidName(string stem)
    {
        var name = stem + "." + new string('a', 250);

        var result = name.ToValidFileName('_');

        result.IsValidFileName().ShouldBeTrue(result[..6]);
    }

    // After the cut, a trailing space is replaced with a 2-byte replacement: 256 bytes.
    [Fact]
    public void ToValidFileName_WithNonAsciiReplacement_StaysWithinTheByteLimit()
    {
        var name = new string('a', 254) + " " + new string('b', 10);

        var result = name.ToValidFileName('\u00E9');

        Encoding.UTF8.GetByteCount(result).ShouldBeLessThanOrEqualTo(FileNameExtensions.MaxFileNameLength);
    }

    // A lone surrogate cannot be encoded in UTF-8, so Linux and macOS get U+FFFD instead of the name.
    [Fact]
    public void IsValidFileName_RejectsLoneSurrogates()
    {
        var name = "report\uD800.txt";

        Encoding.UTF8.GetString(Encoding.UTF8.GetBytes(name)).ShouldNotBe(name);
        name.IsValidFileName().ShouldBeFalse();
    }

    [Fact]
    public void ToValidFileName_RejectsASurrogateReplacement() =>
        Should.Throw<ArgumentException>(() => "a?".ToValidFileName('\uD800')).ParamName.ShouldBe("replacement");

    [Fact]
    public void IsWithinDirectory_NullCharacterInDirectory_NamesTheDirectoryParameter() =>
        Should.Throw<ArgumentException>(() => FilePaths.IsWithinDirectory("a", "a\0b")).ParamName.ShouldBe("directory");

    // FileShare.Inheritable is a defined value that FileStream accepts.
    [Fact]
    public void CanOpen_AcceptsInheritableSharing()
    {
        using var directory = new TemporaryDirectory();
        var path = directory.File("a.txt");

        FileAvailability.CanOpen(path, FileAccess.Read, FileShare.Read | FileShare.Inheritable).ShouldBeTrue();
    }

    // The documented result for "access is denied" is false, but the File.Exists pre-check turns it into
    // FileNotFoundException for a file that exists.
    [Fact]
    public void CanRead_ExistingFileWhoseAttributesCannotBeRead_ReturnsFalse()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Uses icacls.");
        using var directory = new TemporaryDirectory();
        var path = directory.File("a.txt", "x");
        var user = Environment.UserName;
        Icacls($"\"{path}\" /deny \"{user}:(R,RA)\"");
        Icacls($"\"{directory.Path}\" /deny \"{user}:(RD)\"");
        try
        {
            FileAvailability.CanRead(path).ShouldBeFalse();
        }
        finally
        {
            Icacls($"\"{directory.Path}\" /remove:d \"{user}\"");
            Icacls($"\"{path}\" /remove:d \"{user}\"");
        }
    }

    // "\\?\C:\data" is a local path; the result "\\_\C_\data" is a UNC path to a server named "_".
    [Fact]
    public void ToValidPath_RejectsDevicePaths_InsteadOfTurningThemIntoShares()
    {
        foreach (var path in new[] { @"\\?\C:\data\f.txt", @"\\.\C:\x", "//?/C:/x", @"\\?\UNC\server\share\x" })
        {
            Should.Throw<ArgumentException>(() => FilePaths.ToValidPath(path, '_')).ParamName.ShouldBe("path");
            FilePaths.IsValidPath(path).ShouldBeFalse(path);
        }
    }

    // The seekable path allocates Length - Position bytes up front, trusting Length.
    [Fact]
    public void ReadToEnd_DoesNotAllocateWhatAnOverstatedLengthClaims()
    {
        using var stream = new OverstatedLengthStream([1, 2, 3], 1L << 30);
        var before = GC.GetAllocatedBytesForCurrentThread();

        stream.ReadToEnd().ShouldBe(new byte[] { 1, 2, 3 });

        (GC.GetAllocatedBytesForCurrentThread() - before).ShouldBeLessThan(16L * 1024 * 1024);
    }

    // "." and ".." are not file names, yet they are numbered as if they were.
    [Fact]
    public void GetUniqueFilePath_RejectsADotSegment()
    {
        using var directory = new TemporaryDirectory();

        // "C:" names a drive only on Windows; elsewhere it is an ordinary file name.
        string[] paths = OperatingSystem.IsWindows()
            ? [Path.Combine(directory.Path, "."), Path.Combine(directory.Path, ".."), ".", "..", "C:"]
            : [Path.Combine(directory.Path, "."), Path.Combine(directory.Path, ".."), ".", ".."];
        foreach (var path in paths)
        {
            Should.Throw<ArgumentException>(() => FilePaths.GetUniqueFilePath(path)).ParamName.ShouldBe("path");
            Should.Throw<ArgumentException>(() => FilePaths.GetUniqueFilePathByBinarySearch(path)).ParamName.ShouldBe("path");
        }
    }

    // ToValidFileName must give a valid name for any input; this mixes every rule with long names and lone surrogates.
    [Fact]
    public void ToValidFileName_AlwaysGivesAValidName_WithDeviceNamesLongNamesAndSurrogates()
    {
        string[] parts = ["COM1", "NUL", "con", "LPT" + (char)0xB9, ".", " ", "x", "\u00E9", "\u4E2D", ((char)0xD800).ToString(), ((char)0xDC00).ToString(), char.ConvertFromUtf32(0x1F600), "?"];
        var random = new Random(6);
        foreach (var replacement in new[] { '_', '\u00E9', '\u4E2D' })
        {
            for (var round = 0; round < 3_000; round++)
            {
                var builder = new StringBuilder(parts[random.Next(parts.Length)]);
                var target = random.Next(1, 320);
                while (builder.Length < target)
                {
                    builder.Append(parts[random.Next(parts.Length)]);
                }

                if (round % 3 == 0)
                {
                    builder.Insert(random.Next(builder.Length), "." + new string('a', random.Next(200, 260)));
                }

                var result = builder.ToString().ToValidFileName(replacement);
                result.IsValidFileName().ShouldBeTrue($"replacement {replacement}, result starting '{result[..Math.Min(8, result.Length)]}'");
            }
        }
    }

    [Fact]
    public void ToValidFileName_ReplacesLoneSurrogates()
    {
        var name = "a" + (char)0xD800 + "b" + (char)0xDC00;

        name.ContainsInvalidFileNameChars().ShouldBeTrue();
        name.ToValidFileName('_').ShouldBe("a_b_");
        name.RemoveInvalidFileNameChars().ShouldBe("ab");
        (char.ConvertFromUtf32(0x1F600) + ".txt").IsValidFileName().ShouldBeTrue();
    }

    [Fact]
    public void IsWithinDirectory_ChecksBothArgumentsBeforeResolvingThem()
    {
        Should.Throw<ArgumentException>(() => FilePaths.IsWithinDirectory("a\0b", "dir")).ParamName.ShouldBe("path");
        Should.Throw<ArgumentException>(() => FilePaths.IsWithinDirectory("   ", "dir")).ParamName.ShouldBe("path");
        Should.Throw<ArgumentException>(() => FilePaths.IsWithinDirectory("a", "   ")).ParamName.ShouldBe("directory");
    }

    [Fact]
    public void CanOpen_StillThrowsForAMissingFileOrADirectory()
    {
        using var directory = new TemporaryDirectory();

        Should.Throw<FileNotFoundException>(() => FileAvailability.CanRead(Path.Combine(directory.Path, "none.txt")));
        Should.Throw<FileNotFoundException>(() => FileAvailability.CanRead(directory.Path));
        Should.Throw<FileNotFoundException>(() => FileAvailability.CanRead(Path.Combine(directory.Path, "no-dir", "a.txt")));
    }

    [Fact]
    public void ReadToEnd_OfAFileStream_ReadsTheWholeFile()
    {
        using var directory = new TemporaryDirectory();
        var data = new byte[3 * 1024 * 1024 + 7];
        new Random(9).NextBytes(data);
        var path = Path.Combine(directory.Path, "big.bin");
        File.WriteAllBytes(path, data);

        using var stream = File.OpenRead(path);
        stream.Position = 5;

        stream.ReadToEnd().ShouldBe(data[5..]);
    }

    private static void Icacls(string arguments)
    {
        using var process = Process.Start(new ProcessStartInfo("icacls", arguments)
        {
            RedirectStandardOutput = true,
            UseShellExecute = false,
        })!;
        _ = process.StandardOutput.ReadToEnd();
        process.WaitForExit();
    }

    private sealed class OverstatedLengthStream(byte[] data, long length) : Stream
    {
        private int _position;

        public override bool CanRead => true;

        public override bool CanSeek => true;

        public override bool CanWrite => false;

        public override long Length => length;

        public override long Position
        {
            get => _position;
            set => _position = (int)value;
        }

        public override void Flush()
        {
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            var read = Math.Max(0, Math.Min(count, data.Length - _position));
            Array.Copy(data, _position, buffer, offset, read);
            _position += read;
            return read;
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
