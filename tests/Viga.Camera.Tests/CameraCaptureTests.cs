using Microsoft.Extensions.Logging.Testing;
using Microsoft.Extensions.Time.Testing;

namespace Viga.Camera.Tests;

// The capture loop, with a simulated camera and clock.
public sealed class CameraCaptureTests
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(10);

    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 6, 10, 0, 0, TimeSpan.Zero));
    private readonly FakeLogger<CameraCapture> _logger = new();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private CameraCapture Capture(FakeFrameSource source, Action<CameraCaptureOptions>? configure = null)
    {
        var options = new CameraCaptureOptions { DeviceIndex = 0, DisconnectedAfter = TimeSpan.FromSeconds(5) };
        configure?.Invoke(options);
        return new CameraCapture(options, _time, _logger, () => source);
    }

    private static async Task<T> Within<T>(Task<T> task) => await task.WaitAsync(Patience, Token);

    private static async Task Within(Task task) => await task.WaitAsync(Patience, Token);

    [Fact]
    public async Task StartAsync_CompletesWithTheFirstFrame()
    {
        var source = new FakeFrameSource().Frame(1);
        await using var camera = Capture(source);

        await Within(camera.StartAsync(Token));

        camera.IsRunning.ShouldBeTrue();
        camera.FrameSize.ShouldBe(FakeFrameSource.FrameSize);
    }

    [Fact]
    public async Task FrameCaptured_GetsEachFrameInOrder_WithItsNumberAndTime()
    {
        var source = new FakeFrameSource();
        await using var camera = Capture(source);
        var seen = new List<(long Number, double Blue, DateTimeOffset At)>();
        var third = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        camera.FrameCaptured += (_, e) =>
        {
            seen.Add((e.Frame.Number, e.Frame.Image.Mean().Val0, e.Frame.CapturedAt));
            if (e.Frame.Number == 3)
            {
                third.TrySetResult();
            }
        };

        source.Frames(3);
        await Within(camera.StartAsync(Token));
        await Within(third.Task);

        seen.Select(frame => frame.Number).ShouldBe([1L, 2L, 3L]);
        seen.Select(frame => frame.Blue).ShouldBe([1.0, 2.0, 3.0]);
        seen.ShouldAllBe(frame => frame.At == _time.GetUtcNow());
    }

    [Fact]
    public async Task EmptyFrames_AreNotDelivered()
    {
        var source = new FakeFrameSource().EmptyFrame().Frame(7);
        await using var camera = Capture(source);
        var first = new TaskCompletionSource<double>(TaskCreationOptions.RunContinuationsAsynchronously);
        camera.FrameCaptured += (_, e) => first.TrySetResult(e.Frame.Image.Mean().Val0);

        await Within(camera.StartAsync(Token));

        (await Within(first.Task)).ShouldBe(7);
    }

    [Fact]
    public async Task TakePictureAsync_ReturnsACopyOfTheNextFrame()
    {
        var source = new FakeFrameSource().Frame(1);
        await using var camera = Capture(source);
        await Within(camera.StartAsync(Token));

        var picture = camera.TakePictureAsync(Token);
        source.Frame(2);
        using var frame = await Within(picture);

        frame.Number.ShouldBe(2);
        frame.Image.Mean().Val0.ShouldBe(2);
        frame.Image.IsDisposed.ShouldBeFalse();
    }

    [Fact]
    public async Task TakePictureAsync_ServesEveryWaitingCaller()
    {
        var source = new FakeFrameSource().Frame(1);
        await using var camera = Capture(source);
        await Within(camera.StartAsync(Token));

        var first = camera.TakePictureAsync(Token);
        var second = camera.TakePictureAsync(Token);
        source.Frame(2);
        using var a = await Within(first);
        using var b = await Within(second);

        a.Number.ShouldBe(2);
        b.Number.ShouldBe(2);
        a.Image.ShouldNotBeSameAs(b.Image);
    }

    [Fact]
    public async Task TakePictureAsync_FailsWhenTheCaptureStopsFirst()
    {
        var source = new FakeFrameSource().Frame(1);
        await using var camera = Capture(source);
        await Within(camera.StartAsync(Token));

        var picture = camera.TakePictureAsync(Token);
        await Within(camera.StopAsync());

        await Should.ThrowAsync<InvalidOperationException>(() => Within(picture));
    }

    [Fact]
    public async Task TakePictureAsync_ThrowsWhenNotRunning()
    {
        await using var camera = Capture(new FakeFrameSource());

        await Should.ThrowAsync<InvalidOperationException>(() => camera.TakePictureAsync(Token));
    }

    [Fact]
    public async Task TakePictureAsync_StopsWaitingWhenCanceled()
    {
        var source = new FakeFrameSource().Frame(1);
        await using var camera = Capture(source);
        await Within(camera.StartAsync(Token));
        using var cancellation = new CancellationTokenSource();

        var picture = camera.TakePictureAsync(cancellation.Token);
        await cancellation.CancelAsync();

        await Should.ThrowAsync<OperationCanceledException>(() => Within(picture));
        camera.IsRunning.ShouldBeTrue();
    }

    [Fact]
    public async Task StopAsync_StopsWithRequested_AndReleasesTheSource()
    {
        var source = new FakeFrameSource().Frame(1);
        await using var camera = Capture(source);
        var stopped = new List<CameraStoppedEventArgs>();
        camera.Stopped += (_, e) => stopped.Add(e);
        await Within(camera.StartAsync(Token));

        await Within(camera.StopAsync());

        camera.IsRunning.ShouldBeFalse();
        stopped.Count.ShouldBe(1);
        stopped[0].Reason.ShouldBe(CameraStopReason.Requested);
        stopped[0].Exception.ShouldBeNull();
        source.Disposals.ShouldBe(1);
    }

    [Fact]
    public async Task StopAsync_DoesNothingWhenNotRunning()
    {
        await using var camera = Capture(new FakeFrameSource());

        await Within(camera.StopAsync());

        camera.IsRunning.ShouldBeFalse();
    }

    [Fact]
    public async Task StopAsync_FromAHandler_DoesNotWaitForItself()
    {
        var source = new FakeFrameSource().Frame(1);
        await using var camera = Capture(source);
        var returned = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var stopped = new TaskCompletionSource<CameraStopReason>(TaskCreationOptions.RunContinuationsAsynchronously);
        camera.Stopped += (_, e) => stopped.TrySetResult(e.Reason);
        camera.FrameCaptured += (_, e) =>
        {
            if (e.Frame.Number == 2)
            {
                camera.StopAsync().IsCompleted.ShouldBeTrue();
                returned.TrySetResult();
            }
        };
        await Within(camera.StartAsync(Token));

        source.Frame(2);

        await Within(returned.Task);
        (await Within(stopped.Task)).ShouldBe(CameraStopReason.Requested);
    }

    [Fact]
    public async Task StopAsync_FromAStoppedHandler_DoesNotWaitForItself()
    {
        var source = new FakeFrameSource().Frame(1);
        await using var camera = Capture(source);
        var completed = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        camera.Stopped += (_, _) => completed.TrySetResult(camera.StopAsync().IsCompleted);
        await Within(camera.StartAsync(Token));

        _time.Advance(TimeSpan.FromSeconds(5));

        (await Within(completed.Task)).ShouldBeTrue();
    }

    [Fact]
    public async Task StopAsync_WaitsForTheStoppedHandlers()
    {
        var source = new FakeFrameSource().Frame(1);
        await using var camera = Capture(source);
        using var inHandler = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        camera.Stopped += (_, _) =>
        {
            inHandler.Set();
            release.Wait(Patience, Token);
        };
        await Within(camera.StartAsync(Token));
        _time.Advance(TimeSpan.FromSeconds(5));
        inHandler.Wait(Patience, Token).ShouldBeTrue();

        var stop = camera.StopAsync();

        stop.IsCompleted.ShouldBeFalse();
        camera.IsRunning.ShouldBeFalse();
        release.Set();
        await Within(stop);
    }

    [Fact]
    public async Task ACameraWithoutFramesForDisconnectedAfter_StopsAsDisconnected()
    {
        var source = new FakeFrameSource().Frame(1);
        await using var camera = Capture(source);
        var stopped = new TaskCompletionSource<CameraStopReason>(TaskCreationOptions.RunContinuationsAsynchronously);
        camera.Stopped += (_, e) => stopped.TrySetResult(e.Reason);
        await Within(camera.StartAsync(Token));

        _time.Advance(TimeSpan.FromSeconds(5));

        (await Within(stopped.Task)).ShouldBe(CameraStopReason.Disconnected);
        camera.IsRunning.ShouldBeFalse();
        source.Disposals.ShouldBe(1);
    }

    [Fact]
    public async Task ACameraWithoutFramesForLessThanDisconnectedAfter_KeepsRunning()
    {
        var source = new FakeFrameSource().Frame(1);
        await using var camera = Capture(source);
        await Within(camera.StartAsync(Token));

        _time.Advance(TimeSpan.FromSeconds(5) - TimeSpan.FromTicks(1));
        var reads = source.Reads;
        await Within(WaitUntil(() => source.Reads >= reads + 5));

        camera.IsRunning.ShouldBeTrue();
    }

    [Fact]
    public async Task AFrame_RestartsTheDisconnectionTimer()
    {
        var source = new FakeFrameSource().Frame(1);
        await using var camera = Capture(source);
        var second = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        camera.FrameCaptured += (_, e) =>
        {
            if (e.Frame.Number == 2)
            {
                second.TrySetResult();
            }
        };
        await Within(camera.StartAsync(Token));

        _time.Advance(TimeSpan.FromSeconds(4));
        source.Frame(2);
        await Within(second.Task);
        _time.Advance(TimeSpan.FromSeconds(4));
        var reads = source.Reads;
        await Within(WaitUntil(() => source.Reads >= reads + 5));

        camera.IsRunning.ShouldBeTrue();
    }

    [Fact]
    public async Task StartAsync_ThrowsWhenNoFrameArrivesWithinDisconnectedAfter()
    {
        var source = new FakeFrameSource();
        await using var camera = Capture(source);
        var stopped = 0;
        camera.Stopped += (_, _) => stopped++;

        var start = camera.StartAsync(Token);
        await Within(WaitUntil(() => source.Reads > 0));
        _time.Advance(TimeSpan.FromSeconds(5));

        (await Should.ThrowAsync<IOException>(() => Within(start))).Message.ShouldContain("no frame");
        camera.IsRunning.ShouldBeFalse();
        stopped.ShouldBe(0);
    }

    [Fact]
    public async Task StartAsync_ThrowsWhatOpeningTheSourceThrew()
    {
        var failure = new IOException("Camera 3 could not be opened");
        await using var camera = new CameraCapture(new CameraCaptureOptions { DeviceIndex = 3 }, _time, _logger,
            () => throw failure);

        (await Should.ThrowAsync<IOException>(() => Within(camera.StartAsync(Token)))).ShouldBeSameAs(failure);
        camera.IsRunning.ShouldBeFalse();
    }

    [Fact]
    public async Task StartAsync_ThrowsWhatTheFirstReadThrew()
    {
        var failure = new InvalidOperationException("driver failure");
        var source = new FakeFrameSource().Failure(failure);
        await using var camera = Capture(source);

        (await Should.ThrowAsync<InvalidOperationException>(() => Within(camera.StartAsync(Token))))
            .ShouldBeSameAs(failure);
        source.Disposals.ShouldBe(1);
    }

    [Fact]
    public async Task StartAsync_ThrowsForAnEmptyFile()
    {
        await using var camera = Capture(new FakeFrameSource(isFile: true));

        (await Should.ThrowAsync<IOException>(() => Within(camera.StartAsync(Token)))).Message
            .ShouldContain("no frames");
    }

    [Fact]
    public async Task AReadThatThrows_StopsAsFailed_WithTheException()
    {
        var failure = new InvalidOperationException("driver failure");
        var source = new FakeFrameSource().Frame(1);
        await using var camera = Capture(source);
        var stopped = new TaskCompletionSource<CameraStoppedEventArgs>(TaskCreationOptions.RunContinuationsAsynchronously);
        camera.Stopped += (_, e) => stopped.TrySetResult(e);
        await Within(camera.StartAsync(Token));

        source.Failure(failure);

        var args = await Within(stopped.Task);
        args.Reason.ShouldBe(CameraStopReason.Failed);
        args.Exception.ShouldBeSameAs(failure);
        _logger.Collector.GetSnapshot().ShouldContain(record => record.Exception == failure);
    }

    [Fact]
    public async Task TheEndOfAFile_StopsAsEndOfFile()
    {
        var source = new FakeFrameSource(isFile: true).Frames(2);
        await using var camera = Capture(source);
        var stopped = new TaskCompletionSource<CameraStopReason>(TaskCreationOptions.RunContinuationsAsynchronously);
        camera.Stopped += (_, e) => stopped.TrySetResult(e.Reason);

        await Within(camera.StartAsync(Token));

        (await Within(stopped.Task)).ShouldBe(CameraStopReason.EndOfFile);
    }

    [Fact]
    public async Task AHandlerThatThrows_IsReported_AndTheOthersStillRun()
    {
        var source = new FakeFrameSource().Frame(1);
        await using var camera = Capture(source);
        var failure = new InvalidOperationException("handler bug");
        var reported = new TaskCompletionSource<CameraHandlerFailedEventArgs>(TaskCreationOptions.RunContinuationsAsynchronously);
        var second = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        camera.FrameCaptured += (_, _) => throw failure;
        camera.FrameCaptured += (_, e) =>
        {
            if (e.Frame.Number == 2)
            {
                second.TrySetResult();
            }
        };
        camera.HandlerFailed += (_, e) => reported.TrySetResult(e);

        await Within(camera.StartAsync(Token));
        source.Frame(2);

        var args = await Within(reported.Task);
        args.EventName.ShouldBe(nameof(CameraCapture.FrameCaptured));
        args.Exception.ShouldBeSameAs(failure);
        await Within(second.Task);
        camera.IsRunning.ShouldBeTrue();
    }

    [Fact]
    public async Task AHandlerFailedHandlerThatThrows_IsLogged_AndTheCaptureGoesOn()
    {
        var source = new FakeFrameSource().Frame(1);
        await using var camera = Capture(source);
        var second = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        camera.FrameCaptured += (_, e) =>
        {
            if (e.Frame.Number == 2)
            {
                second.TrySetResult();
            }

            throw new InvalidOperationException("handler bug");
        };
        camera.HandlerFailed += (_, _) => throw new InvalidOperationException("reporting bug");

        await Within(camera.StartAsync(Token));
        source.Frame(2);

        await Within(second.Task);
        camera.IsRunning.ShouldBeTrue();
        _logger.Collector.GetSnapshot().ShouldContain(record => record.Exception != null
                                                                && record.Exception.Message == "reporting bug");
    }

    [Fact]
    public async Task TheFrameOfAnEvent_IsReleasedAfterTheHandlers()
    {
        var source = new FakeFrameSource().Frame(1);
        await using var camera = Capture(source);
        var frame = new TaskCompletionSource<CameraFrame>(TaskCreationOptions.RunContinuationsAsynchronously);
        camera.FrameCaptured += (_, e) => frame.TrySetResult(e.Frame);
        await Within(camera.StartAsync(Token));

        var given = await Within(frame.Task);
        await Within(WaitUntil(() => given.Image.IsDisposed));
    }

    [Fact]
    public async Task AStoppedHandler_SeesTheCaptureStopped_AndCanStartItAgain()
    {
        var source = new FakeFrameSource().Frame(1);
        var sources = new Queue<FakeFrameSource>([source, new FakeFrameSource().Frame(2)]);
        await using var camera = new CameraCapture(new CameraCaptureOptions { DeviceIndex = 0 }, _time, _logger,
            () => sources.Dequeue());
        var runningInHandler = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        Task? restart = null;
        camera.Stopped += (_, _) =>
        {
            runningInHandler.TrySetResult(camera.IsRunning);
            restart = camera.StartAsync(Token);
        };
        await Within(camera.StartAsync(Token));

        await Within(camera.StopAsync());

        (await Within(runningInHandler.Task)).ShouldBeFalse();
        await Within(restart.ShouldNotBeNull());
        camera.IsRunning.ShouldBeTrue();
    }

    [Fact]
    public async Task StartAsync_ThrowsWhenAlreadyRunning()
    {
        await using var camera = Capture(new FakeFrameSource().Frame(1));
        await Within(camera.StartAsync(Token));

        await Should.ThrowAsync<InvalidOperationException>(() => camera.StartAsync(Token));
    }

    [Fact]
    public async Task StartAsync_CanRunAgainAfterAStop()
    {
        var sources = new Queue<FakeFrameSource>([new FakeFrameSource().Frame(1), new FakeFrameSource().Frame(2)]);
        await using var camera = new CameraCapture(new CameraCaptureOptions { DeviceIndex = 0 }, _time, _logger,
            () => sources.Dequeue());
        await Within(camera.StartAsync(Token));
        await Within(camera.StopAsync());

        await Within(camera.StartAsync(Token));

        camera.IsRunning.ShouldBeTrue();
    }

    [Fact]
    public async Task StartAsync_WhenCanceled_StopsTheCapture()
    {
        var source = new FakeFrameSource();
        await using var camera = Capture(source);
        using var cancellation = new CancellationTokenSource();

        var start = camera.StartAsync(cancellation.Token);
        await Within(WaitUntil(() => source.Reads > 0));
        await cancellation.CancelAsync();

        await Should.ThrowAsync<OperationCanceledException>(() => Within(start));
        camera.IsRunning.ShouldBeFalse();
        source.Disposals.ShouldBe(1);
    }

    [Fact]
    public async Task DisposeAsync_StopsTheCapture_AndForbidsStarting()
    {
        var source = new FakeFrameSource().Frame(1);
        var opened = 0;
        // A working camera for any later start, so only the disposal can refuse it.
        var camera = new CameraCapture(new CameraCaptureOptions { DeviceIndex = 0 }, _time, _logger,
            () => ++opened == 1 ? source : new FakeFrameSource().Frame(2));
        await Within(camera.StartAsync(Token));

        await camera.DisposeAsync();
        await camera.DisposeAsync();

        camera.IsRunning.ShouldBeFalse();
        source.Disposals.ShouldBe(1);
        await Should.ThrowAsync<ObjectDisposedException>(() => camera.StartAsync(Token));
        opened.ShouldBe(1);
    }

    [Fact]
    public async Task StartRecording_ThrowsWhenNotRunning()
    {
        await using var camera = Capture(new FakeFrameSource());

        Should.Throw<InvalidOperationException>(() => camera.StartRecording("video.avi"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public async Task StartRecording_RejectsABlankPath(string path)
    {
        await using var camera = Capture(new FakeFrameSource());

        Should.Throw<ArgumentException>(() => camera.StartRecording(path));
    }

    [Fact]
    public async Task Name_DescribesTheSource_UnlessSet()
    {
        await using var byIndex = Capture(new FakeFrameSource(), o => o.DeviceIndex = 2);
        await using var byName = Capture(new FakeFrameSource(), o => { o.DeviceIndex = null; o.DeviceName = "C920"; });
        await using var named = Capture(new FakeFrameSource(), o => o.Name = "Front door");

        byIndex.Name.ShouldBe("camera 2");
        byName.Name.ShouldBe("C920");
        named.Name.ShouldBe("Front door");
    }

    [Fact]
    public async Task TheLog_TellsStartsAndStops()
    {
        var source = new FakeFrameSource().Frame(1);
        await using var camera = Capture(source, o => o.Name = "desk");
        await Within(camera.StartAsync(Token));
        await Within(camera.StopAsync());

        var messages = _logger.Collector.GetSnapshot().Select(record => record.Message).ToList();
        messages.ShouldContain("Camera capture desk started with 64x48 frames");
        messages.ShouldContain("Camera capture desk stopped: Requested");
    }

    private static async Task WaitUntil(Func<bool> condition)
    {
        while (!condition())
        {
            await Task.Delay(5, Token);
        }
    }
}
