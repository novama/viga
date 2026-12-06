using System.Security.Principal;
using Viga.Windows.Accounts;
using Viga.Windows.Hardware;

namespace Viga.Windows.Tests;

// Reads the real machine; what it finds depends on the machine, so these check shape and consistency only.
public class ThisMachineTests
{
    private const string WindowsOnly = "Reads WMI, the registry and the Windows account.";

    [Fact]
    public void HardwareFingerprint_IsTheSameEachTime()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), WindowsOnly);

        var first = HardwareFingerprint.Compute("Viga.Windows.Tests", HardwareComponents.All);
        var second = HardwareFingerprint.Compute("Viga.Windows.Tests", HardwareComponents.All);

        first.ShouldMatch("^[0-9A-F]{64}$");
        second.ShouldBe(first);
    }

    [Fact]
    public void HardwareFingerprint_ReadsEveryComponent()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), WindowsOnly);

        HardwareFingerprint.ReadIdentifiers().Keys.ShouldBe([
            HardwareComponents.Processor, HardwareComponents.Bios, HardwareComponents.BaseBoard,
            HardwareComponents.SystemUuid, HardwareComponents.Disks, HardwareComponents.VideoControllers,
            HardwareComponents.NetworkAdapters,
        ]);
    }

    [Fact]
    public void HardwareInfo_FindsProcessorsAndMemory()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), WindowsOnly);

        var hardware = HardwareInfo.Read();

        hardware.Processors.ShouldNotBeEmpty();
        hardware.TotalPhysicalMemoryBytes.ShouldNotBeNull().ShouldBeGreaterThan(0);
    }

    [Fact]
    public void WindowsRelease_MatchesTheRunningBuild()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), WindowsOnly);

        var release = WindowsRelease.ReadCurrent();

        release.Build.ShouldBe(Environment.OSVersion.Version.Build);
        release.ProductName.ShouldStartWith("Windows");
    }

    [Fact]
    public void DotNetFrameworkInstallation_IsAtLeast45WhenInstalled()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), WindowsOnly);

        // Every supported Windows ships .NET Framework 4.8 or later, but a stripped image may not have it.
        if (DotNetFrameworkInstallation.ReadInstalled() is { } installation)
        {
            installation.Version.ShouldBeGreaterThanOrEqualTo(new Version(4, 5));
        }
    }

    [Fact]
    public void WindowsUsers_ReadsTheProcessAccount()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), WindowsOnly);
        using var identity = WindowsIdentity.GetCurrent();

        var user = WindowsUsers.ReadCurrent();

        user.Sid.ShouldBe(identity.User!.Value);
        $@"{user.Domain}\{user.UserName}".ShouldBe(identity.Name, StringCompareShould.IgnoreCase);
    }

    [Fact]
    public void WindowsUsers_FindsALocalAccountInTheMachineDirectory()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), WindowsOnly);
        var user = WindowsUsers.ReadCurrent();
        // S-1-5-21-…: an account of the machine, not LocalSystem or another service account.
        Assert.SkipUnless(user.IsLocalAccount && user.Sid.StartsWith("S-1-5-21-", StringComparison.Ordinal),
            "Only a user account of the machine is in the machine directory; a domain one needs a domain controller.");

        var directoryUser = WindowsUsers.ReadCurrentFromDirectory();

        // A local account has no first name, last name or email address.
        directoryUser.GivenName.ShouldBeNull();
        directoryUser.EmailAddress.ShouldBeNull();
    }

    [Fact]
    public void WindowsUsers_ReadsTheGroupsOfTheProcessAccount()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), WindowsOnly);

        var groups = WindowsUsers.ReadCurrentGroups();

        // Group names are translated on non-English Windows, so no name is checked.
        groups.ShouldNotBeEmpty();
        groups.ShouldBe(groups.Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.OrdinalIgnoreCase));
    }
}
