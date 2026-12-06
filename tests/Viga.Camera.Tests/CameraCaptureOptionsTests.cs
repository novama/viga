using Microsoft.Extensions.Logging.Abstractions;

namespace Viga.Camera.Tests;

public sealed class CameraCaptureOptionsTests
{
    private static CameraCapture Create(CameraCaptureOptions options) =>
        new(options, TimeProvider.System, NullLogger<CameraCapture>.Instance);

    [Fact]
    public void TheConstructor_RequiresASource()
    {
        Should.Throw<ArgumentException>(() => Create(new CameraCaptureOptions())).ParamName.ShouldBe("options");
        Should.Throw<ArgumentException>(() => Create(new CameraCaptureOptions { DeviceName = "  ", FilePath = "" }));
    }

    [Theory]
    [InlineData("C920", 0, null)]
    [InlineData("C920", null, "video.avi")]
    [InlineData(null, 0, "video.avi")]
    public void TheConstructor_RejectsMoreThanOneSource(string? name, int? index, string? file)
    {
        Should.Throw<ArgumentException>(() =>
            Create(new CameraCaptureOptions { DeviceName = name, DeviceIndex = index, FilePath = file }));
    }

    [Fact]
    public void TheConstructor_RejectsANegativeIndex()
    {
        Should.Throw<ArgumentException>(() => Create(new CameraCaptureOptions { DeviceIndex = -1 }))
            .Message.ShouldContain("DeviceIndex");
    }

    [Theory]
    [InlineData(0, null, null)]
    [InlineData(null, -1, null)]
    [InlineData(null, null, 0.0)]
    public void TheConstructor_RejectsSizesAndRatesOfZeroOrLess(int? width, int? height, double? rate)
    {
        Should.Throw<ArgumentException>(() => Create(new CameraCaptureOptions
        {
            DeviceIndex = 0,
            FrameWidth = width,
            FrameHeight = height,
            FrameRate = rate,
        }));
    }

    [Fact]
    public void TheConstructor_AcceptsPositiveSizesAndRates()
    {
        Should.NotThrow(() => Create(new CameraCaptureOptions
        {
            DeviceIndex = 0,
            FrameWidth = 1,
            FrameHeight = 1,
            FrameRate = 0.5,
            DisconnectedAfter = TimeSpan.FromTicks(1),
        }));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void TheConstructor_RejectsADisconnectedAfterOfZeroOrLess(int seconds)
    {
        Should.Throw<ArgumentException>(() => Create(new CameraCaptureOptions
        {
            DeviceIndex = 0,
            DisconnectedAfter = TimeSpan.FromSeconds(seconds),
        })).Message.ShouldContain("DisconnectedAfter");
    }

    [Fact]
    public void TheConstructor_RejectsNullArguments()
    {
        var options = new CameraCaptureOptions { DeviceIndex = 0 };
        Should.Throw<ArgumentNullException>(() =>
            new CameraCapture(null!, TimeProvider.System, NullLogger<CameraCapture>.Instance));
        Should.Throw<ArgumentNullException>(() =>
            new CameraCapture(options, null!, NullLogger<CameraCapture>.Instance));
        Should.Throw<ArgumentNullException>(() => new CameraCapture(options, TimeProvider.System, null!));
    }

    [Fact]
    public async Task TheOptions_AreCopied()
    {
        var options = new CameraCaptureOptions { DeviceName = "C920" };
        await using var camera = Create(options);

        options.DeviceName = "Other";

        camera.Name.ShouldBe("C920");
    }

    [Theory]
    [InlineData("HD Pro Webcam C920", 2)]
    [InlineData("hd pro webcam c920", 2)]
    [InlineData("  HD Pro Webcam C920 ", 2)]
    [InlineData("HP Wide Vision HD Camera", 0)]
    public void FindDevice_MatchesTheNameIgnoringCaseAndSpaces(string name, int index)
    {
        CameraDevice[] devices =
        [
            new(0, "HP Wide Vision HD Camera", @"\\?\usb#vid_0408"),
            new(1, "OBS Virtual Camera", null),
            new(2, "HD Pro Webcam C920", @"\\?\usb#vid_046d"),
        ];

        CameraCapture.FindDevice(name, devices).ShouldBe(index);
    }

    [Fact]
    public void FindDevice_NamesTheCamerasFound_WhenNoneMatches()
    {
        CameraDevice[] devices = [new(0, "HP Wide Vision HD Camera", null), new(1, "HD Pro Webcam C920", null)];

        Should.Throw<IOException>(() => CameraCapture.FindDevice("HD Pro Webcam", devices)).Message
            .ShouldBe("No camera named 'HD Pro Webcam'. Found: HP Wide Vision HD Camera, HD Pro Webcam C920.");
    }

    [Fact]
    public void FindDevice_SaysWhenThereIsNoCamera()
    {
        Should.Throw<IOException>(() => CameraCapture.FindDevice("C920", [])).Message
            .ShouldBe("No camera named 'C920': no camera was found.");
    }

    [Fact]
    public void Defaults_GiveACameraFiveSecondsBeforeItCountsAsDisconnected()
    {
        new CameraCaptureOptions().DisconnectedAfter.ShouldBe(TimeSpan.FromSeconds(5));
    }
}
