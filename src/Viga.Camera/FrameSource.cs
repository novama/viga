using OpenCvSharp;

namespace Viga.Camera;

// Where frames come from; tests replace it to simulate a camera that fails or goes away.
internal interface IFrameSource : IDisposable
{
    // Whether the source is a file, which ends, rather than a camera, which can only go away.
    bool IsFile { get; }

    // The frame rate the source reports; 0 when it reports none.
    double FrameRate { get; }

    // Reads the next frame into the given Mat; false or an empty Mat when there is none.
    bool Read(Mat frame);
}

// Opens a camera or a file with OpenCV.
internal sealed class VideoCaptureSource : IFrameSource
{
    private readonly VideoCapture _capture;

    private VideoCaptureSource(VideoCapture capture, bool isFile)
    {
        _capture = capture;
        IsFile = isFile;
    }

    public bool IsFile { get; }

    public double FrameRate => _capture.Fps;

    // On Windows the DirectShow backend numbers cameras as CameraDevices lists them, and in a probe on Windows 11 it
    // opened a camera in about a second where Media Foundation took up to nine. Linux reads video4linux devices; macOS
    // has AVFoundation only.
    private static VideoCaptureAPIs CameraBackend =>
        OperatingSystem.IsWindows() ? VideoCaptureAPIs.DSHOW
        : OperatingSystem.IsLinux() ? VideoCaptureAPIs.V4L2
        : VideoCaptureAPIs.ANY;

    public static VideoCaptureSource OpenCamera(int index, CameraCaptureOptions options)
    {
        var capture = new VideoCapture(index, CameraBackend);
        if (!capture.IsOpened())
        {
            capture.Dispose();
            throw new IOException($"Camera {index} could not be opened: it is missing, in use or not allowed.");
        }

        // The camera picks the closest size and rate it supports; failing to set them is not an error.
        if (options.FrameWidth is { } width)
        {
            capture.Set(VideoCaptureProperties.FrameWidth, width);
        }

        if (options.FrameHeight is { } height)
        {
            capture.Set(VideoCaptureProperties.FrameHeight, height);
        }

        if (options.FrameRate is { } rate)
        {
            capture.Set(VideoCaptureProperties.Fps, rate);
        }

        return new VideoCaptureSource(capture, isFile: false);
    }

    public static VideoCaptureSource OpenFile(string path)
    {
        if (!File.Exists(path))
        {
            throw new FileNotFoundException($"The video file does not exist: '{path}'.", path);
        }

        var capture = new VideoCapture(path);
        if (!capture.IsOpened())
        {
            capture.Dispose();
            throw new IOException($"The video file could not be opened: '{path}'.");
        }

        return new VideoCaptureSource(capture, isFile: true);
    }

    public bool Read(Mat frame) => _capture.Read(frame);

    public void Dispose() => _capture.Dispose();
}
