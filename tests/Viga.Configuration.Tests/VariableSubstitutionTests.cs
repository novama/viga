using System.Text;
using Microsoft.Extensions.Configuration;

namespace Viga.Configuration.Tests;

public sealed class VariableSubstitutionTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "viga-variables-" + Guid.NewGuid().ToString("N")[..8]);
    private readonly Dictionary<string, string?> _variables = new() { ["DB_PASSWORD"] = "secret", ["EMPTY"] = "" };

    public VariableSubstitutionTests() => Directory.CreateDirectory(_folder);

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void Variables_AreReplacedWithTheirValues()
    {
        var configuration = Build("""{ "Db": { "Password": "${DB_PASSWORD}", "Url": "pg://u:${ DB_PASSWORD }@db" } }""");

        configuration["Db:Password"].ShouldBe("secret");
        configuration["Db:Url"].ShouldBe("pg://u:secret@db");
    }

    [Theory]
    [InlineData("p\"ss")]
    [InlineData("c:\\temp\\new")]
    [InlineData("x\", \"Admin\": \"true")]
    [InlineData("{ \"a\": [1] }")]
    public void Values_AreSubstitutedAfterParsing_SoTheyCannotChangeTheFile(string value)
    {
        // Replacing the text of the file before parsing it would let a quote break the file, a backslash become an
        // escape, and a value add keys.
        _variables["DB_PASSWORD"] = value;

        var configuration = Build("""{ "Db": { "Password": "${DB_PASSWORD}" } }""");

        configuration["Db:Password"].ShouldBe(value);
        configuration.GetSection("Db").GetChildren().Select(c => c.Key).ShouldBe(["Password"]);
    }

    [Fact]
    public void TheDefault_IsUsedWhenTheVariableIsUnsetOrEmpty()
    {
        var configuration = Build("""{ "A": "${MISSING:- x y }", "B": "${EMPTY:-z}", "C": "${DB_PASSWORD:-unused}", "D": "${MISSING:-}" }""");

        configuration["A"].ShouldBe(" x y ");
        configuration["B"].ShouldBe("z");
        configuration["C"].ShouldBe("secret");
        configuration["D"].ShouldBe("");
    }

    [Fact]
    public void ADoubleDollar_WritesALiteralVariable()
    {
        var configuration = Build("""{ "Template": "Hello $${NAME} from ${DB_PASSWORD}", "Price": "$5 and $" }""");

        configuration["Template"].ShouldBe("Hello ${NAME} from secret");
        configuration["Price"].ShouldBe("$5 and $");
    }

    [Fact]
    public void AVariableWithoutAValueOrDefault_IsRejected_NamingTheKeyAndVariable()
    {
        var exception = Should.Throw<ConfigurationException>(() => Build("""{ "Db": { "Url": "${MISSING_VAR}" } }"""));

        exception.Message.ShouldContain("'MISSING_VAR'");
        exception.Message.ShouldContain("'Db:Url'");
    }

    [Theory]
    [InlineData("${DB_PASSWORD", "closing")]
    [InlineData("${ }", "without a name")]
    [InlineData("${:-x}", "without a name")]
    public void MalformedVariables_AreRejected(string value, string message)
    {
        Should.Throw<ConfigurationException>(() => Build($$"""{ "Key": "{{value}}" }"""))
            .Message.ShouldContain(message);
    }

    [Fact]
    public void KeysOfTheSameSource_CanBeReferred_BeforeEnvironmentVariables()
    {
        _variables["Host"] = "from-environment";

        var configuration = Build(
            """{ "Host": "db", "Db": { "Port": "5432" }, "Url": "${Host}:${Db__Port}/${Db:Port}", "Copy": "${Url}" }""");

        configuration["Url"].ShouldBe("db:5432/5432");
        configuration["Copy"].ShouldBe("db:5432/5432");
    }

    [Theory]
    [InlineData("""{ "A": "${A}" }""")]
    [InlineData("""{ "A": "${B}", "B": "x${A}" }""")]
    public void AKeyThatRefersToItself_IsRejected(string json)
    {
        Should.Throw<ConfigurationException>(() => Build(json)).Message.ShouldContain("refers to itself");
    }

    [Fact]
    public void AKeyReferredTwice_IsNotACycle()
    {
        var configuration = Build("""{ "A": "x", "B": "${A}${A}", "C": "${B}-${B}" }""");

        configuration["B"].ShouldBe("xx");
        configuration["C"].ShouldBe("xx-xx");
    }

    [Fact]
    public void SourcesAddedLater_AreNotSubstituted()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Before"] = "${DB_PASSWORD}" })
            .SubstituteVariables(Lookup)
            .AddInMemoryCollection(new Dictionary<string, string?> { ["After"] = "${DB_PASSWORD}" })
            .Build();

        configuration["Before"].ShouldBe("secret");
        configuration["After"].ShouldBe("${DB_PASSWORD}");
    }

    [Fact]
    public void SubstitutingTwice_DoesNotSubstituteTheResultAgain()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Key"] = "$${DB_PASSWORD}" })
            .SubstituteVariables(Lookup)
            .SubstituteVariables(Lookup)
            .Build();

        configuration["Key"].ShouldBe("${DB_PASSWORD}");
    }

    [Fact]
    public void EnvironmentVariables_AreTheDefaultLookup()
    {
        var name = "VIGA_TEST_" + Guid.NewGuid().ToString("N");
        Environment.SetEnvironmentVariable(name, "from-environment");
        try
        {
            var configuration = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?> { ["Key"] = "${" + name + "}" })
                .SubstituteVariables()
                .Build();

            configuration["Key"].ShouldBe("from-environment");
        }
        finally
        {
            Environment.SetEnvironmentVariable(name, null);
        }
    }

    [Fact]
    public void AReloadedFile_IsSubstitutedAgain()
    {
        var file = Path.Combine(_folder, "settings.json");
        File.WriteAllText(file, """{ "Key": "${DB_PASSWORD}-1" }""");
        var configuration = new ConfigurationBuilder().SetBasePath(_folder).AddJsonFile("settings.json")
            .SubstituteVariables(Lookup).Build();

        File.WriteAllText(file, """{ "Key": "${DB_PASSWORD}-2" }""");
        configuration.Reload();

        configuration["Key"].ShouldBe("secret-2");
    }

    [Fact]
    public void AReloadOfTheSource_ReachesTheConfiguration()
    {
        // A file with reloadOnChange signals through its provider's reload token.
        var source = new ReloadableSource();
        var configuration = new ConfigurationBuilder().Add(source).SubstituteVariables(Lookup).Build();
        var reloaded = false;
        configuration.GetReloadToken().RegisterChangeCallback(_ => reloaded = true, null);

        source.Provider.Reload();

        reloaded.ShouldBeTrue();
    }

    [Fact]
    public void ChildKeysAndSetValues_ComeFromTheSource()
    {
        var configuration = Build("""{ "Db": { "Host": "h", "Port": "1" } }""");

        configuration.GetSection("Db").GetChildren().Select(c => c.Key).Order().ShouldBe(["Host", "Port"]);
        configuration["Db:Host"] = "${DB_PASSWORD}";
        configuration["Db:Host"].ShouldBe("secret");
        configuration["Missing"].ShouldBeNull();
    }

    [Fact]
    public void DisposingTheConfiguration_DisposesTheSourceProvider()
    {
        var source = new DisposableSource();
        var configuration = (IDisposable)new ConfigurationBuilder().Add(source).SubstituteVariables(Lookup).Build();

        configuration.Dispose();

        source.Provider.Disposed.ShouldBeTrue();
    }

    [Fact]
    public void NullArguments_AreRejected()
    {
        Should.Throw<ArgumentNullException>(() => ((IConfigurationBuilder)null!).SubstituteVariables());
        Should.Throw<ArgumentNullException>(() => new ConfigurationBuilder().SubstituteVariables(null!));
    }

    private string? Lookup(string name) => _variables.GetValueOrDefault(name);

    private IConfigurationRoot Build(string json) =>
        new ConfigurationBuilder()
            .AddJsonStream(new MemoryStream(Encoding.UTF8.GetBytes(json)))
            .SubstituteVariables(Lookup)
            .Build();

    private sealed class ReloadableSource : IConfigurationSource
    {
        public ReloadableProvider Provider { get; } = new();

        public IConfigurationProvider Build(IConfigurationBuilder builder) => Provider;
    }

    private sealed class ReloadableProvider : ConfigurationProvider
    {
        public void Reload() => OnReload();
    }

    private sealed class DisposableSource : IConfigurationSource
    {
        public DisposableProvider Provider { get; } = new();

        public IConfigurationProvider Build(IConfigurationBuilder builder) => Provider;
    }

    private sealed class DisposableProvider : ConfigurationProvider, IDisposable
    {
        public bool Disposed { get; private set; }

        public void Dispose() => Disposed = true;
    }
}
