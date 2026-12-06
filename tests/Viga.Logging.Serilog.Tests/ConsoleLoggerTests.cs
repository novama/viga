using System.Globalization;

namespace Viga.Logging.Serilog.Tests;

// The tests replace the console of the process, so they run alone.
[CollectionDefinition(nameof(SharedConsole), DisableParallelization = true)]
public sealed class SharedConsole;

[Collection(nameof(SharedConsole))]
public sealed class ConsoleLoggerTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "viga-console-" + Guid.NewGuid().ToString("N")[..8]);

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    [Fact]
    public void EventsBelowTheConsoleLevel_AreNotWritten()
    {
        var settings = new LoggingSettings { AppName = "TestApp", AppEnvironment = "Development" };
        settings.ConsoleLogger.LogEnabled = true;
        settings.ConsoleLogger.LogLevel = "WARNING";
        settings.ConsoleLogger.LogMsgFormat = "{@m}\n";

        // A lower level on another logger lowers the minimum level, so only the console level filters.
        settings.FileLogger.LogEnabled = true;
        settings.FileLogger.LogLevel = "DEBUG";
        settings.FileLogger.LogFolder = _folder;

        var output = CaptureConsole(() =>
        {
            using var logger = LoggerConfigurator.SetupLogging(settings).CreateLogger();
            logger.Information("not on the console");
            logger.Warning("on the console");
        });

        output.ShouldContain("on the console");
        output.ShouldNotContain("not on the console");
    }

    private static string CaptureConsole(Action action)
    {
        var original = Console.Out;
        using var output = new StringWriter(CultureInfo.InvariantCulture);
        Console.SetOut(output);
        try
        {
            action();
        }
        finally
        {
            Console.SetOut(original);
        }

        return output.ToString();
    }
}
