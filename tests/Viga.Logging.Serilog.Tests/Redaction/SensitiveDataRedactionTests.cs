using Viga.Logging.Redaction;
using Viga.Logging.Serilog.Redaction;
using Serilog;
using Serilog.Events;

namespace Viga.Logging.Serilog.Tests.Redaction;

public class SensitiveDataRedactionTests
{
    private const string Redacted = SensitiveDataSettings.DefaultRedactionText;

    [Fact]
    public void APropertyWithASensitiveName_IsRedacted_AlsoInTheRenderedMessage()
    {
        var logEvent = Log(logger => logger.Information("Signing in {User} with {Password}", "ana", "hunter2"));

        Scalar(logEvent, "Password").ShouldBe(Redacted);
        Scalar(logEvent, "User").ShouldBe("ana");
        logEvent.RenderMessage(System.Globalization.CultureInfo.InvariantCulture).ShouldNotContain("hunter2");
    }

    [Fact]
    public void PatternsInTextProperties_AreRedacted()
    {
        var logEvent = Log(logger => logger.Information("Mail from {Sender}", "ana@example.com"));

        Scalar(logEvent, "Sender").ShouldBe(Redacted);
    }

    [Fact]
    public void AnObjectWithSensitiveProperties_IsLoggedWithThemRedacted()
    {
        var logEvent = Log(logger => logger.Information("Paying {@Payment}", new Payment { Amount = 10m, Reference = "R-1" }));

        var payment = logEvent.Properties["Payment"].ShouldBeOfType<StructureValue>();
        payment.TypeTag.ShouldBe(nameof(Payment));
        Property(payment, "Amount").ShouldBe(10m);
        Property(payment, "Reference").ShouldBe(Redacted);
    }

    [Fact]
    public void NestedPropertiesWithSensitiveNames_AreRedacted()
    {
        var logEvent = Log(logger => logger.Information("Connecting {@Options}",
            new { Host = "db", Credentials = new { User = "sa", Password = "pw" } }));

        var options = logEvent.Properties["Options"].ShouldBeOfType<StructureValue>();
        Property(options, "Host").ShouldBe("db");
        var credentials = options.Properties.Single(p => p.Name == "Credentials").Value.ShouldBeOfType<StructureValue>();
        Property(credentials, "User").ShouldBe("sa");
        Property(credentials, "Password").ShouldBe(Redacted);
    }

    [Fact]
    public void AnObjectWithASensitivePropertyName_KeepsItsTypeName()
    {
        var logEvent = Log(logger => logger.Information("Connecting {@Connection}", new Connection()));

        var connection = logEvent.Properties["Connection"].ShouldBeOfType<StructureValue>();
        connection.TypeTag.ShouldBe(nameof(Connection));
        Property(connection, "Host").ShouldBe("db");
        Property(connection, "Password").ShouldBe(Redacted);
    }

    [Fact]
    public void ObjectsInsideAnObjectWithSensitiveProperties_AreLoggedWithTheirProperties()
    {
        var logEvent = Log(logger => logger.Information("Paying {@Payment}", new PaymentWithPayer()));

        var payment = logEvent.Properties["Payment"].ShouldBeOfType<StructureValue>();
        Property(payment, "Reference").ShouldBe(Redacted);
        var payer = payment.Properties.Single(p => p.Name == "Payer").Value.ShouldBeOfType<StructureValue>();
        Property(payer, "Name").ShouldBe("Ana");
    }

    [Fact]
    public void AnOverriddenSensitiveProperty_IsRedacted()
    {
        // The attribute is on the base property; the override does not repeat it.
        var logEvent = Log(logger => logger.Information("Paying {@Payment}", new OverridingPayment()));

        var payment = logEvent.Properties["Payment"].ShouldBeOfType<StructureValue>();
        Property(payment, "Reference").ShouldBe(Redacted);
    }

    [Fact]
    public void ACollection_IsStillLoggedAsItsItems()
    {
        // A policy that turned every object with public properties into a structure would log a list as
        // {Capacity, Count, Item}.
        var logEvent = Log(logger => logger.Information("Ids {@Ids}", new List<int> { 1, 2, 3 }));

        var ids = logEvent.Properties["Ids"].ShouldBeOfType<SequenceValue>();
        ids.Elements.Select(e => ((ScalarValue)e).Value).ShouldBe([1, 2, 3]);
    }

    [Fact]
    public void ValuesThatSerilogLogsAsScalars_StayScalars()
    {
        var at = new DateTimeOffset(2026, 12, 5, 10, 0, 0, TimeSpan.Zero);
        var logEvent = Log(logger => logger.Information("{@Elapsed} {@At} {@Url}",
            TimeSpan.FromSeconds(3), at, new Uri("https://example.com/a")));

        logEvent.Properties["Elapsed"].ShouldBeOfType<ScalarValue>().Value.ShouldBe(TimeSpan.FromSeconds(3));
        logEvent.Properties["At"].ShouldBeOfType<ScalarValue>().Value.ShouldBe(at);
        logEvent.Properties["Url"].ShouldBeOfType<ScalarValue>();
    }

    [Fact]
    public void DictionaryEntriesWithSensitiveKeys_AreRedacted()
    {
        // "Headers" itself is a default sensitive name, which would redact the whole dictionary.
        var request = new Dictionary<string, string> { ["Accept"] = "json", ["Authorization"] = "Basic abc" };

        var logEvent = Log(logger => logger.Information("Request {@Request}", request));

        var dictionary = logEvent.Properties["Request"].ShouldBeOfType<DictionaryValue>();
        Entry(dictionary, "Accept").ShouldBe("json");
        Entry(dictionary, "Authorization").ShouldBe(Redacted);
    }

    [Fact]
    public void PatternsInTextInsideCollectionsAndObjects_AreRedacted()
    {
        var logEvent = Log(logger => logger.Information("{@Recipients} {@Contact}",
            new[] { "ana@example.com", "plain" }, new { Note = "call Bearer abc123" }));

        var recipients = logEvent.Properties["Recipients"].ShouldBeOfType<SequenceValue>();
        recipients.Elements.Select(e => ((ScalarValue)e).Value).ShouldBe([Redacted, "plain"]);
        Property(logEvent.Properties["Contact"].ShouldBeOfType<StructureValue>(), "Note").ShouldBe($"call Bearer {Redacted}");
    }

    [Fact]
    public void WithRedactionOff_NothingIsRedacted()
    {
        var logEvent = Log(logger => logger.Information("{Password} {Mail}", "pw", "ana@example.com"),
            settings => settings.SensitiveData.Enabled = false);

        Scalar(logEvent, "Password").ShouldBe("pw");
        Scalar(logEvent, "Mail").ShouldBe("ana@example.com");
    }

    [Fact]
    public void APropertyThatThrows_DoesNotStopTheEvent()
    {
        var logEvent = Log(logger => logger.Information("{@Value}", new Throwing()));

        var value = logEvent.Properties["Value"].ShouldBeOfType<StructureValue>();
        Property(value, "Secret").ShouldBe(Redacted);
        Property(value, "Broken").ShouldBeOfType<string>().ShouldContain("InvalidOperationException");
    }

    [Fact]
    public void ATypeWithAnIndexer_IsLoggedWithItsOtherProperties()
    {
        var logEvent = Log(logger => logger.Information("{@Value}", new WithIndexer()));

        var value = logEvent.Properties["Value"].ShouldBeOfType<StructureValue>();
        value.Properties.Select(p => p.Name).ShouldBe(["Name", "Pin"]);
        Property(value, "Pin").ShouldBe(Redacted);
    }

    [Fact]
    public void RedactSensitiveData_WorksWithoutTheOtherSettings()
    {
        var sink = new CollectingSink();
        using (var logger = new LoggerConfiguration()
                   .RedactSensitiveData(new SensitiveDataSettings { RedactionText = "[x]" })
                   .WriteTo.Sink(sink)
                   .CreateLogger())
        {
            logger.Information("{Token}", "abc");
        }

        Scalar(sink.Single, "Token").ShouldBe("[x]");
    }

    [Fact]
    public void PropertiesWithNothingToRedact_KeepTheirValues()
    {
        // The enricher returns the same values, so an event without sensitive data is not copied.
        ScalarValue text = new("plain text");
        StructureValue structure = new([new LogEventProperty("Name", new ScalarValue("ana"))], "Customer");
        SequenceValue sequence = new([new ScalarValue("a"), new ScalarValue(1)]);
        DictionaryValue dictionary = new([new(new ScalarValue("Name"), new ScalarValue("ana"))]);
        var logEvent = new LogEvent(DateTimeOffset.UnixEpoch, LogEventLevel.Information, null, MessageTemplate.Empty,
        [
            new LogEventProperty("Text", text),
            new LogEventProperty("Structure", structure),
            new LogEventProperty("Sequence", sequence),
            new LogEventProperty("Dictionary", dictionary),
        ]);

        new SensitiveDataEnricher(new SensitiveValueRedactor(new SensitiveDataSettings())).Enrich(logEvent, null!);

        logEvent.Properties["Text"].ShouldBeSameAs(text);
        logEvent.Properties["Structure"].ShouldBeSameAs(structure);
        logEvent.Properties["Sequence"].ShouldBeSameAs(sequence);
        logEvent.Properties["Dictionary"].ShouldBeSameAs(dictionary);
    }

    [Fact]
    public void RedactSensitiveData_RejectsNullSettings()
    {
        Should.Throw<ArgumentNullException>(() => new LoggerConfiguration().RedactSensitiveData(null!));
    }

    [Fact]
    public void TheEnricherAndPolicy_RejectANullRedactor()
    {
        Should.Throw<ArgumentNullException>(() => new SensitiveDataEnricher(null!));
        Should.Throw<ArgumentNullException>(() => new MaskingDestructuringPolicy(null!));
    }

    private static LogEvent Log(Action<ILogger> write, Action<LoggingSettings>? configure = null)
    {
        var settings = new LoggingSettings { AppName = "TestApp", AppEnvironment = "dev" };
        configure?.Invoke(settings);
        var sink = new CollectingSink();
        using (var logger = LoggerConfigurator.SetupLogging(settings).WriteTo.Sink(sink).CreateLogger())
        {
            write(logger);
        }

        return sink.Single;
    }

    private static object? Scalar(LogEvent logEvent, string name) =>
        logEvent.Properties[name].ShouldBeOfType<ScalarValue>().Value;

    private static object? Property(StructureValue structure, string name) =>
        structure.Properties.Single(p => p.Name == name).Value.ShouldBeOfType<ScalarValue>().Value;

    private static object? Entry(DictionaryValue dictionary, string key) =>
        dictionary.Elements.Single(e => Equals(e.Key.Value, key)).Value.ShouldBeOfType<ScalarValue>().Value;

    private sealed class Payment
    {
        public decimal Amount { get; set; }

        [Sensitive]
        public string Reference { get; set; } = "";
    }

    private sealed class PaymentWithPayer
    {
        [Sensitive]
        public string Reference { get; set; } = "R-1";

        public Payer Payer { get; set; } = new();
    }

    private sealed class Payer
    {
        public string Name { get; set; } = "Ana";
    }

    private sealed class Connection
    {
        public string Host { get; set; } = "db";

        public string Password { get; set; } = "pw";
    }

    private class BasePayment
    {
        [Sensitive]
        public virtual string Reference { get; set; } = "R-1";
    }

    private sealed class OverridingPayment : BasePayment
    {
        public override string Reference { get; set; } = "R-2";
    }

#pragma warning disable CA1822 // Instance properties, as Serilog logs only those.
    private sealed class Throwing
    {
        [Sensitive]
        public string Secret => "s";

        public string Broken => throw new InvalidOperationException("no");
    }

    private sealed class WithIndexer
    {
        public string Name => "n";

        [Sensitive]
        public string Pin => "1234";

        public string this[int index] => index.ToString(System.Globalization.CultureInfo.InvariantCulture);
    }
#pragma warning restore CA1822
}
