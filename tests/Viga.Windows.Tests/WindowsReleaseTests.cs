using Microsoft.Win32;

namespace Viga.Windows.Tests;

public class WindowsReleaseTests
{
    private const string Key = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion";

    private static FakeRegistryReader Registry(string? productName, string? build, object? ubr = null,
        string? displayVersion = null, string? releaseId = null, string? editionId = null) =>
        new FakeRegistryReader()
            .Set(Key, "ProductName", RegistryView.Registry64, productName)
            .Set(Key, "CurrentBuildNumber", RegistryView.Registry64, build)
            .Set(Key, "UBR", RegistryView.Registry64, ubr)
            .Set(Key, "DisplayVersion", RegistryView.Registry64, displayVersion)
            .Set(Key, "ReleaseId", RegistryView.Registry64, releaseId)
            .Set(Key, "EditionID", RegistryView.Registry64, editionId);

    [Fact]
    public void Read_NamesBuild22000AndLaterWindows11()
    {
        var release = WindowsRelease.Read(
            Registry("Windows 10 Pro", "26100", 2605, displayVersion: "24H2", editionId: "Professional"), 0);

        release.ShouldBe(new WindowsRelease("Windows 11 Pro", "24H2", "Professional", 26100, 2605));
        release.ToString().ShouldBe("Windows 11 Pro 24H2 (build 26100.2605)");
    }

    [Fact]
    public void Read_RenamesFromTheFirstWindows11Build()
    {
        WindowsRelease.Read(Registry("Windows 10 Enterprise", "22000"), 0).ProductName
            .ShouldBe("Windows 11 Enterprise");
        WindowsRelease.Read(Registry("Windows 10 Enterprise", "21999"), 0).ProductName
            .ShouldBe("Windows 10 Enterprise");
    }

    [Theory]
    [InlineData("Windows Server 2022 Datacenter")]
    [InlineData("Windows 11 Pro")]
    [InlineData("windows 10 pro")]
    public void Read_KeepsOtherProductNames(string productName)
    {
        WindowsRelease.Read(Registry(productName, "26100"), 0).ProductName.ShouldBe(productName);
    }

    [Fact]
    public void Read_TakesTheReleaseIdWhenThereIsNoDisplayVersion()
    {
        var release = WindowsRelease.Read(Registry("Windows 10 Pro", "18363", 1556, releaseId: "1909"), 0);

        release.DisplayVersion.ShouldBe("1909");
        release.ToString().ShouldBe("Windows 10 Pro 1909 (build 18363.1556)");
    }

    [Fact]
    public void Read_PrefersTheDisplayVersion()
    {
        WindowsRelease.Read(Registry("Windows 10 Pro", "19045", displayVersion: "22H2", releaseId: "2009"), 0)
            .DisplayVersion.ShouldBe("22H2");
    }

    [Fact]
    public void Read_FallsBackWhenValuesAreMissing()
    {
        var release = WindowsRelease.Read(new FakeRegistryReader(), 17763);

        release.ShouldBe(new WindowsRelease("Windows", null, null, 17763, 0));
        release.ToString().ShouldBe("Windows (build 17763.0)");
    }

    [Theory]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("-1")]
    [InlineData("26100.1")]
    public void Read_UsesTheFallbackBuildWhenTheRegistryOneIsNotANumber(string build)
    {
        WindowsRelease.Read(Registry("Windows 10 Pro", build), 26100).Build.ShouldBe(26100);
    }

    [Fact]
    public void Read_UsesTheFallbackBuildToNameWindows11()
    {
        WindowsRelease.Read(Registry("Windows 10 Pro", null), 22631).ProductName.ShouldBe("Windows 11 Pro");
    }

    [Fact]
    public void Read_IgnoresAnUpdateRevisionThatIsNotADword()
    {
        WindowsRelease.Read(Registry("Windows 10 Pro", "26100", "2605"), 0).Revision.ShouldBe(0);
    }

    [Fact]
    public void Read_TrimsTextAndTreatsBlankAsMissing()
    {
        var release = WindowsRelease.Read(
            Registry("  Windows 10 Home ", " 19045 ", displayVersion: "  ", releaseId: " 2009 ", editionId: ""), 0);

        release.ShouldBe(new WindowsRelease("Windows 10 Home", "2009", null, 19045, 0));
    }

    [Fact]
    public void Read_ReadsThe64BitView()
    {
        var registry = new FakeRegistryReader()
            .Set(Key, "ProductName", RegistryView.Registry32, "Windows 10 Pro")
            .Set(Key, "CurrentBuildNumber", RegistryView.Registry32, "26100");

        WindowsRelease.Read(registry, 1).ShouldBe(new WindowsRelease("Windows", null, null, 1, 0));
    }
}
