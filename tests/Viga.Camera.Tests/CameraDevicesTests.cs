namespace Viga.Camera.Tests;

public sealed class CameraDevicesTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"viga-v4l-{Guid.NewGuid():N}");

    public CameraDevicesTests() => Directory.CreateDirectory(_root);

    public void Dispose() => Directory.Delete(_root, recursive: true);

    private void Node(string node, string? name, string? index)
    {
        var directory = Directory.CreateDirectory(Path.Combine(_root, node)).FullName;
        if (name is not null)
        {
            File.WriteAllText(Path.Combine(directory, "name"), name + "\n");
        }

        if (index is not null)
        {
            File.WriteAllText(Path.Combine(directory, "index"), index + "\n");
        }
    }

    [Fact]
    public void ListVideoForLinux_ListsTheCaptureNodeOfEachCamera()
    {
        Node("video0", "HD Pro Webcam C920", "0");
        Node("video1", "HD Pro Webcam C920", "1");
        Node("video2", "Integrated Camera: Integrated C", "0");
        Node("video3", "Integrated Camera: Integrated C", "1");

        CameraDevices.ListVideoForLinux(_root).ShouldBe([
            new CameraDevice(0, "HD Pro Webcam C920", "/dev/video0"),
            new CameraDevice(2, "Integrated Camera: Integrated C", "/dev/video2"),
        ]);
    }

    [Fact]
    public void ListVideoForLinux_SortsByNumber()
    {
        Node("video10", "Ten", "0");
        Node("video2", "Two", "0");

        CameraDevices.ListVideoForLinux(_root).Select(device => device.Index).ShouldBe([2, 10]);
    }

    [Fact]
    public void ListVideoForLinux_KeepsANodeWithoutIndexOrName()
    {
        Node("video4", name: null, index: null);

        CameraDevices.ListVideoForLinux(_root).ShouldBe([new CameraDevice(4, "video4", "/dev/video4")]);
    }

    [Theory]
    [InlineData("video")]
    [InlineData("videoX")]
    [InlineData("video-1")]
    [InlineData("vbi0")]
    public void ListVideoForLinux_SkipsOtherEntries(string node)
    {
        Node(node, "Other", "0");

        CameraDevices.ListVideoForLinux(_root).ShouldBeEmpty();
    }

    [Fact]
    public void ListVideoForLinux_IsEmptyWithoutTheDirectory()
    {
        CameraDevices.ListVideoForLinux(Path.Combine(_root, "missing")).ShouldBeEmpty();
    }

    [Fact]
    public void List_NumbersTheCamerasByTheirPlaceOnWindows()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Reads DirectShow.");

        var devices = CameraDevices.List();

        devices.Select(device => device.Index).ShouldBe(Enumerable.Range(0, devices.Count));
        devices.ShouldAllBe(device => !string.IsNullOrWhiteSpace(device.Name));
    }

    [Fact]
    public void List_IsEmptyOnMacOS()
    {
        Assert.SkipUnless(OperatingSystem.IsMacOS(), "Only macOS has no camera names.");

        CameraDevices.List().ShouldBeEmpty();
    }
}
