using Microsoft.Extensions.Logging;
using OpenCvSharp;
using LogLevel = Microsoft.Extensions.Logging.LogLevel;

namespace Viga.Camera;

/// <summary>
///     Captures frames from a camera or a video file on a thread of its own: raises an event for each frame, takes
///     pictures, records video, and stops when the camera goes away.
/// </summary>
/// <remarks>
///     <para>
///         <see cref="StartAsync" /> opens the source and completes with the first frame. Then
///         <see cref="FrameCaptured" /> runs for every frame on the capture thread, so a slow handler lowers the frame
///         rate; copy what you need and return. <see cref="Stopped" /> tells when and why the capture ends.
///     </para>
///     <para>
///         The application adds the OpenCvSharp4 runtime package for its operating system; see the package README.
///     </para>
/// </remarks>
/// <example>
///     <code>
///     await using var camera = new CameraCapture(new CameraCaptureOptions { DeviceName = "HD Pro Webcam C920" },
///         TimeProvider.System, logger);
///     await camera.StartAsync(cancellationToken);
///     using var picture = await camera.TakePictureAsync(cancellationToken);
///     picture.Save("picture.jpg");
///     </code>
/// </example>
public sealed partial class CameraCapture : IAsyncDisposable
{
    // How long to wait between reads that return nothing, so a camera that is gone does not spin the thread.
    private static readonly TimeSpan RetryDelay = TimeSpan.FromMilliseconds(10);

    // Some cameras report no frame rate; a recording needs one.
    private const double DefaultRecordingFrameRate = 30;

    private readonly CameraCaptureOptions _options;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger _logger;
    private readonly Func<IFrameSource> _openSource;
    private readonly Lock _lock = new();
    private readonly List<TaskCompletionSource<CameraFrame>> _pictureRequests = [];
    private readonly List<CameraRecording> _recordings = [];

    private Thread? _thread;
    private TaskCompletionSource? _started;
    private TaskCompletionSource? _finished;

    // The thread of the run that _finished belongs to; kept, unlike _thread, until Stopped has run.
    private Thread? _finishingThread;

    private volatile bool _stopRequested;
    private bool _disposed;

    // Set by the capture thread and read by callers; guarded by _lock.
    private double _frameRate;
    private Size? _frameSize;

    /// <summary>
    ///     Creates a stopped capture; call <see cref="StartAsync" /> to begin.
    /// </summary>
    /// <param name="options">The settings. They are copied, so later changes to the instance have no effect.</param>
    /// <param name="timeProvider">The clock for frame times and <see cref="CameraCaptureOptions.DisconnectedAfter" />, such as <see cref="TimeProvider.System" />.</param>
    /// <param name="logger">The logger, such as one from dependency injection or <c>NullLogger&lt;CameraCapture&gt;.Instance</c>.</param>
    /// <exception cref="ArgumentNullException"><paramref name="options" />, <paramref name="timeProvider" /> or <paramref name="logger" /> is null.</exception>
    /// <exception cref="ArgumentException">
    ///     Not exactly one of <see cref="CameraCaptureOptions.DeviceName" />, <see cref="CameraCaptureOptions.DeviceIndex" />
    ///     and <see cref="CameraCaptureOptions.FilePath" /> is set, or another setting is out of range.
    /// </exception>
    public CameraCapture(CameraCaptureOptions options, TimeProvider timeProvider, ILogger<CameraCapture> logger)
        : this(Copy(options), timeProvider, logger, openSource: null)
    {
    }

    // Tests pass openSource to simulate a camera.
    internal CameraCapture(CameraCaptureOptions options, TimeProvider timeProvider, ILogger logger,
        Func<IFrameSource>? openSource)
    {
        ArgumentNullException.ThrowIfNull(timeProvider);
        ArgumentNullException.ThrowIfNull(logger);
        ThrowIfInvalid(options);
        _options = options;
        _timeProvider = timeProvider;
        _logger = new GuardedLogger(logger);
        _openSource = openSource ?? OpenSource;
        Name = !string.IsNullOrWhiteSpace(options.Name) ? options.Name
            : options.DeviceName ?? options.FilePath ?? $"camera {options.DeviceIndex}";
    }

    /// <summary>
    ///     Occurs for each frame, on the capture thread. The frame is released when the handlers return.
    /// </summary>
    public event EventHandler<CameraFrameEventArgs>? FrameCaptured;

    /// <summary>
    ///     Occurs once when a started capture ends, on the capture thread, with the reason.
    /// </summary>
    public event EventHandler<CameraStoppedEventArgs>? Stopped;

    /// <summary>
    ///     Occurs when a handler of another event throws. The exception is logged and the capture goes on.
    /// </summary>
    public event EventHandler<CameraHandlerFailedEventArgs>? HandlerFailed;

    /// <summary>Gets the name used in log entries.</summary>
    public string Name { get; }

    /// <summary>Gets whether the capture is running: started, and not stopped since.</summary>
    public bool IsRunning
    {
        get
        {
            lock (_lock)
            {
                return _thread is not null;
            }
        }
    }

    /// <summary>Gets the size of the frames, known from the first frame on; null before.</summary>
    public Size? FrameSize
    {
        get
        {
            lock (_lock)
            {
                return _frameSize;
            }
        }
    }

    /// <summary>
    ///     Opens the camera or file and starts capturing; completes when the first frame arrives.
    /// </summary>
    /// <param name="cancellationToken">Stops waiting for the first frame; the capture is then stopped.</param>
    /// <returns>A task that completes when the first frame has arrived.</returns>
    /// <exception cref="InvalidOperationException">The capture is already running.</exception>
    /// <exception cref="ObjectDisposedException">The capture was disposed.</exception>
    /// <exception cref="IOException">
    ///     The camera is missing, in use or not allowed, the file cannot be read, or no frame arrived within
    ///     <see cref="CameraCaptureOptions.DisconnectedAfter" />.
    /// </exception>
    /// <exception cref="FileNotFoundException">The video file does not exist.</exception>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken" /> was canceled.</exception>
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        TaskCompletionSource started;
        lock (_lock)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_thread is not null)
            {
                throw new InvalidOperationException($"Camera capture {Name} is already running.");
            }

            _stopRequested = false;
            _frameSize = null;
            _frameRate = 0;
            started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            _started = started;
            _finished = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            _thread = new Thread(Run) { IsBackground = true, Name = $"Camera capture {Name}" };
            _finishingThread = _thread;

            // The handlers must not run in the starter's context: its AsyncLocal values and current Activity.
            using (ExecutionContext.SuppressFlow())
            {
                _thread.Start();
            }
        }

        try
        {
            await started.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            await StopAsync().ConfigureAwait(false);

            // The first frame never came, so the start task fails; nobody awaits it any more, and an unobserved failure
            // would reach TaskScheduler.UnobservedTaskException. Untested: a test that collected the garbage did not
            // see that event even without this line.
            _ = started.Task.Exception;
            throw;
        }
    }

    /// <summary>
    ///     Stops capturing and closes the camera or file; does nothing when the capture is not running.
    /// </summary>
    /// <returns>A task that completes when the capture thread has ended and <see cref="Stopped" /> has run.</returns>
    public Task StopAsync()
    {
        Task finished;
        Thread? thread;
        lock (_lock)
        {
            // _finished outlives _thread: it is set until Stopped has run.
            if (_finished is null)
            {
                return Task.CompletedTask;
            }

            _stopRequested = true;
            finished = _finished.Task;
            thread = _finishingThread;
        }

        // From a handler, on the capture thread, waiting would never end: the thread ends after the handler returns.
        return Thread.CurrentThread == thread ? Task.CompletedTask : finished;
    }

    /// <summary>
    ///     Takes the next frame.
    /// </summary>
    /// <param name="cancellationToken">Stops waiting.</param>
    /// <returns>A copy of the next frame; dispose it.</returns>
    /// <exception cref="InvalidOperationException">The capture is not running, or it stopped before the next frame.</exception>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken" /> was canceled.</exception>
    public async Task<CameraFrame> TakePictureAsync(CancellationToken cancellationToken)
    {
        var request = new TaskCompletionSource<CameraFrame>(TaskCreationOptions.RunContinuationsAsynchronously);
        lock (_lock)
        {
            if (_thread is null || _stopRequested)
            {
                throw new InvalidOperationException($"Camera capture {Name} is not running.");
            }

            _pictureRequests.Add(request);
        }

        try
        {
            return await request.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            // Otherwise the next frame would be copied for nobody, and the copy left to the finalizer.
            lock (_lock)
            {
                _pictureRequests.Remove(request);
            }

            // The capture thread may have handed over a frame meanwhile: release it.
            if (request.Task.IsCompletedSuccessfully)
            {
                request.Task.Result.Dispose();
            }

            throw;
        }
    }

    /// <summary>
    ///     Starts recording the frames to a video file in Motion JPEG (<c>.avi</c>), which every OpenCV runtime writes.
    /// </summary>
    /// <param name="path">The file to write; replaced when it exists.</param>
    /// <returns>The recording; dispose it to stop recording and close the file.</returns>
    /// <exception cref="ArgumentException"><paramref name="path" /> is empty or white space.</exception>
    /// <exception cref="InvalidOperationException">The capture is not running.</exception>
    /// <exception cref="IOException">The file cannot be written with that format.</exception>
    public CameraRecording StartRecording(string path) => StartRecording(path, FourCC.MJPG);

    /// <summary>
    ///     Starts recording the frames to a video file with the given codec.
    /// </summary>
    /// <param name="path">The file to write; replaced when it exists. Its extension must suit the codec.</param>
    /// <param name="codec">The codec, such as <see cref="FourCC.MJPG" /> for <c>.avi</c> or <c>FourCC.FromString("mp4v")</c> for <c>.mp4</c>.</param>
    /// <returns>The recording; dispose it to stop recording and close the file.</returns>
    /// <exception cref="ArgumentException"><paramref name="path" /> is empty or white space.</exception>
    /// <exception cref="InvalidOperationException">The capture is not running.</exception>
    /// <exception cref="IOException">The file cannot be written with that codec.</exception>
    public CameraRecording StartRecording(string path, FourCC codec)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        lock (_lock)
        {
            if (_thread is null || _stopRequested || _frameSize is not { } size)
            {
                throw new InvalidOperationException($"Camera capture {Name} is not running.");
            }

            var frameRate = _frameRate > 0 ? _frameRate : DefaultRecordingFrameRate;
            var writer = new VideoWriter(path, codec, frameRate, size);
            if (!writer.IsOpened())
            {
                writer.Dispose();
                throw new IOException($"Could not write a video to '{path}' with codec {codec}.");
            }

            var recording = new CameraRecording(path, writer, this);
            _recordings.Add(recording);
            LogRecordingStarted(_logger, Name, path, frameRate);
            return recording;
        }
    }

    /// <summary>
    ///     Stops the capture and releases the camera or file.
    /// </summary>
    /// <returns>A task that completes when the capture thread has ended.</returns>
    public async ValueTask DisposeAsync()
    {
        lock (_lock)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
        }

        await StopAsync().ConfigureAwait(false);
    }

    // Called by CameraRecording.Dispose; the writer is closed under the lock, so no frame is being written to it.
    internal void EndRecording(CameraRecording recording)
    {
        lock (_lock)
        {
            if (_recordings.Remove(recording))
            {
                LogRecordingStopped(_logger, Name, recording.Path, recording.FramesWritten);
            }

            recording.Close();
        }
    }

    private static CameraCaptureOptions Copy(CameraCaptureOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        return new CameraCaptureOptions
        {
            DeviceName = options.DeviceName,
            DeviceIndex = options.DeviceIndex,
            FilePath = options.FilePath,
            FrameWidth = options.FrameWidth,
            FrameHeight = options.FrameHeight,
            FrameRate = options.FrameRate,
            DisconnectedAfter = options.DisconnectedAfter,
            Name = options.Name,
        };
    }

    private static void ThrowIfInvalid(CameraCaptureOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        var sources = (string.IsNullOrWhiteSpace(options.DeviceName) ? 0 : 1) + (options.DeviceIndex is null ? 0 : 1)
                      + (string.IsNullOrWhiteSpace(options.FilePath) ? 0 : 1);
        if (sources != 1)
        {
            throw new ArgumentException(
                "Set exactly one of DeviceName, DeviceIndex and FilePath.", nameof(options));
        }

        if (options.DeviceIndex < 0)
        {
            throw new ArgumentException("DeviceIndex must be 0 or more.", nameof(options));
        }

        if (options.FrameWidth <= 0 || options.FrameHeight <= 0 || options.FrameRate <= 0)
        {
            throw new ArgumentException("FrameWidth, FrameHeight and FrameRate must be more than 0 when set.",
                nameof(options));
        }

        if (options.DisconnectedAfter <= TimeSpan.Zero)
        {
            throw new ArgumentException("DisconnectedAfter must be more than zero.", nameof(options));
        }
    }

    private VideoCaptureSource OpenSource()
    {
        if (!string.IsNullOrWhiteSpace(_options.FilePath))
        {
            return VideoCaptureSource.OpenFile(_options.FilePath);
        }

        var index = _options.DeviceIndex ?? FindDevice(_options.DeviceName!, CameraDevices.List());
        return VideoCaptureSource.OpenCamera(index, _options);
    }

    internal static int FindDevice(string name, IReadOnlyList<CameraDevice> devices)
    {
        var wanted = name.Trim();
        return devices.FirstOrDefault(device => string.Equals(device.Name, wanted, StringComparison.OrdinalIgnoreCase))
                   ?.Index
               ?? throw new IOException(devices.Count == 0
                   ? $"No camera named '{wanted}': no camera was found."
                   : $"No camera named '{wanted}'. Found: {string.Join(", ", devices.Select(device => device.Name))}.");
    }

    private void Run()
    {
        var reason = CameraStopReason.Requested;
        Exception? failure = null;
        IFrameSource? source = null;
        try
        {
            source = _openSource();
            var frameRate = source.FrameRate;
            lock (_lock)
            {
                _frameRate = frameRate;
            }

            LogOpened(_logger, Name, frameRate);
            reason = Capture(source);
        }
        catch (Exception exception)
        {
            reason = CameraStopReason.Failed;
            failure = exception;
            LogFailed(_logger, exception, Name);
        }
        finally
        {
            source?.Dispose();
            Finish(reason, failure);
        }
    }

    private CameraStopReason Capture(IFrameSource source)
    {
        long number = 0;
        var lastFrameAt = _timeProvider.GetUtcNow();
        while (!_stopRequested)
        {
            var image = new Mat();
            bool read;
            try
            {
                read = source.Read(image) && !image.Empty();
            }
            catch
            {
                image.Dispose();
                throw;
            }

            var now = _timeProvider.GetUtcNow();
            if (!read)
            {
                image.Dispose();
                if (source.IsFile)
                {
                    return CameraStopReason.EndOfFile;
                }

                if (now - lastFrameAt >= _options.DisconnectedAfter)
                {
                    LogDisconnected(_logger, Name, _options.DisconnectedAfter);
                    return CameraStopReason.Disconnected;
                }

                Thread.Sleep(RetryDelay);
                continue;
            }

            lastFrameAt = now;
            using var frame = new CameraFrame(image, ++number, now);
            Deliver(frame);
        }

        return CameraStopReason.Requested;
    }

    private void Deliver(CameraFrame frame)
    {
        TaskCompletionSource? started = null;
        TaskCompletionSource<CameraFrame>[] requests;
        lock (_lock)
        {
            if (_frameSize is null)
            {
                _frameSize = frame.Image.Size();
                started = _started;
            }

            foreach (var recording in _recordings)
            {
                recording.Write(frame.Image);
            }

            requests = [.. _pictureRequests];
            _pictureRequests.Clear();
        }

        foreach (var request in requests)
        {
            var copy = frame.Clone();
            if (!request.TrySetResult(copy))
            {
                copy.Dispose();
            }
        }

        if (started is not null)
        {
            LogStarted(_logger, Name, frame.Width, frame.Height);
            started.TrySetResult();
        }

        Invoke(FrameCaptured, new CameraFrameEventArgs(frame), nameof(FrameCaptured));
    }

    private void Finish(CameraStopReason reason, Exception? failure)
    {
        TaskCompletionSource<CameraFrame>[] requests;
        CameraRecording[] recordings;
        TaskCompletionSource? started;
        TaskCompletionSource? finished;
        bool hadFrames;

        // Not running from here on, before anyone hears of the end: a caller whose StartAsync or TakePictureAsync fails,
        // or a Stopped handler, sees IsRunning false and can start the capture again. _finished stays until the end, so
        // StopAsync still waits for Stopped.
        lock (_lock)
        {
            requests = [.. _pictureRequests];
            _pictureRequests.Clear();
            recordings = [.. _recordings];
            started = _started;
            finished = _finished;
            hadFrames = _frameSize is not null;
            _thread = null;
            _started = null;
        }

        foreach (var recording in recordings)
        {
            EndRecording(recording);
        }

        foreach (var request in requests)
        {
            request.TrySetException(new InvalidOperationException(
                $"Camera capture {Name} stopped before the next frame ({reason})."));
        }

        if (!hadFrames)
        {
            started?.TrySetException(failure ?? new IOException(reason switch
            {
                CameraStopReason.EndOfFile => $"The video file has no frames: '{_options.FilePath}'.",
                CameraStopReason.Disconnected => $"Camera {Name} delivered no frame within {_options.DisconnectedAfter}.",
                _ => $"Camera capture {Name} stopped before the first frame.",
            }));
        }

        LogStopped(_logger, Name, reason);
        if (hadFrames)
        {
            Invoke(Stopped, new CameraStoppedEventArgs(reason, failure), nameof(Stopped));
        }

        lock (_lock)
        {
            // A Stopped handler may have started a new run, with its own completion.
            if (_finished == finished)
            {
                _finished = null;
                _finishingThread = null;
            }
        }

        finished?.TrySetResult();
    }

    private void Invoke<TEventArgs>(EventHandler<TEventArgs>? handler, TEventArgs args, string eventName)
    {
        if (handler is null)
        {
            return;
        }

        // Each handler runs even when an earlier one throws.
        foreach (var single in handler.GetInvocationList().Cast<EventHandler<TEventArgs>>())
        {
            try
            {
                single(this, args);
            }
            catch (Exception exception)
            {
                LogHandlerFailed(_logger, exception, Name, eventName);
                try
                {
                    HandlerFailed?.Invoke(this, new CameraHandlerFailedEventArgs(eventName, exception));
                }
                catch (Exception handlerFailedException)
                {
                    LogHandlerFailed(_logger, handlerFailedException, Name, nameof(HandlerFailed));
                }
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Debug, Message = "Camera capture {Name} opened; it reports {FrameRate} frames per second")]
    private static partial void LogOpened(ILogger logger, string name, double frameRate);

    [LoggerMessage(Level = LogLevel.Information, Message = "Camera capture {Name} started with {Width}x{Height} frames")]
    private static partial void LogStarted(ILogger logger, string name, int width, int height);

    [LoggerMessage(Level = LogLevel.Information, Message = "Camera capture {Name} stopped: {Reason}")]
    private static partial void LogStopped(ILogger logger, string name, CameraStopReason reason);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Camera capture {Name} received no frame for {Duration}; the camera counts as disconnected")]
    private static partial void LogDisconnected(ILogger logger, string name, TimeSpan duration);

    [LoggerMessage(Level = LogLevel.Error, Message = "Camera capture {Name} failed")]
    private static partial void LogFailed(ILogger logger, Exception exception, string name);

    [LoggerMessage(Level = LogLevel.Error, Message = "A handler of {EventName} of camera capture {Name} threw")]
    private static partial void LogHandlerFailed(ILogger logger, Exception exception, string name, string eventName);

    [LoggerMessage(Level = LogLevel.Information, Message = "Camera capture {Name} started recording to {Path} at {FrameRate} frames per second")]
    private static partial void LogRecordingStarted(ILogger logger, string name, string path, double frameRate);

    [LoggerMessage(Level = LogLevel.Information, Message = "Camera capture {Name} stopped recording to {Path} after {Frames} frames")]
    private static partial void LogRecordingStopped(ILogger logger, string name, string path, long frames);
}
