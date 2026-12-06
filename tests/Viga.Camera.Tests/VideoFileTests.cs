using Microsoft.Extensions.Logging.Abstractions;
using OpenCvSharp;

namespace Viga.Camera.Tests;

// The whole engine with OpenCV, reading and writing real video files: what a camera does, without a camera.
public sealed class VideoFileTests : IDisposable
{
    private const int FrameCount = 30;
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(20);
    private static readonly Size VideoSize = new(160, 120);

    private readonly string _folder = Directory.CreateTempSubdirectory("viga-camera-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    // Frame i (from 1) has blue i * 8, so a frame read back tells which one it is; MJPG keeps it within 2.
    private string Video(string name = "input.avi")
    {
        var path = Path.Combine(_folder, name);
        using var writer = new VideoWriter(path, FourCC.MJPG, 10, VideoSize);
        writer.IsOpened().ShouldBeTrue();
        for (var i = 1; i <= FrameCount; i++)
        {
            using var frame = new Mat(VideoSize, MatType.CV_8UC3, new Scalar(i * 8, 64, 128));
            writer.Write(frame);
        }

        return path;
    }

    private static CameraCapture FromFile(string path) =>
        new(new CameraCaptureOptions { FilePath = path }, TimeProvider.System, NullLogger<CameraCapture>.Instance);

    private static int FrameIndex(Mat image) => (int)Math.Round(image.Mean().Val0 / 8);

    [Fact]
    public async Task AFile_GivesEveryFrameInOrder_ThenStopsAtItsEnd()
    {
        await using var camera = FromFile(Video());
        var indexes = new List<int>();
        var stopped = new TaskCompletionSource<CameraStopReason>(TaskCreationOptions.RunContinuationsAsynchronously);
        camera.FrameCaptured += (_, e) => indexes.Add(FrameIndex(e.Frame.Image));
        camera.Stopped += (_, e) => stopped.TrySetResult(e.Reason);

        await camera.StartAsync(Token).WaitAsync(Patience, Token);

        (await stopped.Task.WaitAsync(Patience, Token)).ShouldBe(CameraStopReason.EndOfFile);
        indexes.ShouldBe(Enumerable.Range(1, FrameCount));
        camera.FrameSize.ShouldBe(VideoSize);
    }

    [Fact]
    public async Task ARecording_WritesTheFramesThatFollow_AndClosesAtTheEnd()
    {
        await using var camera = FromFile(Video());
        using var firstFrame = new ManualResetEventSlim();
        using var recordingStarted = new ManualResetEventSlim();
        var stopped = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        camera.FrameCaptured += (_, e) =>
        {
            if (e.Frame.Number == 1)
            {
                firstFrame.Set();
                recordingStarted.Wait(Patience, Token);
            }
        };
        camera.Stopped += (_, _) => stopped.TrySetResult();
        await camera.StartAsync(Token).WaitAsync(Patience, Token);
        firstFrame.Wait(Patience, Token);

        var path = Path.Combine(_folder, "recording.avi");
        using var recording = camera.StartRecording(path);
        recordingStarted.Set();
        await stopped.Task.WaitAsync(Patience, Token);

        recording.IsClosed.ShouldBeTrue();
        recording.FramesWritten.ShouldBe(FrameCount - 1);
        using var replay = new VideoCapture(path);
        replay.FrameCount.ShouldBe(FrameCount - 1);
        replay.Fps.ShouldBe(10, tolerance: 0.01);
        using var frame = new Mat();
        replay.Read(frame).ShouldBeTrue();
        FrameIndex(frame).ShouldBe(2);
    }

    [Fact]
    public async Task ARecording_StopsWhenDisposed()
    {
        await using var camera = FromFile(Video());
        using var paused = new ManualResetEventSlim();
        using var resume = new ManualResetEventSlim();
        CameraRecording? recording = null;
        var stopped = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        camera.FrameCaptured += (_, e) =>
        {
            if (e.Frame.Number == 5)
            {
                // Disposed from a handler: frames 2 to 5 are written, the rest are not.
                recording!.Dispose();
            }

            if (e.Frame.Number == 1)
            {
                paused.Set();
                resume.Wait(Patience, Token);
            }
        };
        camera.Stopped += (_, _) => stopped.TrySetResult();
        await camera.StartAsync(Token).WaitAsync(Patience, Token);
        paused.Wait(Patience, Token);

        recording = camera.StartRecording(Path.Combine(_folder, "short.avi"));
        resume.Set();
        await stopped.Task.WaitAsync(Patience, Token);

        recording.FramesWritten.ShouldBe(4);
        using var replay = new VideoCapture(recording.Path);
        replay.FrameCount.ShouldBe(4);
    }

    [Fact]
    public async Task StartRecording_ThrowsForAFileItCannotWrite()
    {
        await using var camera = FromFile(Video());
        using var paused = new ManualResetEventSlim();
        using var resume = new ManualResetEventSlim();
        camera.FrameCaptured += (_, e) =>
        {
            if (e.Frame.Number == 1)
            {
                paused.Set();
                resume.Wait(Patience, Token);
            }
        };
        await camera.StartAsync(Token).WaitAsync(Patience, Token);
        paused.Wait(Patience, Token);

        try
        {
            Should.Throw<IOException>(() => camera.StartRecording(Path.Combine(_folder, "missing", "video.avi")));
        }
        finally
        {
            resume.Set();
        }
    }

    [Fact]
    public async Task TakePictureAsync_GivesTheNextFrame_WhichEncodesAndSaves()
    {
        await using var camera = FromFile(Video());
        using var paused = new ManualResetEventSlim();
        using var resume = new ManualResetEventSlim();
        camera.FrameCaptured += (_, e) =>
        {
            if (e.Frame.Number == 3)
            {
                paused.Set();
                resume.Wait(Patience, Token);
            }
        };
        await camera.StartAsync(Token).WaitAsync(Patience, Token);
        paused.Wait(Patience, Token);

        var taking = camera.TakePictureAsync(Token);
        resume.Set();
        using var picture = await taking.WaitAsync(Patience, Token);

        picture.Number.ShouldBe(4);
        FrameIndex(picture.Image).ShouldBe(4);
        (picture.Width, picture.Height).ShouldBe((160, 120));
        picture.Encode(".png").Take(4).ShouldBe(new byte[] { 0x89, (byte)'P', (byte)'N', (byte)'G' });
        picture.Encode(".jpg").Take(2).ShouldBe(new byte[] { 0xFF, 0xD8 });
        var saved = Path.Combine(_folder, "picture.png");
        picture.Save(saved);
        using var loaded = Cv2.ImRead(saved);
        loaded.Size().ShouldBe(VideoSize);
    }

    [Fact]
    public async Task AClone_OutlivesTheFrame()
    {
        await using var camera = FromFile(Video());
        var clone = new TaskCompletionSource<CameraFrame>(TaskCreationOptions.RunContinuationsAsynchronously);
        camera.FrameCaptured += (_, e) => clone.TrySetResult(e.Frame.Clone());
        await camera.StartAsync(Token).WaitAsync(Patience, Token);

        using var copy = await clone.Task.WaitAsync(Patience, Token);
        await camera.StopAsync().WaitAsync(Patience, Token);

        copy.Number.ShouldBe(1);
        FrameIndex(copy.Image).ShouldBe(1);
    }

    [Fact]
    public void Encode_ThrowsForAnUnknownFormat()
    {
        using var frame = new CameraFrame(new Mat(VideoSize, MatType.CV_8UC3, Scalar.All(0)), 1, DateTimeOffset.UnixEpoch);

        Should.Throw<OpenCVException>(() => frame.Encode(".unknown"));
        Should.Throw<ArgumentException>(() => frame.Encode(" "));
    }

    [Fact]
    public void Save_ThrowsWhenTheFolderIsMissing()
    {
        using var frame = new CameraFrame(new Mat(VideoSize, MatType.CV_8UC3, Scalar.All(0)), 1, DateTimeOffset.UnixEpoch);

        Should.Throw<Exception>(() => frame.Save(Path.Combine(_folder, "missing", "picture.png")))
            .ShouldBeAssignableTo<IOException>();
    }

    [Fact]
    public async Task StartAsync_ThrowsForAMissingFile()
    {
        await using var camera = FromFile(Path.Combine(_folder, "missing.avi"));

        await Should.ThrowAsync<FileNotFoundException>(() => camera.StartAsync(Token).WaitAsync(Patience, Token));
    }

    [Fact]
    public async Task StartAsync_ThrowsForAFileThatIsNotAVideo()
    {
        var path = Path.Combine(_folder, "notes.avi");
        await File.WriteAllTextAsync(path, "not a video", Token);
        await using var camera = FromFile(path);

        await Should.ThrowAsync<IOException>(() => camera.StartAsync(Token).WaitAsync(Patience, Token));
    }
}
