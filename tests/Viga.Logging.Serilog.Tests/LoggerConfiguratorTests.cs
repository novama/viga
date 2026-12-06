using Serilog;
using Serilog.Events;
using Serilog.Templates.Themes;

namespace Viga.Logging.Serilog.Tests;

public sealed class LoggerConfiguratorTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "viga-logging-" + Guid.NewGuid().ToString("N")[..8]);

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    [Fact]
    public void NullArguments_AreRejected()
    {
        Should.Throw<ArgumentNullException>(() => LoggerConfigurator.SetupLogging(null!, Settings()))
            .ParamName.ShouldBe("loggerConfiguration");
        Should.Throw<ArgumentNullException>(() => LoggerConfigurator.SetupLogging(new LoggerConfiguration(), null!))
            .ParamName.ShouldBe("loggingSettings");
        Should.Throw<ArgumentNullException>(() => LoggerConfigurator.SetupLogging(null!))
            .ParamName.ShouldBe("loggingSettings");
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData(null)]
    public void AMissingAppName_IsRejected(string? name)
    {
        var settings = Settings();
        settings.AppName = name!;

        Should.Throw<FatalLoggingException>(() => LoggerConfigurator.SetupLogging(settings))
            .Message.ShouldContain("AppName");
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    public void AMissingAppEnvironment_IsRejected(string? environment)
    {
        var settings = Settings();
        settings.AppEnvironment = environment!;

        Should.Throw<FatalLoggingException>(() => LoggerConfigurator.SetupLogging(settings))
            .Message.ShouldContain("AppEnvironment");
    }

    [Theory]
    [InlineData("Production", "prod")]
    [InlineData("PROD", "prod")]
    [InlineData("Staging", "stg")]
    [InlineData("stg", "stg")]
    [InlineData("Development", "dev")]
    [InlineData("dev", "dev")]
    [InlineData("Testing", "qa")]
    [InlineData("QA", "qa")]
    [InlineData("UAT", "uat")]
    [InlineData("Local", "local")]
    [InlineData(" Demo ", "demo")]
    public void Environments_AreShortenedWhenKnown_AndKeptInLowercaseOtherwise(string environment, string expected)
    {
        LoggerConfigurator.NormalizeEnvironment(environment).ShouldBe(expected);
    }

    [Fact]
    public void AnEnvironmentOutsideTheKnownOnes_IsAccepted()
    {
        var settings = Settings();
        settings.AppEnvironment = "Local";
        settings.LokiLogger.LogEnabled = true;
        settings.LokiLogger.LokiBaseUrl = "http://localhost:3100";

        Should.NotThrow(() => LoggerConfigurator.SetupLogging(settings));
    }

    [Theory]
    [InlineData("VERBOSE", LogEventLevel.Verbose)]
    [InlineData("trace", LogEventLevel.Verbose)]
    [InlineData("Debug", LogEventLevel.Debug)]
    [InlineData("INFO", LogEventLevel.Information)]
    [InlineData("Information", LogEventLevel.Information)]
    [InlineData("WARNING", LogEventLevel.Warning)]
    [InlineData("warn", LogEventLevel.Warning)]
    [InlineData("ERROR", LogEventLevel.Error)]
    [InlineData("FATAL", LogEventLevel.Fatal)]
    [InlineData("Critical", LogEventLevel.Fatal)]
    [InlineData(" info ", LogEventLevel.Information)]
    [InlineData("", LogEventLevel.Information)]
    [InlineData(null, LogEventLevel.Information)]
    public void LogLevels_AcceptTheNamesOf1xSerilogAndMicrosoft(string? level, LogEventLevel expected)
    {
        LoggerConfigurator.ParseLevel(level!, "FileLogger").ShouldBe(expected);
    }

    [Fact]
    public void AnUnknownLogLevel_IsRejected_NamingTheSetting()
    {
        var settings = Settings();
        settings.FileLogger.LogEnabled = true;
        settings.FileLogger.LogFolder = _folder;
        settings.FileLogger.LogLevel = "Infomation";

        var exception = Should.Throw<FatalLoggingException>(() => LoggerConfigurator.SetupLogging(settings));

        exception.Message.ShouldContain("FileLogger.LogLevel");
        exception.Message.ShouldContain("Infomation");
    }

    [Fact]
    public void TheLevelOfADisabledLogger_IsNotChecked()
    {
        var settings = Settings();
        settings.FileLogger.LogLevel = "nonsense";

        Should.NotThrow(() => LoggerConfigurator.SetupLogging(settings));
    }

    [Theory]
    [InlineData("Literate")]
    [InlineData("code")]
    [InlineData("GRAYSCALE")]
    public void ConsoleThemes_AreFound_IgnoringCase(string theme)
    {
        LoggerConfigurator.ParseTheme(theme).ShouldNotBeNull();
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData(null)]
    public void ABlankConsoleTheme_MeansNoColors(string? theme)
    {
        LoggerConfigurator.ParseTheme(theme!).ShouldBeNull();
    }

    [Fact]
    public void TheThemes_AreTheOnesNamed()
    {
        LoggerConfigurator.ParseTheme("literate").ShouldBeSameAs(TemplateTheme.Literate);
        LoggerConfigurator.ParseTheme("code").ShouldBeSameAs(TemplateTheme.Code);
        LoggerConfigurator.ParseTheme("grayscale").ShouldBeSameAs(TemplateTheme.Grayscale);
    }

    [Fact]
    public void AnUnknownConsoleTheme_IsRejected_NamingTheSetting()
    {
        var settings = Settings();
        settings.ConsoleLogger.LogEnabled = true;
        settings.ConsoleLogger.Theme = "Solarized";

        Should.Throw<FatalLoggingException>(() => LoggerConfigurator.SetupLogging(settings))
            .Message.ShouldContain("ConsoleLogger.Theme");
    }

    [Fact]
    public void AnInvalidMessageFormat_IsRejected_NamingTheSetting()
    {
        var settings = Settings();
        settings.FileLogger.LogEnabled = true;
        settings.FileLogger.LogFolder = _folder;
        settings.FileLogger.LogMsgFormat = "{@m";

        Should.Throw<FatalLoggingException>(() => LoggerConfigurator.SetupLogging(settings))
            .Message.ShouldContain("FileLogger.LogMsgFormat");
    }

    [Fact]
    public void TheFileLogger_WritesWithItsFormat_ToTheFileNamedAfterTheApplication()
    {
        var settings = Settings();
        settings.AppName = " Billing ";
        settings.FileLogger.LogEnabled = true;
        settings.FileLogger.LogFolder = _folder;
        settings.FileLogger.LogMsgFormat = "[{@l:u3}] {@m}\n";

        WriteAndClose(settings, logger => logger.Information("Invoice {Number} sent", 7));

        // The exact name, also where file names ignore case.
        var file = Directory.GetFiles(_folder).ShouldHaveSingleItem();
        Path.GetFileName(file).ShouldBe("billing.log");
        File.ReadAllText(file).ShouldBe("[INF] Invoice 7 sent\n");
    }

    [Fact]
    public void ABlankMessageFormat_MeansTheDefaultOne()
    {
        var settings = FileSettings();
        settings.FileLogger.LogMsgFormat = " ";

        WriteAndClose(settings, logger => logger.Information("hello"));

        File.ReadAllText(LogFile(settings)).ShouldContain("[INFO] [] hello");
    }

    [Fact]
    public void AVerboseLogger_WritesVerboseEvents()
    {
        // Novutils 1.x set the minimum level of the whole logger to Debug, so Verbose events never reached a sink.
        var settings = FileSettings();
        settings.FileLogger.LogLevel = "VERBOSE";

        WriteAndClose(settings, logger => logger.Verbose("very detailed"));

        File.ReadAllText(LogFile(settings)).ShouldContain("very detailed");
    }

    [Fact]
    public void EachLogger_KeepsItsOwnLevel()
    {
        var settings = FileSettings();
        settings.FileLogger.LogLevel = "WARNING";
        var sink = new CollectingSink();

        WriteAndClose(settings, logger =>
        {
            logger.Information("not in the file");
            logger.Warning("in the file");
        }, sink);

        var text = File.ReadAllText(LogFile(settings));
        text.ShouldContain("in the file");
        text.ShouldNotContain("not in the file");
    }

    [Fact]
    public void TheMinimumLevel_IsTheLowestOfTheEnabledLoggers()
    {
        var settings = FileSettings();
        settings.FileLogger.LogLevel = "DEBUG";
        settings.ConsoleLogger.LogEnabled = true;
        settings.ConsoleLogger.LogLevel = "FATAL";

        WriteAndClose(settings, logger => logger.Debug("debug detail"));

        File.ReadAllText(LogFile(settings)).ShouldContain("debug detail");
    }

    [Fact]
    public void WithoutLoggers_TheMinimumLevelIsInformation()
    {
        var sink = new CollectingSink();

        WriteAndClose(Settings(), logger =>
        {
            logger.Debug("dropped");
            logger.Information("kept");
        }, sink);

        sink.Single.MessageTemplate.Text.ShouldBe("kept");
    }

    [Fact]
    public void ABlankLogFolder_MeansTheWorkingDirectory()
    {
        // Novutils 1.x rejected it, although its documentation said the working directory is used.
        var settings = FileSettings();
        settings.FileLogger.LogFolder = "";
        settings.FileLogger.LogFileName = $"viga-logging-{Guid.NewGuid():N}.log";
        var path = Path.Combine(Directory.GetCurrentDirectory(), settings.FileLogger.LogFileName);
        try
        {
            WriteAndClose(settings, logger => logger.Information("here"));

            File.ReadAllText(path).ShouldContain("here");
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void ALogFolderWithANullCharacter_IsRejected_NamingTheSetting()
    {
        var settings = FileSettings();
        settings.FileLogger.LogFolder = "logs\0bad";

        Should.Throw<FatalLoggingException>(() => LoggerConfigurator.SetupLogging(settings))
            .Message.ShouldContain("FileLogger.LogFolder");
    }

    [Fact]
    public void ALogFolderWithCharactersWindowsDoesNotAllow_IsRejectedOnWindows()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Only Windows forbids these characters in paths.");
        var settings = FileSettings();
        settings.FileLogger.LogFolder = @"C:\logs|bad";

        Should.Throw<FatalLoggingException>(() => LoggerConfigurator.SetupLogging(settings))
            .Message.ShouldContain("FileLogger.LogFolder");
    }

    [Fact]
    public void AFileLimitOfZero_MeansOneFileWithoutLimit()
    {
        var settings = FileSettings();
        settings.FileLogger.LogFileMaxBytes = 0;
        settings.FileLogger.LogFileBackupCount = 0;

        WriteAndClose(settings, logger =>
        {
            for (var i = 0; i < 100; i++)
            {
                logger.Information("line {Number}", i);
            }
        });

        Directory.GetFiles(_folder).ShouldHaveSingleItem();
        File.ReadAllText(LogFile(settings)).ShouldContain("line 99");
    }

    [Fact]
    public void AFileLimit_StartsNewFiles_AndKeepsTheConfiguredCount()
    {
        var settings = FileSettings();
        settings.FileLogger.LogFileMaxBytes = 200;
        settings.FileLogger.LogFileBackupCount = 2;

        WriteAndClose(settings, logger =>
        {
            for (var i = 0; i < 50; i++)
            {
                logger.Information("a line long enough to fill files quickly {Number}", i);
            }
        });

        Directory.GetFiles(_folder).Length.ShouldBe(2);
    }

    [Theory]
    [InlineData("invalid-url")]
    [InlineData("ftp://loki.test:3100")]
    public void AnInvalidLokiUrl_IsRejected_NamingTheSetting(string url)
    {
        var settings = Settings();
        settings.LokiLogger.LogEnabled = true;
        settings.LokiLogger.LokiBaseUrl = url;

        var exception = Should.Throw<FatalLoggingException>(() => LoggerConfigurator.SetupLogging(settings));

        exception.Message.ShouldContain("LokiLogger.LokiBaseUrl");
        exception.Message.ShouldContain(url);
    }

    [Fact]
    public void LokiLabels_NameTheHostApplicationEnvironmentAndService()
    {
        var settings = Settings();
        settings.AppName = "Billing";
        settings.AppEnvironment = "Production";
        settings.AppService = "Invoices";
        settings.LokiLogger.LokiCustomHostLabel = "Web-1";

        LoggerConfigurator.LokiLabels(settings).Select(label => $"{label.Key}={label.Value}")
            .ShouldBe(["host=web-1", "application=billing", "environment=prod", "service=invoices"]);
    }

    [Fact]
    public void LokiLabels_LeaveOutABlankService_AndUseTheMachineName()
    {
        var labels = LoggerConfigurator.LokiLabels(Settings());

        labels.Select(label => label.Key).ShouldBe(["host", "application", "environment"]);
        labels[0].Value.ShouldNotBeNullOrWhiteSpace();
        labels[0].Value.ShouldBe(labels[0].Value.ToLowerInvariant());
    }

    [Fact]
    public void LokiWithoutAUserName_SendsNoCredentials()
    {
        LoggerConfigurator.LokiCredentials(new LokiLoggerSettings { LokiPassword = "x" }).ShouldBeNull();
        var credentials = LoggerConfigurator.LokiCredentials(new LokiLoggerSettings { LokiUsername = "u", LokiPassword = "p" })
            .ShouldNotBeNull();
        credentials.Login.ShouldBe("u");
        credentials.Password.ShouldBe("p");
    }

    [Fact]
    public void AValidLokiLogger_IsSetUp()
    {
        var settings = Settings();
        settings.LokiLogger.LogEnabled = true;
        settings.LokiLogger.LokiBaseUrl = "http://localhost:3100";
        settings.LokiLogger.LokiTenant = "team";

        using var logger = LoggerConfigurator.SetupLogging(settings).CreateLogger();

        logger.ShouldNotBeNull();
    }

    [Fact]
    public void SetupLogging_ReturnsTheConfigurationItWasGiven()
    {
        var configuration = new LoggerConfiguration();

        LoggerConfigurator.SetupLogging(configuration, Settings()).ShouldBeSameAs(configuration);
    }

    private static LoggingSettings Settings() => new() { AppName = "TestApp", AppEnvironment = "Development" };

    private LoggingSettings FileSettings()
    {
        var settings = Settings();
        settings.FileLogger.LogEnabled = true;
        settings.FileLogger.LogFolder = _folder;
        return settings;
    }

    private string LogFile(LoggingSettings settings) =>
        Path.Combine(_folder, string.IsNullOrWhiteSpace(settings.FileLogger.LogFileName)
            ? settings.AppName.ToLowerInvariant() + ".log"
            : settings.FileLogger.LogFileName);

    private static void WriteAndClose(LoggingSettings settings, Action<ILogger> write, CollectingSink? sink = null)
    {
        var configuration = LoggerConfigurator.SetupLogging(settings);
        if (sink is not null)
        {
            configuration.WriteTo.Sink(sink);
        }

        using var logger = configuration.CreateLogger();
        write(logger);
    }
}
