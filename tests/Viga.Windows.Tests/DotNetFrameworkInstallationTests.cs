using Microsoft.Win32;

namespace Viga.Windows.Tests;

public class DotNetFrameworkInstallationTests
{
    private const string Key = @"SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full";

    // The minimum Release value of each version, from the .NET Framework documentation.
    [Theory]
    [InlineData(378389, "4.5")]
    [InlineData(378675, "4.5.1")]
    [InlineData(379893, "4.5.2")]
    [InlineData(393295, "4.6")]
    [InlineData(394254, "4.6.1")]
    [InlineData(394802, "4.6.2")]
    [InlineData(460798, "4.7")]
    [InlineData(461308, "4.7.1")]
    [InlineData(461808, "4.7.2")]
    [InlineData(528040, "4.8")]
    [InlineData(533320, "4.8.1")]
    public void FromRelease_MapsEachMinimumToItsVersion(int release, string version)
    {
        DotNetFrameworkInstallation.FromRelease(release).ShouldBe(new DotNetFrameworkInstallation(
            Version.Parse(version), release));
    }

    [Theory]
    [InlineData(378674, "4.5")]
    [InlineData(379892, "4.5.1")]
    [InlineData(393294, "4.5.2")]
    [InlineData(394253, "4.6")]
    [InlineData(394801, "4.6.1")]
    [InlineData(460797, "4.6.2")]
    [InlineData(461307, "4.7")]
    [InlineData(461807, "4.7.1")]
    [InlineData(528039, "4.7.2")]
    [InlineData(533319, "4.8")]
    public void FromRelease_MapsJustBelowAMinimumToThePreviousVersion(int release, string version)
    {
        DotNetFrameworkInstallation.FromRelease(release)!.Version.ShouldBe(Version.Parse(version));
    }

    [Theory]
    [InlineData(528049)]
    [InlineData(528372)]
    [InlineData(528449)]
    public void FromRelease_MapsTheReleasesOfEachWindowsToTheirVersion(int release)
    {
        DotNetFrameworkInstallation.FromRelease(release)!.Version.ShouldBe(new Version(4, 8));
    }

    [Fact]
    public void FromRelease_MapsANewerReleaseTo481()
    {
        DotNetFrameworkInstallation.FromRelease(600000).ShouldBe(
            new DotNetFrameworkInstallation(new Version(4, 8, 1), 600000));
    }

    [Theory]
    [InlineData(378388)]
    [InlineData(0)]
    [InlineData(-1)]
    public void FromRelease_ReturnsNullBelow45(int release)
    {
        DotNetFrameworkInstallation.FromRelease(release).ShouldBeNull();
    }

    [Fact]
    public void Read_ReadsTheReleaseFromThe32BitView()
    {
        var registry = new FakeRegistryReader()
            .Set(Key, "Release", RegistryView.Registry32, 533325)
            .Set(Key, "Release", RegistryView.Registry64, 378389);

        DotNetFrameworkInstallation.Read(registry).ShouldBe(
            new DotNetFrameworkInstallation(new Version(4, 8, 1), 533325));
    }

    [Fact]
    public void Read_ReturnsNullWhenNotInstalled()
    {
        DotNetFrameworkInstallation.Read(new FakeRegistryReader()).ShouldBeNull();
    }

    [Fact]
    public void Read_ReturnsNullWhenTheReleaseIsNotADword()
    {
        var registry = new FakeRegistryReader().Set(Key, "Release", RegistryView.Registry32, "533325");

        DotNetFrameworkInstallation.Read(registry).ShouldBeNull();
    }

    [Fact]
    public void ToString_ShowsTheVersionAndRelease()
    {
        new DotNetFrameworkInstallation(new Version(4, 8, 1), 533325).ToString().ShouldBe("4.8.1 (release 533325)");
    }
}
