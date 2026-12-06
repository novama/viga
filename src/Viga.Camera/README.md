# Viga.Camera

[![NuGet](https://img.shields.io/nuget/v/Viga.Camera?logo=nuget&label=NuGet)](https://www.nuget.org/packages/Viga.Camera)
![.NET 10](https://img.shields.io/badge/.NET-10-512BD4?logo=dotnet)
![OpenCvSharp 4.14](https://img.shields.io/badge/OpenCvSharp-4.14-5C3EE8?logo=opencv)
![Platforms Windows | Linux | macOS](https://img.shields.io/badge/Platforms-Windows%20%7C%20Linux%20%7C%20macOS-0078D4)

Camera capture without UI on Windows, Linux and macOS, built on [OpenCvSharp](https://github.com/shimat/opencvsharp):
list the cameras, receive every frame, take pictures, record video, and notice when a camera goes away. A video file
can stand in for a camera, to replay a recording or to test without hardware.

## Install

```shell
dotnet add package Viga.Camera
```

The package references only the OpenCvSharp wrapper. Add the native runtime for each operating system the application
runs on, at the same version as the `OpenCvSharp4` package:

| System | Runtime package | Also needed on the machine |
| --- | --- | --- |
| Windows x64 | `OpenCvSharp4.runtime.win` | On Windows Server, the Media Foundation feature |
| Linux x64 | `OpenCvSharp4.official.runtime.linux-x64` | GTK 3 (`apt install libgtk-3-0`), even without a UI |
| macOS Intel | `OpenCvSharp4.runtime.osx.x64` | libavif (`libavif.16.dylib`); see below |
| macOS Apple silicon | `OpenCvSharp4.runtime.osx.arm64` | |

- The `.slim` runtimes leave out video input and output, so they cannot capture.
- The macOS Intel runtime, up to 4.14.0.20261127 at least, loads `/usr/local/opt/libavif/lib/libavif.16.dylib`, the
  Homebrew path; without it the first OpenCV call throws `TypeInitializationException`. Homebrew stopped supporting
  Intel Macs in September 2026, and on macOS 15 its `brew install libavif` failed building a dependency. MacPorts
  (`sudo port install libavif`) installs the library in `/opt/local/lib`, where the runtime does not look: start the
  application with `DYLD_FALLBACK_LIBRARY_PATH=/opt/local/lib:/usr/local/lib:/usr/lib`.
- The Apple silicon runtime was not tried with this package.

## Cameras

```csharp
using Viga.Camera;

foreach (var device in CameraDevices.List())
{
    Console.WriteLine($"{device.Index}: {device.Name}");   // 1: HD Pro Webcam C920
}
```

| System | What `List()` returns | How a camera is opened |
| --- | --- | --- |
| Windows | The DirectShow video inputs, virtual cameras included | DirectShow, by its place in the list |
| Linux | The capture devices of `/sys/class/video4linux`; the metadata node a USB camera adds is left out | video4linux, `/dev/videoN` by `N` |
| macOS | Nothing: camera names need native AVFoundation code | AVFoundation, by index (0 for the first) |

The numbering can change when cameras are plugged in or out. `DeviceName` finds the camera again on each start.

## Capture

```csharp
await using var camera = new CameraCapture(
    new CameraCaptureOptions { DeviceName = "HD Pro Webcam C920", FrameWidth = 1280, FrameHeight = 720 },
    TimeProvider.System, logger);

camera.FrameCaptured += (_, e) => detector.Inspect(e.Frame.Image);   // OpenCvSharp Mat, BGR
camera.Stopped += (_, e) => logger.LogWarning("Camera stopped: {Reason}", e.Reason);

await camera.StartAsync(cancellationToken);          // completes with the first frame

using (var picture = await camera.TakePictureAsync(cancellationToken))
{
    picture.Save("door.jpg");                        // or picture.Encode(".png")
}

using (var recording = camera.StartRecording("door.avi"))   // Motion JPEG; dispose to stop
{
    await Task.Delay(TimeSpan.FromSeconds(10), cancellationToken);
}
```

Choose the source with exactly one of `DeviceName`, `DeviceIndex` and `FilePath`. `CameraCaptureOptions` binds from
configuration.

- `StartAsync` throws `IOException` when the camera is missing, in use or not allowed, or when no frame arrives within
  `DisconnectedAfter`.
- Frames are read on a thread of the capture. `FrameCaptured` runs there for each frame, so a slow handler lowers the
  frame rate. The frame is released when the handlers return: call `e.Frame.Clone()` to keep it.
- A handler that throws is logged and reported through `HandlerFailed`; the capture goes on.
- When no frame arrives for `DisconnectedAfter` (5 seconds by default), the capture stops with
  `CameraStopReason.Disconnected`. A file stops with `EndOfFile` and a failed read with `Failed`. `Stopped` runs once,
  and the capture can then be started again.
- The camera picks the size and rate nearest to `FrameWidth`, `FrameHeight` and `FrameRate`; `FrameSize` tells what it
  chose.
- A recording uses the frame rate the camera reports, or 30 when it reports none, and stops when the capture stops.
  `StartRecording(path, FourCC.FromString("mp4v"))` writes other formats that the runtime supports.
- A file is read as fast as the handlers take its frames, not at its frame rate.
- OpenCV writes its own warnings to the standard error output. The package leaves OpenCV's log level alone,
  because it is global to the process: `Cv2.SetLogLevel` changes it.
