# Viga.Camera

[![NuGet](https://img.shields.io/nuget/v/Viga.Camera?logo=nuget&label=NuGet)](https://www.nuget.org/packages/Viga.Camera)
![.NET 10](https://img.shields.io/badge/.NET-10-512BD4?logo=dotnet)
![OpenCvSharp 4.14](https://img.shields.io/badge/OpenCvSharp-4.14-5C3EE8?logo=opencv)
![Platforms Windows | Linux | macOS](https://img.shields.io/badge/Platforms-Windows%20%7C%20Linux%20%7C%20macOS-0078D4)

Camera discovery, frame capture, pictures and video recording without UI, built on OpenCvSharp.

## Requirements

.NET 10.

## Installation

```shell
dotnet add package Viga.Camera
```

A matching OpenCvSharp native runtime is also required for the application's operating system.
See [native runtime setup](https://github.com/novama/viga/blob/main/docs/packages/camera.md#native-runtimes)
before running the example. The package includes only the managed wrapper; `.slim` runtimes cannot capture video.

## Quick start

List cameras from a .NET console application after installing its native runtime:

```csharp
using Viga.Camera;

foreach (var device in CameraDevices.List())
{
    Console.WriteLine($"{device.Index}: {device.Name}");
}
```

## Platform and capture limits

- Windows uses DirectShow; Windows Server needs Media Foundation. Linux x64 needs GTK 3.
  The macOS Intel runtime needs libavif and a loader-path adjustment; see native runtime setup.
- macOS has no device-name enumeration: `List()` returns no devices. Open cameras by index instead.
- Device numbering can change after reconnecting. The operating system must permit camera access.
- Frame handlers run on the capture thread. A slow handler lowers the frame rate; clone a frame
  before keeping it beyond the callback. Dispose pictures and recordings when finished.
- OpenCV writes its own warnings to standard error and has a process-wide log level.

The guide covers source selection, disconnect handling, recording and file playback.

## Documentation

- [Usage guide](https://github.com/novama/viga/blob/main/docs/packages/camera.md)
- [Changes and migration](https://github.com/novama/viga/blob/main/src/Viga.Camera/CHANGELOG.md)

## Support and license

Report bugs or ask questions through [GitHub issues](https://github.com/novama/viga/issues).
For security reports, follow the [security policy](https://github.com/novama/viga/blob/main/SECURITY.md).
Licensed under [MIT](https://github.com/novama/viga/blob/main/LICENSE).
