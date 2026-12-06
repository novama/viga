using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Runtime.CompilerServices;

namespace Viga.IO.Paths;

/// <summary>
///     Path checks and transformations that <see cref="Path" /> does not offer.
/// </summary>
/// <remarks>
///     <see cref="IsValidPath" /> and <see cref="ToValidPath" /> apply the portable rules of
///     <see cref="FileNameExtensions" /> and accept both <c>/</c> and <c>\</c> as separators. The other members
///     follow the conventions of the current operating system, like <see cref="Path" />.
/// </remarks>
public static class FilePaths
{
    private const string Ellipsis = "...";

    /// <summary>
    ///     Determines whether a path is valid on Windows, macOS and Linux.
    /// </summary>
    /// <param name="path">The path, absolute or relative.</param>
    /// <returns>
    ///     <see langword="true" /> if the path is not empty and each part between separators is empty, <c>.</c>,
    ///     <c>..</c> or a valid file name (see <see cref="FileNameExtensions" />); a leading drive such as <c>C:</c>
    ///     is allowed. <see langword="false" /> otherwise or if the path is null.
    /// </returns>
    /// <remarks>The path is checked as text; it does not need to exist.</remarks>
    public static bool IsValidPath([NotNullWhen(true)] string? path)
    {
        if (string.IsNullOrEmpty(path))
        {
            return false;
        }

        foreach (var (start, length) in GetSegments(path))
        {
            var segment = path.Substring(start, length);
            if (!IsNavigationOrEmpty(segment) && !segment.IsValidFileName())
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    ///     Turns a path into one that is valid on Windows, macOS and Linux, keeping its separators and drive.
    /// </summary>
    /// <param name="path">The path, absolute or relative.</param>
    /// <param name="replacement">
    ///     The character used by <see cref="FileNameExtensions.ToValidFileName" /> for each part; <c>_</c> is a
    ///     common choice.
    /// </param>
    /// <returns>The path with each part between separators made valid; <c>.</c> and <c>..</c> are kept.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="path" /> is null.</exception>
    /// <exception cref="ArgumentException">
    ///     <paramref name="path" /> is empty or is a Windows device path such as <c>\\?\C:\data</c> or
    ///     <c>\\.\C:\data</c>, which has no portable form; or <paramref name="replacement" /> is a dot, a space or not
    ///     allowed in a file name.
    /// </exception>
    public static string ToValidPath(string path, char replacement)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        if (path.Length >= 4 && IsSeparatorOnAnySystem(path[0]) && IsSeparatorOnAnySystem(path[1])
            && path[2] is '?' or '.' && IsSeparatorOnAnySystem(path[3]))
        {
            throw new ArgumentException("A device path such as \\\\?\\C:\\ has no portable form.", nameof(path));
        }

        FileNameExtensions.ThrowIfInvalidReplacement(replacement);

        var result = new System.Text.StringBuilder(path.Length);
        var position = 0;
        foreach (var (start, length) in GetSegments(path))
        {
            result.Append(path, position, start - position);
            var segment = path.Substring(start, length);
            result.Append(IsNavigationOrEmpty(segment) ? segment : segment.ToValidFileName(replacement));
            position = start + length;
        }

        return result.Append(path, position, path.Length - position).ToString();
    }

    /// <summary>
    ///     Adds a directory separator at the end of a path that does not end with one.
    /// </summary>
    /// <param name="path">The path of a directory.</param>
    /// <returns>
    ///     <paramref name="path" /> itself if it ends with a separator; otherwise <paramref name="path" /> followed by
    ///     <see cref="Path.DirectorySeparatorChar" />.
    /// </returns>
    /// <remarks>To remove separators at the end, use <see cref="Path.TrimEndingDirectorySeparator(string)" />.</remarks>
    /// <exception cref="ArgumentNullException"><paramref name="path" /> is null.</exception>
    /// <exception cref="ArgumentException">
    ///     <paramref name="path" /> is empty; adding a separator would turn it into the root.
    /// </exception>
    public static string EnsureTrailingSeparator(string path)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        return Path.EndsInDirectorySeparator(path) ? path : path + Path.DirectorySeparatorChar;
    }

    /// <summary>
    ///     Removes the root of a path, such as <c>C:\</c>, <c>\\server\share\</c> or <c>/</c>, so that the rest is
    ///     relative.
    /// </summary>
    /// <param name="path">The path.</param>
    /// <returns>
    ///     The path without its root and without separators at the start; <paramref name="path" /> itself if it has
    ///     no root.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="path" /> is null.</exception>
    public static string RemoveRoot(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        var rest = path.AsSpan(Path.GetPathRoot(path.AsSpan()).Length);
        return rest.TrimStart([Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar]).ToString();
    }

    /// <summary>
    ///     Determines whether a path is a directory or anything inside it.
    /// </summary>
    /// <param name="path">The path to check.</param>
    /// <param name="directory">The directory.</param>
    /// <returns>
    ///     <see langword="true" /> if <paramref name="path" /> is <paramref name="directory" /> or is below it, after
    ///     both are made absolute and <c>..</c> parts are resolved.
    /// </returns>
    /// <remarks>
    ///     <para>
    ///         Use it to check that a path built from user input stays inside an allowed directory:
    ///         <c>C:\App\..\Windows</c> is not inside <c>C:\App</c>, and <c>C:\Application</c> is not either.
    ///     </para>
    ///     <para>
    ///         Relative paths are resolved against the current directory, as <see cref="Path.GetFullPath(string)" />
    ///         does; pass absolute paths when the current directory is not what you mean. Letter case is ignored on
    ///         Windows and macOS and respected on other systems. Symbolic links are not followed. Windows device paths
    ///         such as <c>\\?\C:\data</c> are compared as written, without resolving <c>..</c>, as Windows does.
    ///     </para>
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="path" /> or <paramref name="directory" /> is null.</exception>
    /// <exception cref="ArgumentException">
    ///     <paramref name="path" /> or <paramref name="directory" /> is empty, white space or has a null character.
    /// </exception>
    public static bool IsWithinDirectory(string path, string directory)
    {
        ThrowIfNotAPath(path);
        ThrowIfNotAPath(directory);

        var comparison = OperatingSystem.IsWindows() || OperatingSystem.IsMacOS()
            ? StringComparison.OrdinalIgnoreCase
            : StringComparison.Ordinal;
        var fullPath = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
        var fullDirectory = Path.TrimEndingDirectorySeparator(Path.GetFullPath(directory));

        return fullPath.Equals(fullDirectory, comparison)
               || fullPath.StartsWith(EnsureTrailingSeparator(fullDirectory), comparison);
    }

    /// <summary>
    ///     Shortens a path for display, replacing a middle part with <c>...</c>.
    /// </summary>
    /// <param name="path">The path to shorten.</param>
    /// <param name="maxLength">The longest result, in characters; at least 5.</param>
    /// <returns>
    ///     <paramref name="path" /> itself if it fits. Otherwise the start of the directory, <c>...</c>, and the whole
    ///     file name, as in <c>C:\Users\...\report.pdf</c>; when the file name does not leave room for that, only the
    ///     file name, with the middle of its name part replaced if it is still too long, keeping the extension, as in
    ///     <c>quar...ort.pdf</c>.
    /// </returns>
    /// <remarks>The result is for people to read; it is usually not a path that exists.</remarks>
    /// <exception cref="ArgumentNullException"><paramref name="path" /> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="maxLength" /> is less than 5.</exception>
    public static string Abbreviate(string path, int maxLength)
    {
        ArgumentNullException.ThrowIfNull(path);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxLength, 5);

        if (path.Length <= maxLength)
        {
            return path;
        }

        var fileName = Path.GetFileName(path);
        if (fileName.Length < path.Length)
        {
            var separator = path[^(fileName.Length + 1)];
            var tail = (IsSeparator(separator) ? separator.ToString() : string.Empty) + fileName;
            var headLength = maxLength - Ellipsis.Length - tail.Length;
            if (headLength >= 1)
            {
                return string.Concat(path.AsSpan(0, SafeLength(path, headLength)), Ellipsis, tail);
            }
        }

        return AbbreviateFileName(fileName.Length > 0 ? fileName : path, maxLength);
    }

    /// <summary>
    ///     Returns a path for a new file that does not collide with an existing file or directory, adding a number
    ///     in parentheses to the name when needed: <c>report.pdf</c>, <c>report (1).pdf</c>, <c>report (2).pdf</c>...
    /// </summary>
    /// <param name="path">The path the file would have if the name were free.</param>
    /// <returns>
    ///     <paramref name="path" /> itself if nothing exists there; otherwise the same path with the lowest number
    ///     that is free, which fills gaps left by deleted files.
    /// </returns>
    /// <remarks>
    ///     <para>
    ///         Another process can create a file at the returned path before you do. To be safe, create the file with
    ///         <see cref="FileMode.CreateNew" /> and call this method again if that fails because the file exists.
    ///     </para>
    ///     <para>
    ///         The search checks every number from 1, so it suits folders with a few copies of a name. For many
    ///         copies, use <see cref="GetUniqueFilePathByBinarySearch" />.
    ///     </para>
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="path" /> is null.</exception>
    /// <exception cref="ArgumentException">
    ///     <paramref name="path" /> does not end with a file name: it is empty, ends with a directory separator, ends
    ///     with <c>.</c> or <c>..</c>, or is a drive such as <c>C:</c>.
    /// </exception>
    /// <exception cref="IOException">Every number up to <see cref="int.MaxValue" /> is taken.</exception>
    public static string GetUniqueFilePath(string path)
    {
        var candidates = new NumberedPath(path);
        if (!Exists(path))
        {
            return path;
        }

        for (var number = 1; number < int.MaxValue; number++)
        {
            var candidate = candidates.With(number);
            if (!Exists(candidate))
            {
                return candidate;
            }
        }

        throw new IOException($"No free numbered name was found for '{path}'.");
    }

    /// <summary>
    ///     Returns a path for a new file that does not collide with an existing file or directory, finding the
    ///     number to add with a binary search: <c>report.pdf</c>, <c>report (1).pdf</c>, <c>report (2).pdf</c>...
    /// </summary>
    /// <param name="path">The path the file would have if the name were free.</param>
    /// <returns>
    ///     <paramref name="path" /> itself if nothing exists there; otherwise the same path with a free number that
    ///     follows a taken one.
    /// </returns>
    /// <remarks>
    ///     <para>
    ///         The search checks about 2 log2(n) names for n copies, so it suits folders with many copies of a name.
    ///         It assumes the numbers in use have no gaps; after deletions it can return a number above a gap rather
    ///         than the lowest free one. To fill gaps, use <see cref="GetUniqueFilePath" />.
    ///     </para>
    ///     <para>
    ///         Another process can create a file at the returned path before you do. To be safe, create the file with
    ///         <see cref="FileMode.CreateNew" /> and call this method again if that fails because the file exists.
    ///     </para>
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="path" /> is null.</exception>
    /// <exception cref="ArgumentException">
    ///     <paramref name="path" /> does not end with a file name: it is empty, ends with a directory separator, ends
    ///     with <c>.</c> or <c>..</c>, or is a drive such as <c>C:</c>.
    /// </exception>
    /// <exception cref="IOException">The numbers in use reach <see cref="int.MaxValue" />.</exception>
    public static string GetUniqueFilePathByBinarySearch(string path)
    {
        var candidates = new NumberedPath(path);
        if (!Exists(path))
        {
            return path;
        }

        // Invariant: number "taken" is in use (0 stands for the original name) and number "free" is not.
        long taken = 0;
        long free = 1;
        while (Exists(candidates.With(free)))
        {
            taken = free;
            free *= 2;
            if (free > int.MaxValue)
            {
                throw new IOException($"No free numbered name was found for '{path}'.");
            }
        }

        while (free - taken > 1)
        {
            var middle = taken + ((free - taken) / 2);
            if (Exists(candidates.With(middle)))
            {
                taken = middle;
            }
            else
            {
                free = middle;
            }
        }

        return candidates.With(free);
    }

    private static string AbbreviateFileName(string fileName, int maxLength)
    {
        if (fileName.Length <= maxLength)
        {
            return fileName;
        }

        var extension = Path.GetExtension(fileName);
        if (extension.Length == fileName.Length || maxLength - Ellipsis.Length - extension.Length < 2)
        {
            extension = string.Empty;
        }

        var stem = fileName[..^extension.Length];
        var available = maxLength - Ellipsis.Length - extension.Length;
        var headLength = SafeLength(stem, (available + 1) / 2);
        var tailStart = stem.Length - (available / 2);
        if (tailStart > 0 && char.IsLowSurrogate(stem[tailStart]) && char.IsHighSurrogate(stem[tailStart - 1]))
        {
            tailStart++;
        }

        return string.Concat(stem.AsSpan(0, headLength), Ellipsis, stem.AsSpan(tailStart), extension);
    }

    // Shortens a cut position by one when it would split a surrogate pair.
    private static int SafeLength(string text, int length) =>
        length > 0 && length < text.Length && char.IsHighSurrogate(text[length - 1]) && char.IsLowSurrogate(text[length])
            ? length - 1
            : length;

    private static bool IsSeparator(char character) =>
        character == Path.DirectorySeparatorChar || character == Path.AltDirectorySeparatorChar;

    private static bool Exists(string path) => File.Exists(path) || Directory.Exists(path);

    private static bool IsSeparatorOnAnySystem(char character) => character is '/' or '\\';

    private static void ThrowIfNotAPath(string path, [CallerArgumentExpression(nameof(path))] string? paramName = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path, paramName);
        if (path.Contains('\0', StringComparison.Ordinal))
        {
            throw new ArgumentException("A path cannot contain a null character.", paramName);
        }
    }

    private static bool IsNavigationOrEmpty(string segment) => segment is "" or "." or "..";

    // The parts between '/' and '\' separators, after an optional drive such as "C:".
    private static IEnumerable<(int Start, int Length)> GetSegments(string path)
    {
        var start = path.Length >= 2 && char.IsAsciiLetter(path[0]) && path[1] == ':' ? 2 : 0;
        for (var index = start; index <= path.Length; index++)
        {
            if (index == path.Length || path[index] is '/' or '\\')
            {
                yield return (start, index - start);
                start = index + 1;
            }
        }
    }

    private readonly struct NumberedPath
    {
        private readonly string _prefix;
        private readonly string _stem;
        private readonly string _extension;

        public NumberedPath(string path)
        {
            ArgumentException.ThrowIfNullOrEmpty(path);
            var fileName = Path.GetFileName(path);
            if (fileName is "" or "." or "..")
            {
                throw new ArgumentException("The path must end with a file name.", nameof(path));
            }

            _prefix = path[..^fileName.Length];
            _extension = Path.GetExtension(fileName);
            _stem = fileName[..^_extension.Length];
            if (_stem.Length == 0)
            {
                // A name such as ".gitignore" is all extension: number it as ".gitignore (1)".
                (_stem, _extension) = (fileName, string.Empty);
            }
        }

        public string With(long number) =>
            string.Create(CultureInfo.InvariantCulture, $"{_prefix}{_stem} ({number}){_extension}");
    }
}
