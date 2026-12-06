using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Viga.Logging.Serilog.Tests;

public sealed class HostTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "viga-host-" + Guid.NewGuid().ToString("N")[..8]);

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    [Fact]
    public void TheLogger_IsDisposedWithTheHost_SendingWhatIsQueued()
    {
        // Without disposing the logger, events still queued for Loki would be lost at shutdown.
        using var handler = new RecordingHandler();
        var builder = Builder(Loki());

        SerilogHostApplicationBuilderExtensions.AddSerilogFromSettings(builder, "LoggingSettings", handler);
        using (var host = builder.Build())
        {
            host.Services.GetRequiredService<ILogger<HostTests>>().LogInformation("queued event");
        }

        handler.Requests.ShouldHaveSingleItem().Body.ShouldContain("queued event");
    }

    [Fact]
    public void ABlankAppNameAndEnvironment_AreTakenFromTheHost()
    {
        using var handler = new RecordingHandler();
        var builder = Builder(Loki());

        SerilogHostApplicationBuilderExtensions.AddSerilogFromSettings(builder, "LoggingSettings", handler);
        using (var host = builder.Build())
        {
            host.Services.GetRequiredService<ILogger<HostTests>>().LogInformation("hello");
        }

        var body = handler.Requests.ShouldHaveSingleItem().Body;
        body.ShouldContain("\"application\":\"billing\"");
        body.ShouldContain("\"environment\":\"stg\"");
    }

    [Fact]
    public void TheAppNameAndEnvironmentOfTheSettings_AreKept()
    {
        using var handler = new RecordingHandler();
        var values = Loki();
        values["LoggingSettings:AppName"] = "Invoices";
        values["LoggingSettings:AppEnvironment"] = "Production";
        var builder = Builder(values);

        SerilogHostApplicationBuilderExtensions.AddSerilogFromSettings(builder, "LoggingSettings", handler);
        using (var host = builder.Build())
        {
            host.Services.GetRequiredService<ILogger<HostTests>>().LogInformation("hello");
        }

        var body = handler.Requests.ShouldHaveSingleItem().Body;
        body.ShouldContain("\"application\":\"invoices\"");
        body.ShouldContain("\"environment\":\"prod\"");
    }

    [Fact]
    public void SerilogReplacesTheOtherProviders_AndItsLevelsDecide()
    {
        var builder = Builder(new()
        {
            ["Logging:LogLevel:Default"] = "Warning",
            ["Logs:FileLogger:LogEnabled"] = "true",
            ["Logs:FileLogger:LogLevel"] = "DEBUG",
            ["Logs:FileLogger:LogFolder"] = _folder,
            ["Logs:FileLogger:LogMsgFormat"] = "{@m}\n",
        });

        builder.AddSerilogFromSettings("Logs");
        using (var host = builder.Build())
        {
            host.Services.GetServices<ILoggerProvider>().ShouldHaveSingleItem().GetType().Name.ShouldBe("SerilogLoggerProvider");
            host.Services.GetRequiredService<ILogger<HostTests>>().LogDebug("debug detail");
        }

        // Serilog's provider receives every level, so the Logging section of the configuration does not filter it.
        File.ReadAllText(Path.Combine(_folder, "billing.log")).ShouldBe("debug detail\n");
    }

    [Fact]
    public void AMissingSection_IsRejected()
    {
        Should.Throw<FatalLoggingException>(() => Builder([]).AddSerilogFromSettings())
            .Message.ShouldContain("'LoggingSettings' was not found");
    }

    [Theory]
    [InlineData("LoggingSettings:FileLoger:LogEnabled", "true", "FileLoger")]
    [InlineData("LoggingSettings:FileLogger:LogEnabled", "maybe", "LogEnabled")]
    public void SettingsThatDoNotBind_AreRejected_NamingTheKey(string key, string value, string message)
    {
        Should.Throw<FatalLoggingException>(() => Builder(new() { [key] = value }).AddSerilogFromSettings())
            .Message.ShouldContain(message);
    }

    [Fact]
    public void InvalidArguments_AreRejected()
    {
        Should.Throw<ArgumentNullException>(() => ((IHostApplicationBuilder)null!).AddSerilogFromSettings());
        Should.Throw<ArgumentNullException>(() => Builder([]).AddSerilogFromSettings(null!));
        Should.Throw<ArgumentException>(() => Builder([]).AddSerilogFromSettings(" "));
    }

    private static Dictionary<string, string?> Loki() => new()
    {
        ["LoggingSettings:LokiLogger:LogEnabled"] = "true",
        ["LoggingSettings:LokiLogger:LokiBaseUrl"] = "http://loki.test:3100",
        ["LoggingSettings:LokiLogger:LokiCustomHostLabel"] = "web-1",
    };

    private static HostApplicationBuilder Builder(Dictionary<string, string?> values)
    {
        var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
        {
            ApplicationName = "Billing",
            EnvironmentName = "Staging",
        });
        builder.Configuration.AddInMemoryCollection(values);
        return builder;
    }
}
