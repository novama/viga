using Microsoft.Extensions.Configuration;

namespace Viga.Logging.Tests;

public class LoggingSettingsTests
{
    [Fact]
    public void TheConfigurationKeysOf1x_StillBind()
    {
        var settings = Bind(new Dictionary<string, string?>
        {
            ["AppName"] = "Billing",
            ["AppEnvironment"] = "Production",
            ["AppService"] = "Invoices",
            ["ConsoleLogger:LogEnabled"] = "true",
            ["ConsoleLogger:LogLevel"] = "DEBUG",
            ["ConsoleLogger:LogMsgFormat"] = "{@m}",
            ["ConsoleLogger:Theme"] = "Literate",
            ["FileLogger:LogEnabled"] = "true",
            ["FileLogger:LogFolder"] = "logs",
            ["FileLogger:LogFileName"] = "billing.log",
            ["FileLogger:LogFileMaxBytes"] = "1024",
            ["FileLogger:LogFileBackupCount"] = "3",
            ["LokiLogger:LogEnabled"] = "true",
            ["LokiLogger:LokiBaseUrl"] = "http://loki:3100",
            ["LokiLogger:LokiTenant"] = "team",
            ["LokiLogger:LokiCustomHostLabel"] = "web-1",
            ["LokiLogger:LokiUsername"] = "user",
            ["LokiLogger:LokiPassword"] = "secret",
        });

        settings.AppName.ShouldBe("Billing");
        settings.AppEnvironment.ShouldBe("Production");
        settings.AppService.ShouldBe("Invoices");
        settings.ConsoleLogger.LogEnabled.ShouldBeTrue();
        settings.ConsoleLogger.LogLevel.ShouldBe("DEBUG");
        settings.ConsoleLogger.LogMsgFormat.ShouldBe("{@m}");
        settings.ConsoleLogger.Theme.ShouldBe("Literate");
        settings.FileLogger.LogEnabled.ShouldBeTrue();
        settings.FileLogger.LogFolder.ShouldBe("logs");
        settings.FileLogger.LogFileName.ShouldBe("billing.log");
        settings.FileLogger.LogFileMaxBytes.ShouldBe(1024);
        settings.FileLogger.LogFileBackupCount.ShouldBe(3);
        settings.LokiLogger.LogEnabled.ShouldBeTrue();
        settings.LokiLogger.LokiBaseUrl.ShouldBe("http://loki:3100");
        settings.LokiLogger.LokiTenant.ShouldBe("team");
        settings.LokiLogger.LokiCustomHostLabel.ShouldBe("web-1");
        settings.LokiLogger.LokiUsername.ShouldBe("user");
        settings.LokiLogger.LokiPassword.ShouldBe("secret");
    }

    [Fact]
    public void SensitiveDataSettings_Bind_AndConfiguredNamesAreAddedToAnEmptyList()
    {
        var settings = Bind(new Dictionary<string, string?>
        {
            ["SensitiveData:Enabled"] = "false",
            ["SensitiveData:RedactionText"] = "[x]",
            ["SensitiveData:UseDefaultPropertyNames"] = "false",
            ["SensitiveData:PropertyNamesToRedact:0"] = "ssn",
            ["SensitiveData:PropertyNamesToRedact:1"] = "pin",
            ["SensitiveData:EnablePatternRedactionInStrings"] = "false",
        });

        settings.SensitiveData.Enabled.ShouldBeFalse();
        settings.SensitiveData.RedactionText.ShouldBe("[x]");
        settings.SensitiveData.UseDefaultPropertyNames.ShouldBeFalse();
        settings.SensitiveData.PropertyNamesToRedact.ShouldBe(["ssn", "pin"]);
        settings.SensitiveData.EnablePatternRedactionInStrings.ShouldBeFalse();
    }

    [Fact]
    public void TheDefaults_AreThoseOf1x_WithRedactionOn()
    {
        var settings = new LoggingSettings();

        settings.ConsoleLogger.LogEnabled.ShouldBeFalse();
        settings.FileLogger.LogEnabled.ShouldBeFalse();
        settings.LokiLogger.LogEnabled.ShouldBeFalse();
        settings.ConsoleLogger.LogLevel.ShouldBe(LoggerSettingsBase.DefaultLogLevel);
        settings.ConsoleLogger.LogMsgFormat.ShouldBe(LoggerSettingsBase.DefaultLogMsgFormat);
        settings.FileLogger.LogFileMaxBytes.ShouldBe(5 * 1024 * 1024);
        settings.FileLogger.LogFileBackupCount.ShouldBe(10);
        settings.SensitiveData.Enabled.ShouldBeTrue();
    }

    private static LoggingSettings Bind(Dictionary<string, string?> values)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(values).Build();
        return configuration.Get<LoggingSettings>().ShouldNotBeNull();
    }
}
