using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace Viga.IO.FileSystem;

/// <summary>
///     Claims a file or a directory for processing by moving it into a claim directory, so that when several handlers
///     or processes see the same item, exactly one of them processes it.
/// </summary>
/// <remarks>
///     <para>
///         This is the claim step of a folder used as a queue: items arrive in an inbox, a handler claims one by moving
///         it to a directory such as <c>processing</c>, and moves it on when it is done. Where an item is tells its
///         state, so a restart finds the work left half done in the claim directory. What to do with it, such as moving
///         it back to the inbox or aside after several failures, is up to the program.
///     </para>
///     <para>
///         Of concurrent claims of one item that use this class, in one process or several, exactly one moves it. A
///         rename alone does not guarantee that on Windows, so the claims of an item first take a lock: a hidden file
///         named <c>.&lt;hash&gt;.claim</c> in the claim directory, held only while the item is moved. The system
///         releases it when the process ends, even in a crash. A program that moves the item without this class is not
///         coordinated with it.
///     </para>
///     <para>
///         The claim directory must be on the same volume as the item, where a move is a rename that cannot leave a
///         partial copy. On Windows an item that another program has open cannot be moved, and the claim throws
///         <see cref="IOException" />. On Linux and macOS an open file is moved anyway, since the system does not tell
///         that another program is still writing it; wait for <see cref="FileWatcher.FileReady" /> first.
///     </para>
/// </remarks>
public static class FileClaim
{
    private const int LockAttempts = 20;

    /// <summary>Moves a file into a claim directory, unless another claim took it first.</summary>
    /// <param name="path">The file to claim.</param>
    /// <param name="claimDirectory">
    ///     The directory to move it into, created if missing. If a file or directory there already has the name, the
    ///     file gets the first free numbered name: <c>report (1).pdf</c>, <c>report (2).pdf</c>...
    /// </param>
    /// <param name="claimedPath">The full path of the file in the claim directory, when claimed.</param>
    /// <returns>
    ///     <see langword="true" /> if this call claimed the file; <see langword="false" /> if it was no longer at
    ///     <paramref name="path" />, or another claim was taking it at the same time.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="path" /> or <paramref name="claimDirectory" /> is null.</exception>
    /// <exception cref="ArgumentException">
    ///     <paramref name="path" /> is empty, white space, a root or a directory; or <paramref name="claimDirectory" />
    ///     is empty, white space, the directory the file is in, or on another volume.
    /// </exception>
    /// <exception cref="IOException">The file is open in another program (Windows), or could not be moved.</exception>
    /// <exception cref="UnauthorizedAccessException">Access to the file or the claim directory is denied.</exception>
    public static bool TryClaim(string path, string claimDirectory, [NotNullWhen(true)] out string? claimedPath) =>
        TryClaim(path, claimDirectory, isDirectory: false, out claimedPath);

    /// <summary>
    ///     Moves a directory and everything in it into a claim directory, unless another claim took it first.
    /// </summary>
    /// <param name="path">The directory to claim.</param>
    /// <param name="claimDirectory">
    ///     The directory to move it into, created if missing. If a file or directory there already has the name, the
    ///     directory gets the first free numbered name, counting dots as part of the name:
    ///     <c>Movie.2020.1080p (1)</c>.
    /// </param>
    /// <param name="claimedPath">The full path of the directory in the claim directory, when claimed.</param>
    /// <returns>
    ///     <see langword="true" /> if this call claimed the directory; <see langword="false" /> if it was no longer at
    ///     <paramref name="path" />, or another claim was taking it at the same time.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="path" /> or <paramref name="claimDirectory" /> is null.</exception>
    /// <exception cref="ArgumentException">
    ///     <paramref name="path" /> is empty, white space, a root or a file; or <paramref name="claimDirectory" /> is
    ///     empty, white space, the directory it is in, inside it, or on another volume.
    /// </exception>
    /// <exception cref="IOException">
    ///     A file in the directory is open in another program (Windows), or the directory could not be moved.
    /// </exception>
    /// <exception cref="UnauthorizedAccessException">Access to the directory or the claim directory is denied.</exception>
    public static bool TryClaimDirectory(string path, string claimDirectory, [NotNullWhen(true)] out string? claimedPath) =>
        TryClaim(path, claimDirectory, isDirectory: true, out claimedPath);

    // The lock that the claims of one item share, named after the item's full path.
    internal static string LockPath(string claimDirectory, string path)
    {
        var key = Drives.IgnoreCase ? path.ToUpperInvariant() : path;
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(key));
        return Path.Combine(claimDirectory, $".{Convert.ToHexStringLower(hash.AsSpan(0, 8))}.claim");
    }

    // The error a second exclusive open gets: a sharing violation on Windows, EWOULDBLOCK from flock elsewhere (11 on
    // Linux, 35 on macOS and the BSDs).
    internal static bool IsHeldByAnother(IOException exception)
    {
        var code = exception.HResult & 0xFFFF;
        return OperatingSystem.IsWindows() ? code == 32 : code is 11 or 35;
    }

    private static bool TryClaim(string path, string claimDirectory, bool isDirectory, [NotNullWhen(true)] out string? claimedPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentException.ThrowIfNullOrWhiteSpace(claimDirectory);
        path = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
        claimDirectory = Path.TrimEndingDirectorySeparator(Path.GetFullPath(claimDirectory));
        ThrowIfInvalid(path, claimDirectory, isDirectory);

        claimedPath = null;
        Directory.CreateDirectory(claimDirectory);

        // Only the holder of the lock moves the item. A rename alone does not decide a winner on Windows: claims that
        // opened the item before the first rename rename it again, and each of them reports success.
        using var held = TryLock(LockPath(claimDirectory, path));
        if (held is null)
        {
            return false;
        }

        var name = Path.GetFileName(path);
        var candidate = Path.Combine(claimDirectory, name);
        for (var number = 1; ; number++)
        {
            try
            {
                if (isDirectory)
                {
                    Directory.Move(path, candidate);
                }
                else
                {
                    File.Move(path, candidate, overwrite: false);
                }

                claimedPath = candidate;
                return true;
            }
            catch (IOException) when (!Exists(path, isDirectory))
            {
                // Gone: claimed before, deleted, or moved by a program that does not use this class.
                return false;
            }
            catch (IOException) when (Path.Exists(candidate) && number < int.MaxValue)
            {
                candidate = Numbered(claimDirectory, name, number, isDirectory);
            }
        }
    }

    private static void ThrowIfInvalid(string path, string claimDirectory, bool isDirectory)
    {
        var comparison = Drives.IgnoreCase ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        var parent = Path.GetDirectoryName(path) ?? throw new ArgumentException("A root cannot be claimed.", nameof(path));

        if (isDirectory ? File.Exists(path) : Directory.Exists(path))
        {
            throw new ArgumentException(
                isDirectory ? "The path is a file; use TryClaim." : "The path is a directory; use TryClaimDirectory.",
                nameof(path));
        }

        if (string.Equals(Path.TrimEndingDirectorySeparator(parent), claimDirectory, comparison))
        {
            throw new ArgumentException("The item is already in the claim directory.", nameof(claimDirectory));
        }

        if (isDirectory && (string.Equals(claimDirectory, path, comparison)
                            || (claimDirectory.StartsWith(path, comparison) && claimDirectory[path.Length] is '/' or '\\')))
        {
            throw new ArgumentException("A directory cannot be claimed into itself.", nameof(claimDirectory));
        }

        var roots = Drives.Current().ConvertAll(drive => drive.Root);
        if (Drives.VolumeOf(path, roots, Drives.IgnoreCase) != Drives.VolumeOf(claimDirectory, roots, Drives.IgnoreCase))
        {
            throw new ArgumentException(
                "The claim directory is on another volume, where a move copies and deletes instead of renaming.",
                nameof(claimDirectory));
        }
    }

    // Opens the lock exclusively, or returns null while another claim holds it. The system releases it when the process
    // ends, even in a crash: Windows then deletes the file, and elsewhere the file stays but can be taken again.
    private static FileStream? TryLock(string lockPath)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                return new FileStream(lockPath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None, bufferSize: 1,
                    FileOptions.DeleteOnClose);
            }
            catch (IOException exception) when (IsHeldByAnother(exception))
            {
                return null;
            }
            catch (UnauthorizedAccessException) when (attempt < LockAttempts)
            {
                // On Windows the lock of a claim that has just finished is being deleted, which denies access for a
                // moment; a lasting denial is a real permission problem and is thrown.
                Thread.Sleep(1);
            }
        }
    }

    private static bool Exists(string path, bool isDirectory) => isDirectory ? Directory.Exists(path) : File.Exists(path);

    // "report (1).pdf" for a file; "Movie.2020.1080p (1)" for a directory, whose dots are not an extension.
    private static string Numbered(string directory, string name, int number, bool isDirectory)
    {
        var extension = isDirectory ? string.Empty : Path.GetExtension(name);
        var stem = name[..^extension.Length];
        if (stem.Length == 0)
        {
            (stem, extension) = (name, string.Empty);
        }

        return Path.Combine(directory, string.Create(CultureInfo.InvariantCulture, $"{stem} ({number}){extension}"));
    }
}
