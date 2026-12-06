namespace Viga.Camera;

/// <summary>
///     The settings of a <see cref="CameraCapture" />: what to capture from and how.
/// </summary>
/// <remarks>
///     Set exactly one of <see cref="DeviceName" />, <see cref="DeviceIndex" /> and <see cref="FilePath" />. The class
///     binds from configuration, so a camera can be chosen in <c>appsettings.json</c>.
/// </remarks>
public sealed class CameraCaptureOptions
{
    /// <summary>
    ///     Gets or sets the name of the camera, as <see cref="CameraDevices.List" /> gives it (any case); found again on
    ///     each start, so it keeps working when the numbering of the cameras changes. Not available on macOS.
    /// </summary>
    public string? DeviceName { get; set; }

    /// <summary>
    ///     Gets or sets the number of the camera, as <see cref="CameraDevice.Index" /> gives it; 0 is the first. The
    ///     numbering can change when cameras are plugged in or out.
    /// </summary>
    public int? DeviceIndex { get; set; }

    /// <summary>
    ///     Gets or sets a video file to read instead of a camera, such as a recording to replay or a test video. Its frames
    ///     are read as fast as the handlers take them, not at the video's frame rate.
    /// </summary>
    public string? FilePath { get; set; }

    /// <summary>
    ///     Gets or sets the frame width to ask the camera for, in pixels; null keeps the camera's default. The camera
    ///     may choose another size: <see cref="CameraCapture.FrameSize" /> tells what it chose.
    /// </summary>
    public int? FrameWidth { get; set; }

    /// <summary>Gets or sets the frame height to ask the camera for, in pixels; null keeps the camera's default.</summary>
    public int? FrameHeight { get; set; }

    /// <summary>Gets or sets the frame rate to ask the camera for, per second; null keeps the camera's default.</summary>
    public double? FrameRate { get; set; }

    /// <summary>
    ///     Gets or sets how long the camera may deliver no frame before it counts as disconnected and the capture stops.
    ///     The default is 5 seconds, which covers a camera that starts slowly.
    /// </summary>
    public TimeSpan DisconnectedAfter { get; set; } = TimeSpan.FromSeconds(5);

    /// <summary>Gets or sets a name for log entries; the camera's name, number or file when empty.</summary>
    public string? Name { get; set; }
}
