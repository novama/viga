using System.Text;
using Serilog;

namespace Viga.Logging.Serilog.Tests;

// What reaches Loki, through a handler that records the requests instead of sending them.
public class LokiTests
{
    [Fact]
    public async Task EventsAreSent_WithTheLabelsCredentialsAndTenant()
    {
        var settings = Settings();
        settings.LokiLogger.LokiUsername = "user";
        settings.LokiLogger.LokiPassword = "pw";
        settings.LokiLogger.LokiTenant = "team";
        using var handler = new RecordingHandler();

        await WriteAsync(settings, handler, logger => logger.Information("Invoice {Number} sent", 7));

        var request = handler.Requests.ShouldHaveSingleItem();
        request.Url.ShouldStartWith("http://loki.test:3100/");
        request.Authorization.ShouldBe("Basic " + Convert.ToBase64String(Encoding.UTF8.GetBytes("user:pw")));
        request.Tenant.ShouldBe("team");
        request.Body.ShouldContain("\"application\":\"billing\"");
        request.Body.ShouldContain("\"environment\":\"prod\"");
        request.Body.ShouldContain("\"service\":\"invoices\"");
        request.Body.ShouldContain("\"host\":\"web-1\"");
        request.Body.ShouldContain("\"level\":\"info\"");
        request.Body.ShouldContain("Invoice {Number} sent");
    }

    [Fact]
    public async Task WithABlankUserNameAndTenant_NeitherIsSent()
    {
        var settings = Settings();
        settings.LokiLogger.LokiUsername = "  ";
        settings.LokiLogger.LokiTenant = "  ";
        using var handler = new RecordingHandler();

        await WriteAsync(settings, handler, logger => logger.Information("hello"));

        var request = handler.Requests.ShouldHaveSingleItem();
        request.Authorization.ShouldBeNull();
        request.Tenant.ShouldBeNull();
    }

    [Fact]
    public async Task EventsBelowTheLokiLevel_AreNotSent()
    {
        var settings = Settings();
        settings.LokiLogger.LogLevel = "ERROR";

        // A lower level on another logger lowers the minimum level, so only the Loki level filters.
        settings.ConsoleLogger.LogEnabled = true;
        settings.ConsoleLogger.LogLevel = "DEBUG";
        using var handler = new RecordingHandler();

        await WriteAsync(settings, handler, logger =>
        {
            logger.Warning("not sent");
            logger.Error("sent");
        });

        var body = string.Concat(handler.Requests.Select(r => r.Body));
        body.ShouldContain("sent");
        body.ShouldNotContain("not sent");
    }

    [Fact]
    public async Task SensitiveDataIsRedacted_BeforeItIsSent()
    {
        using var handler = new RecordingHandler();

        await WriteAsync(Settings(), handler, logger => logger.Information("Login {Password}", "hunter2"));

        var request = handler.Requests.ShouldHaveSingleItem();
        request.Body.ShouldNotContain("hunter2");
        request.Body.ShouldContain(SensitiveDataSettings.DefaultRedactionText);
    }

    private static LoggingSettings Settings() => new()
    {
        AppName = "Billing",
        AppEnvironment = "Production",
        AppService = "Invoices",
        LokiLogger = new LokiLoggerSettings
        {
            LogEnabled = true,
            LokiBaseUrl = "http://loki.test:3100",
            LokiCustomHostLabel = "web-1",
        },
    };

    private static async Task WriteAsync(LoggingSettings settings, RecordingHandler handler, Action<ILogger> write)
    {
        // Disposing the logger sends what is still queued.
        await using (var logger = LoggerConfigurator.SetupLogging(new LoggerConfiguration(), settings, handler).CreateLogger())
        {
            write(logger);
        }
    }
}
