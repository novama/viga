using Microsoft.Extensions.Logging.Abstractions;

namespace Viga.Camera.Tests;

// Uses the cameras of the machine: they light up, and another program may hold them, so these run only when
// VIGA_CAMERA_TESTS is 1.
public sealed class RealCameraTests
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private static void SkipUnlessAllowed() =>
        Assert.SkipUnless(Environment.GetEnvironmentVariable("VIGA_CAMERA_TESTS") == "1",
            "Set VIGA_CAMERA_TESTS=1 to use the cameras of this machine.");

    [Fact]
    public async Task EachListedCamera_OpensByName_AndTakesAPicture()
    {
        SkipUnlessAllowed();
        var devices = CameraDevices.List().Where(device => device.Path is not null).ToList();
        Assert.SkipWhen(devices.Count == 0, "No physical camera is listed.");

        foreach (var device in devices)
        {
            await using var camera = new CameraCapture(new CameraCaptureOptions { DeviceName = device.Name },
                TimeProvider.System, NullLogger<CameraCapture>.Instance);
            await camera.StartAsync(Token).WaitAsync(Patience, Token);
            using var picture = await camera.TakePictureAsync(Token).WaitAsync(Patience, Token);

            picture.Width.ShouldBeGreaterThan(0, device.Name);
            camera.FrameSize.ShouldNotBeNull(device.Name);
        }
    }

    [Fact]
    public async Task TheFirstCamera_OpensByIndex()
    {
        SkipUnlessAllowed();

        await using var camera = new CameraCapture(new CameraCaptureOptions { DeviceIndex = 0, FrameWidth = 640 },
            TimeProvider.System, NullLogger<CameraCapture>.Instance);
        await camera.StartAsync(Token).WaitAsync(Patience, Token);

        camera.FrameSize.ShouldNotBeNull().Width.ShouldBe(640);
    }

    [Fact]
    public async Task AnUnknownName_ListsTheCamerasFound()
    {
        SkipUnlessAllowed();
        var devices = CameraDevices.List();
        Assert.SkipWhen(devices.Count == 0, "No camera is listed.");

        await using var camera = new CameraCapture(new CameraCaptureOptions { DeviceName = "No such camera" },
            TimeProvider.System, NullLogger<CameraCapture>.Instance);

        var exception = await Should.ThrowAsync<IOException>(() => camera.StartAsync(Token).WaitAsync(Patience, Token));
        exception.Message.ShouldContain(devices[0].Name);
    }
}
