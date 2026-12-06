using OpenCvSharp;

namespace Viga.Camera;

/// <summary>
///     A video file being recorded from a <see cref="CameraCapture" />; dispose it to stop recording.
/// </summary>
/// <remarks>The recording also stops, and the file is closed, when the capture stops.</remarks>
public sealed class CameraRecording : IDisposable
{
    private readonly VideoWriter _writer;
    private readonly CameraCapture _capture;
    private long _framesWritten;
    private bool _closed;

    internal CameraRecording(string path, VideoWriter writer, CameraCapture capture)
    {
        Path = path;
        _writer = writer;
        _capture = capture;
    }

    /// <summary>Gets the file being written.</summary>
    public string Path { get; }

    /// <summary>Gets the number of frames written so far.</summary>
    public long FramesWritten => Interlocked.Read(ref _framesWritten);

    /// <summary>Gets whether the recording has stopped and the file is closed.</summary>
    public bool IsClosed => Volatile.Read(ref _closed);

    /// <summary>Stops recording and closes the file.</summary>
    public void Dispose() => _capture.EndRecording(this);

    // The capture calls these with its lock held, so a frame is never written while the file closes.
    internal void Write(Mat frame)
    {
        if (_closed)
        {
            return;
        }

        _writer.Write(frame);
        Interlocked.Increment(ref _framesWritten);
    }

    internal void Close()
    {
        if (_closed)
        {
            return;
        }

        Volatile.Write(ref _closed, true);
        _writer.Dispose();
    }
}
