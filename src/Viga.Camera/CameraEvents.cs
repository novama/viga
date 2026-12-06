namespace Viga.Camera;

/// <summary>
///     Why a <see cref="CameraCapture" /> stopped.
/// </summary>
public enum CameraStopReason
{
    /// <summary><see cref="CameraCapture.StopAsync" /> or <c>DisposeAsync</c> stopped it.</summary>
    Requested,

    /// <summary>
    ///     The camera delivered no frame for <see cref="CameraCaptureOptions.DisconnectedAfter" />: it was unplugged,
    ///     another program took it, or it failed.
    /// </summary>
    Disconnected,

    /// <summary>The video file has no more frames.</summary>
    EndOfFile,

    /// <summary>Reading a frame threw an exception; <see cref="CameraStoppedEventArgs.Exception" /> has it.</summary>
    Failed,
}

/// <summary>
///     The data of <see cref="CameraCapture.FrameCaptured" />.
/// </summary>
/// <param name="frame">The frame.</param>
public sealed class CameraFrameEventArgs(CameraFrame frame) : EventArgs
{
    /// <summary>
    ///     Gets the frame. It is released when the handlers return: call <see cref="CameraFrame.Clone" /> to keep it.
    /// </summary>
    public CameraFrame Frame { get; } = frame;
}

/// <summary>
///     The data of <see cref="CameraCapture.Stopped" />.
/// </summary>
/// <param name="reason">Why the capture stopped.</param>
/// <param name="exception">The exception that stopped it, for <see cref="CameraStopReason.Failed" />.</param>
public sealed class CameraStoppedEventArgs(CameraStopReason reason, Exception? exception) : EventArgs
{
    /// <summary>Gets why the capture stopped.</summary>
    public CameraStopReason Reason { get; } = reason;

    /// <summary>Gets the exception that stopped it; null unless <see cref="Reason" /> is <see cref="CameraStopReason.Failed" />.</summary>
    public Exception? Exception { get; } = exception;
}

/// <summary>
///     The data of <see cref="CameraCapture.HandlerFailed" />.
/// </summary>
/// <param name="eventName">The event whose handler threw, such as <c>FrameCaptured</c>.</param>
/// <param name="exception">The exception the handler threw.</param>
public sealed class CameraHandlerFailedEventArgs(string eventName, Exception exception) : EventArgs
{
    /// <summary>Gets the event whose handler threw.</summary>
    public string EventName { get; } = eventName;

    /// <summary>Gets the exception the handler threw.</summary>
    public Exception Exception { get; } = exception;
}
