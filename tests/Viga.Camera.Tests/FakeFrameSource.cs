using System.Collections.Concurrent;
using OpenCvSharp;

namespace Viga.Camera.Tests;

// A camera the test drives: each read takes the next queued step, or finds no frame when none is queued.
internal sealed class FakeFrameSource(bool isFile = false) : IFrameSource
{
    public static readonly Size FrameSize = new(64, 48);

    private readonly BlockingCollection<Func<Mat, bool>> _steps = [];
    private int _reads;
    private int _disposals;

    public bool IsFile { get; } = isFile;

    public double FrameRate { get; set; } = 25;

    public int Reads => Volatile.Read(ref _reads);

    public int Disposals => Volatile.Read(ref _disposals);

    // A frame whose pixels all have the given blue value, so tests can tell frames apart.
    public FakeFrameSource Frame(int blue)
    {
        _steps.Add(mat =>
        {
            mat.Create(FrameSize, MatType.CV_8UC3);
            mat.SetTo(new Scalar(blue, 0, 0));
            return true;
        });
        return this;
    }

    public FakeFrameSource Frames(int count)
    {
        for (var i = 1; i <= count; i++)
        {
            Frame(i);
        }

        return this;
    }

    // A read that reports success but leaves the frame empty, as some backends do.
    public FakeFrameSource EmptyFrame()
    {
        _steps.Add(_ => true);
        return this;
    }

    public FakeFrameSource Failure(Exception exception)
    {
        _steps.Add(_ => throw exception);
        return this;
    }

    public bool Read(Mat frame)
    {
        Interlocked.Increment(ref _reads);
        return _steps.TryTake(out var step, TimeSpan.FromMilliseconds(5)) && step(frame);
    }

    public void Dispose()
    {
        Interlocked.Increment(ref _disposals);
        _steps.Dispose();
    }
}
