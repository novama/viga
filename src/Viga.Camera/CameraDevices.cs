namespace Viga.Camera;

/// <summary>
///     Lists the cameras connected to the machine.
/// </summary>
/// <remarks>
///     <list type="bullet">
///         <item>Windows: the DirectShow video inputs, in the order DirectShow gives them; virtual cameras included.</item>
///         <item>
///             Linux: the capture devices of <c>/sys/class/video4linux</c>. A USB camera usually adds two
///             <c>/dev/video</c> devices, one for pictures and one for metadata; only the first is listed.
///         </item>
///         <item>
///             macOS: nothing. Reading camera names needs the AVFoundation framework, which .NET does not reach without
///             native code; open a camera by index (0 for the first).
///         </item>
///     </list>
/// </remarks>
public static class CameraDevices
{
    private const string VideoForLinuxRoot = "/sys/class/video4linux";

    /// <summary>
    ///     Lists the cameras connected to the machine.
    /// </summary>
    /// <returns>The cameras, by index; empty when there are none, or on macOS.</returns>
    /// <exception cref="System.Runtime.InteropServices.COMException">DirectShow failed (Windows).</exception>
    public static IReadOnlyList<CameraDevice> List()
    {
        if (OperatingSystem.IsWindows())
        {
            return DirectShowDevices.List();
        }

        return OperatingSystem.IsLinux() ? ListVideoForLinux(VideoForLinuxRoot) : [];
    }

    // root is /sys/class/video4linux; tests pass a directory laid out the same way.
    internal static IReadOnlyList<CameraDevice> ListVideoForLinux(string root)
    {
        if (!Directory.Exists(root))
        {
            return [];
        }

        var devices = new List<CameraDevice>();
        foreach (var directory in Directory.EnumerateDirectories(root, "video*"))
        {
            var node = Path.GetFileName(directory);
            if (!int.TryParse(node.AsSpan("video".Length), System.Globalization.NumberStyles.None,
                    System.Globalization.CultureInfo.InvariantCulture, out var number))
            {
                continue;
            }

            // A device's first node (index 0) captures pictures; the others carry metadata or other streams.
            if (ReadLine(Path.Combine(directory, "index")) is { } index && index != "0")
            {
                continue;
            }

            var name = ReadLine(Path.Combine(directory, "name")) ?? node;
            devices.Add(new CameraDevice(number, name, $"/dev/{node}"));
        }

        devices.Sort((left, right) => left.Index.CompareTo(right.Index));
        return devices;
    }

    private static string? ReadLine(string path)
    {
        try
        {
            return File.Exists(path) ? File.ReadAllText(path).Trim() : null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // The device went away while it was being listed.
            return null;
        }
    }
}
