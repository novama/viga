using System.Text;

namespace Viga.Text;

/// <summary>
///     Helpers for text encodings: detecting a file's encoding.
/// </summary>
/// <remarks>
///     To read legacy Windows code pages (such as 1252), register the provider that ships with .NET once at
///     startup: <c>Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);</c>
/// </remarks>
public static class TextEncodings
{
    private static readonly UTF8Encoding NoBomUtf8 = new(encoderShouldEmitUTF8Identifier: false);

    /// <summary>
    ///     Detects a file's encoding from its byte order mark (UTF-8, UTF-16 LE/BE or UTF-32 LE/BE).
    ///     Files without a byte order mark are reported as UTF-8 without a byte order mark, so writing the
    ///     file back with the result keeps it without one; legacy code-page encodings cannot be told apart
    ///     from UTF-8. The file may be open in another process. A UTF-16 LE file whose first character is
    ///     U+0000 looks like a UTF-32 LE mark and is reported as UTF-32.
    /// </summary>
    /// <param name="filePath">The path of the file.</param>
    /// <returns>
    ///     The detected encoding (its <see cref="Encoding.GetPreamble" /> is the mark found), or UTF-8
    ///     without a byte order mark when there is none.
    /// </returns>
    /// <exception cref="ArgumentException"><paramref name="filePath" /> is null, empty or white space.</exception>
    /// <exception cref="FileNotFoundException">The file does not exist.</exception>
    /// <exception cref="DirectoryNotFoundException">
    ///     The directory does not exist, or the path is a directory and ends with a separator.
    /// </exception>
    /// <exception cref="UnauthorizedAccessException">
    ///     The file cannot be opened for reading, or the path is a directory without a trailing separator
    ///     (on Windows).
    /// </exception>
    /// <exception cref="IOException">The file cannot be read.</exception>
    public static Encoding DetectFileEncoding(string filePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);

        // Share everything, so a file another process is writing (a log) can be inspected.
        using var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read,
            FileShare.ReadWrite | FileShare.Delete);
        using var reader = new StreamReader(stream, NoBomUtf8, detectEncodingFromByteOrderMarks: true);
        reader.Peek();
        return reader.CurrentEncoding;
    }
}
