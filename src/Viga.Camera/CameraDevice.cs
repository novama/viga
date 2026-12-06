namespace Viga.Camera;

/// <summary>
///     A camera connected to the machine, as <see cref="CameraDevices.List" /> finds it.
/// </summary>
/// <param name="Index">
///     The number the camera is opened with (<see cref="CameraCaptureOptions.DeviceIndex" />): its place in the
///     DirectShow list on Windows, and <c>N</c> of <c>/dev/videoN</c> on Linux.
/// </param>
/// <param name="Name">The name the system shows, such as <c>HD Pro Webcam C920</c>.</param>
/// <param name="Path">
///     The system's identifier of the device: the DirectShow device path on Windows, <c>/dev/videoN</c> on Linux;
///     null when the system gives none (virtual cameras on Windows).
/// </param>
public sealed record CameraDevice(int Index, string Name, string? Path);
