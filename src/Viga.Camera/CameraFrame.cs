using OpenCvSharp;

namespace Viga.Camera;

/// <summary>
///     A picture taken by a camera, with its number and time.
/// </summary>
/// <remarks>
///     The picture is an OpenCV <see cref="Mat" /> in BGR order, as OpenCV uses it. The frame owns it: disposing the
///     frame releases its memory.
/// </remarks>
public sealed class CameraFrame : IDisposable
{
    internal CameraFrame(Mat image, long number, DateTimeOffset capturedAt)
    {
        Image = image;
        Number = number;
        CapturedAt = capturedAt;
    }

    /// <summary>Gets the picture.</summary>
    public Mat Image { get; }

    /// <summary>Gets the number of the frame since the capture started; the first is 1.</summary>
    public long Number { get; }

    /// <summary>Gets when the frame was read from the camera.</summary>
    public DateTimeOffset CapturedAt { get; }

    /// <summary>Gets the width of the picture, in pixels.</summary>
    public int Width => Image.Width;

    /// <summary>Gets the height of the picture, in pixels.</summary>
    public int Height => Image.Height;

    /// <summary>
    ///     Copies the frame, to keep it after the event that gave it.
    /// </summary>
    /// <returns>A frame with its own copy of the picture; dispose it.</returns>
    public CameraFrame Clone() => new(Image.Clone(), Number, CapturedAt);

    /// <summary>
    ///     Encodes the picture in the format of a file extension.
    /// </summary>
    /// <param name="extension">The extension of the format, such as <c>.jpg</c> or <c>.png</c>.</param>
    /// <returns>The encoded picture.</returns>
    /// <exception cref="ArgumentException"><paramref name="extension" /> is empty or white space.</exception>
    /// <exception cref="OpenCVException">OpenCV has no encoder for the extension.</exception>
    /// <exception cref="InvalidOperationException">The encoder failed.</exception>
    public byte[] Encode(string extension)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(extension);
        return Cv2.ImEncode(extension, Image, out var bytes)
            ? bytes
            : throw new InvalidOperationException($"Could not encode the picture as {extension}.");
    }

    /// <summary>
    ///     Saves the picture to a file, in the format of its extension (<c>.jpg</c>, <c>.png</c>...).
    /// </summary>
    /// <param name="path">The file to write; replaced when it exists.</param>
    /// <exception cref="ArgumentException"><paramref name="path" /> is empty or white space.</exception>
    /// <exception cref="IOException">The file could not be written.</exception>
    /// <exception cref="OpenCVException">OpenCV has no encoder for the extension.</exception>
    public void Save(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        if (!Cv2.ImWrite(path, Image))
        {
            throw new IOException($"Could not write the picture to '{path}'.");
        }
    }

    /// <summary>Releases the picture.</summary>
    public void Dispose() => Image.Dispose();
}
