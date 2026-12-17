# Changelog

All notable changes to this package are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the package uses
[Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Changed

- Focus the README on setup and quick start; move detailed usage into a linked package guide.

## [1.0.0] - 2026-12-06

This package targets .NET 10 only. This package replaces the camera engine inside the `CameraControl` WinForms control
and the DirectShow device list of Novutils.Sys.Win 1.x. It has no UI, and it runs on Windows, Linux and macOS.

### Added

- `CameraDevices.List()`: index, name and device path of each camera. It replaces `SystemDeviceEnumerator` and
  `VideoInputDevice` on Windows, and reads `/sys/class/video4linux` on Linux.
- `CameraCapture` with `CameraCaptureOptions`:
  - opens a camera by name or index, or a video file;
  - `StartAsync` completes with the first frame;
  - `FrameCaptured`, `Stopped` and `HandlerFailed` events;
  - `TakePictureAsync`, `StartRecording`.
- `CameraFrame`: the picture as an OpenCvSharp `Mat`, with its number and time, `Clone`, `Encode` and `Save`.
- `CameraStopReason.Disconnected`, after `DisconnectedAfter` without frames, measured with the given `TimeProvider`.

### Changed

- Cameras are numbered as DirectShow lists them, and opened through DirectShow, so a name from the list opens that
  camera. Novutils 1.x listed cameras as `Camera 0`, `Camera 1`... without names.
- The capture runs on its own thread, apart from any UI thread. Handlers that throw are logged and reported through
  `HandlerFailed`.
- Errors are thrown or reported through `Stopped`, not shown as an image in a control.

### Removed

| Novutils 1.x | Use instead |
| --- | --- |
| `CameraControl` (WinForms) and its picture box, images and sizing | Not in this package: draw `CameraFrame.Image` in your UI |
| `TakePicture(filename, width, height, jpegQuality)`, `TakePictureToMemoryStream` | `TakePictureAsync`, then `Cv2.Resize` and `Cv2.ImWrite(path, image, new ImageEncodingParam(ImwriteFlags.JpegQuality, 95))` |
| `CalculateDimensionsBasedOnAspectRatio`, `GetCameraAspectRatio` | `FrameSize` |
| `UseVideoAcceleration` | Not offered |

### Migrating

| Novutils 1.x | Viga |
| --- | --- |
| `new SystemDeviceEnumerator().ListVideoInputDevice()` | `CameraDevices.List()` |
| `CameraControl.OpenCamera(index, width, height, fps)` | `new CameraCapture(new CameraCaptureOptions { DeviceIndex = index, FrameWidth = width, FrameHeight = height, FrameRate = fps }, ...)` and `StartAsync` |
| `CloseCamera()` | `StopAsync()` or `DisposeAsync()` |
| `StartRecording(filename, fourCC)`, `StopRecording()` | `StartRecording(path, codec)` and disposing the `CameraRecording` it returns |
| `CameraClosed` with `WasDisconnected` | `Stopped` with `Reason == CameraStopReason.Disconnected` |
| `CameraOpened` | `StartAsync` completing |
| `IsCameraRunning`, `IsCameraRecording` | `IsRunning`, `CameraRecording.IsClosed` |
