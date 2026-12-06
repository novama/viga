using System.ComponentModel;
using System.Diagnostics;
using Viga.Diagnostics;

namespace Viga.Tests.Diagnostics;

public class ProcessExtensionsTests
{
    [Fact]
    public async Task RunAsync_CapturesOutputAndExitCode()
    {
        var result = await Process.RunAsync("dotnet", ["--version"], TestContext.Current.CancellationToken);

        result.Succeeded.ShouldBeTrue();
        result.ExitCode.ShouldBe(0);
        result.StandardOutput.Trim().ShouldStartWith(Environment.Version.Major.ToString(System.Globalization.CultureInfo.InvariantCulture));
    }

    [Fact]
    public async Task RunAsync_ReportsFailures()
    {
        var result = await Process.RunAsync("dotnet", ["no-such-command-viga"], TestContext.Current.CancellationToken);

        result.Succeeded.ShouldBeFalse();
        result.ExitCode.ShouldNotBe(0);
    }

    [Fact]
    public async Task RunAsync_PassesEachArgumentAsIs()
    {
        if (OperatingSystem.IsWindows())
        {
            // cmd echoes the argument exactly as it appears on its command line: quoted once, as one argument.
            var echoed = await Process.RunAsync("cmd.exe", ["/d", "/c", "echo", "two words (x)"],
                TestContext.Current.CancellationToken);
            echoed.StandardOutput.Trim().ShouldBe("\"two words (x)\"");
            return;
        }

        const string tricky = "two words \"quoted\" & more; $(echo no)";
        var result = await Process.RunAsync("/bin/sh", ["-c", "printf '%s' \"$1\"", "sh", tricky],
            TestContext.Current.CancellationToken);

        result.Succeeded.ShouldBeTrue();
        result.StandardOutput.ShouldBe(tricky);
    }

    [Theory]
    [InlineData("cmd.exe", "x\" & echo INJECTED & rem \"")]
    [InlineData("CMD", "50% off")]
    [InlineData(@"C:\tools\build.bat", "a|b")]
    [InlineData("deploy.CMD", "line\nbreak")]
    public async Task RunAsync_RejectsArgumentsThatCmdWouldInterpret(string fileName, string argument)
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "cmd.exe and batch files exist only on Windows.");

        // Rejected before anything starts, so the batch file does not need to exist.
        var exception = await Should.ThrowAsync<ArgumentException>(() => Process.RunAsync(fileName, ["ok", argument]));
        exception.Message.ShouldContain("Argument 1");
    }

    [Fact]
    public async Task RunAsync_ThrowsWhenTheProgramDoesNotExist()
    {
        await Should.ThrowAsync<Win32Exception>(() => Process.RunAsync("no-such-program-viga", []));
    }

    [Fact]
    public async Task RunAsync_CancellationKillsTheProcess()
    {
        var startInfo = OperatingSystem.IsWindows()
            ? new ProcessStartInfo("ping", ["-n", "30", "127.0.0.1"])
            : new ProcessStartInfo("sleep", ["30"]);
        using var cancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(500));
        var watch = Stopwatch.StartNew();

        await Should.ThrowAsync<OperationCanceledException>(() => Process.RunAsync(startInfo, cancellation.Token));

        watch.Elapsed.ShouldBeLessThan(TimeSpan.FromSeconds(15));
    }

    [Fact]
    public void RunAsync_ValidatesArguments()
    {
        Should.Throw<ArgumentException>(() => Process.RunAsync("", []));
        Should.Throw<ArgumentNullException>(() => Process.RunAsync("dotnet", null!));
    }

    [Fact]
    public void RunningProcessQueries()
    {
        using var current = Process.GetCurrentProcess();

        Process.CountRunning(current.ProcessName).ShouldBeGreaterThanOrEqualTo(1);
        Process.IsRunning(current.ProcessName).ShouldBeTrue();
        Process.IsRunning("no-such-process-viga").ShouldBeFalse();
        Should.NotThrow(() => Process.IsAnotherInstanceRunning());
        Should.Throw<ArgumentException>(() => Process.CountRunning(""));
    }

    [Theory]
    [InlineData("cmd.exe.")]
    [InlineData("cmd.exe..")]
    [InlineData(@"C:\Windows\System32\cmd.exe.")]
    [InlineData(@"C:\tools\build.bat.")]
    [InlineData("deploy.cmd .")]
    public async Task RunAsync_RejectsCmdNamesWithTrailingDotsOrSpaces(string fileName)
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "cmd.exe and batch files exist only on Windows.");

        // Windows drops trailing dots and spaces, so these names still start cmd.exe or a batch file.
        // /c makes cmd exit even if a regression lets it start, so the test cannot hang.
        await Should.ThrowAsync<ArgumentException>(() => Process.RunAsync(fileName, ["/d", "/c", "echo", "x&echo.INJECTED"]));
    }

    [Fact]
    public async Task RunAsync_ChecksCmdArgumentsWithShellExecuteToo()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Batch files exist only on Windows.");

        var startInfo = new ProcessStartInfo(@"C:\tools\build.bat") { UseShellExecute = true };
        startInfo.ArgumentList.Add("x&echo.INJECTED");

        await Should.ThrowAsync<ArgumentException>(() => Process.RunAsync(startInfo));
    }
}
