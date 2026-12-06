namespace Viga.IO.FileSystem;

// The drives and mount points of the system, and which of them holds a path.
internal static class Drives
{
    internal static bool IgnoreCase { get; } = OperatingSystem.IsWindows() || OperatingSystem.IsMacOS();

    // The drives as the system lists them: drive letters on Windows, mount points elsewhere.
    internal static List<(string Root, DriveType Type)> Current() =>
        [.. DriveInfo.GetDrives().Select(drive => (drive.RootDirectory.FullName, drive.DriveType))];

    // The index of the deepest root that contains the path, or -1: a mount point can sit inside another drive.
    internal static int FindDeepest(string path, IReadOnlyList<string> roots, bool ignoreCase)
    {
        var comparison = ignoreCase ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        var deepest = -1;
        var deepestLength = -1;
        for (var index = 0; index < roots.Count; index++)
        {
            var root = roots[index].TrimEnd('/', '\\');
            var contains = path.StartsWith(root, comparison)
                && (path.Length == root.Length || path[root.Length] is '/' or '\\');
            if (contains && root.Length > deepestLength)
            {
                deepest = index;
                deepestLength = root.Length;
            }
        }

        return deepest;
    }

    // A key that is the same for two full paths on the same drive or mount point. A path on no listed drive, such as
    // a UNC share that is not mapped, uses its root.
    internal static string VolumeOf(string fullPath, IReadOnlyList<string> roots, bool ignoreCase)
    {
        var index = FindDeepest(fullPath, roots, ignoreCase);
        var root = index >= 0 ? roots[index].TrimEnd('/', '\\') : Path.GetPathRoot(fullPath)?.TrimEnd('/', '\\') ?? string.Empty;
        return ignoreCase ? root.ToUpperInvariant() : root;
    }
}
