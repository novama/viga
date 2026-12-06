using Microsoft.Extensions.Configuration;

namespace Viga.Configuration.Tests;

public sealed class KeyValueFileTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "viga-keyvalue-" + Guid.NewGuid().ToString("N")[..8]);

    public KeyValueFileTests() => Directory.CreateDirectory(_folder);

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void Lines_BecomeKeys_SkippingCommentsAndEmptyLines()
    {
        var configuration = Load("""
            # a comment
              # an indented comment

            Name=Billing
            Empty=
            name2 = spaced
            """);

        configuration["Name"].ShouldBe("Billing");
        configuration["Empty"].ShouldBe("");
        configuration["NAME2"].ShouldBe("spaced");
        configuration.AsEnumerable().Count(pair => pair.Value is not null).ShouldBe(3);
    }

    [Fact]
    public void DoubleUnderscoresAndColons_SeparateSections()
    {
        var configuration = Load("""
            Db__Host=db
            Db:Port=5432
            """);

        configuration.GetSection("Db").GetChildren().Select(c => c.Key).Order().ShouldBe(["Host", "Port"]);
        configuration["Db:Host"].ShouldBe("db");
    }

    [Fact]
    public void AnExportPrefix_IsIgnored()
    {
        var configuration = Load("""
            export Api_Key=abc
            exported=1
            """);

        configuration["Api_Key"].ShouldBe("abc");
        configuration["exported"].ShouldBe("1");
    }

    [Fact]
    public void ARepeatedKey_KeepsItsLastValue()
    {
        Load("A=1\na=2")["A"].ShouldBe("2");
    }

    [Theory]
    [InlineData("Password=ab#cd", "ab#cd")]
    [InlineData("Password=ab #cd", "ab")]
    [InlineData("Password=ab\t# note", "ab")]
    [InlineData("Password=#hash", "#hash")]
    [InlineData("Password=  trimmed   ", "trimmed")]
    public void UnquotedValues_EndAtACommentAfterASpace(string line, string expected)
    {
        // Cutting the value at any '#' would shorten a password with '#' without a warning.
        Load(line)["Password"].ShouldBe(expected);
    }

    [Theory]
    [InlineData(@"Text=a\nb\tc\\d\re", "a\nb\tc\\d\re")]
    [InlineData(@"Path=C:\\temp", @"C:\temp")]
    [InlineData(@"Other=a\db\""", @"a\db\""")]
    [InlineData(@"Trailing=a\", @"a\")]
    public void UnquotedValues_HaveEscapes(string line, string expected)
    {
        var key = line[..line.IndexOf('=', StringComparison.Ordinal)];

        Load(line)[key].ShouldBe(expected);
    }

    [Theory]
    [InlineData("Value=\" spaced # kept \"", " spaced # kept ")]
    [InlineData("Value='single \"x\"'", "single \"x\"")]
    [InlineData(@"Value=""say \""hi\"" \'x\'""", "say \"hi\" 'x'")]
    [InlineData("Value=\"x\" # comment", "x")]
    [InlineData("Value=\"\"", "")]
    [InlineData(@"Value=""a\nb""", "a\nb")]
    public void QuotedValues_KeepTheirText(string line, string expected)
    {
        Load(line)["Value"].ShouldBe(expected);
    }

    [Fact]
    public void QuotedValues_CanSpanLines()
    {
        var configuration = Load("""
            Key="-----BEGIN KEY-----
            abc
            -----END KEY-----"
            Next=1
            """);

        configuration["Key"].ShouldBe("-----BEGIN KEY-----\nabc\n-----END KEY-----");
        configuration["Next"].ShouldBe("1");
    }

    [Fact]
    public void WindowsLineEndings_AreRead()
    {
        Load("A=1\r\nB=\"x\r\ny\"\r\n")["B"].ShouldBe("x\ny");
    }

    [Theory]
    [InlineData("just text", "Line 1 has no '='")]
    [InlineData("export", "Line 1 has no '='")]
    [InlineData("A=1\n=2", "Line 2 has no key")]
    [InlineData("A=\"open\nB=1", "'A' on line 1 has no closing quote")]
    [InlineData("A=\"x\" y", "Line 1 has text after the closing quote of 'A'")]
    public void MalformedLines_AreRejected_NamingTheLine(string text, string message)
    {
        var exception = Should.Throw<InvalidDataException>(() => Load(text));

        exception.InnerException.ShouldBeOfType<ConfigurationException>().Message.ShouldContain(message);
    }

    [Fact]
    public void Variables_ReferToKeysOfTheFile_ThenTheEnvironment()
    {
        var name = "VIGA_TEST_" + Guid.NewGuid().ToString("N");
        Environment.SetEnvironmentVariable(name, "env");
        try
        {
            var configuration = Load($$"""
                Url=http://${Db__Host}:${PORT:-80}/${{{name}}}
                Db__Host=db
                Literal=$${Db__Host}
                """);

            configuration["Url"].ShouldBe("http://db:80/env");
            configuration["Literal"].ShouldBe("${Db__Host}");
        }
        finally
        {
            Environment.SetEnvironmentVariable(name, null);
        }
    }

    [Fact]
    public void AVariableWithoutAValue_IsRejected()
    {
        Should.Throw<ConfigurationException>(() => Load("Url=${VIGA_MISSING_VARIABLE}"))
            .Message.ShouldContain("VIGA_MISSING_VARIABLE");
    }

    [Fact]
    public void AMissingFile_IsRejectedUnlessOptional()
    {
        var builder = new ConfigurationBuilder().SetBasePath(_folder);

        Should.Throw<FileNotFoundException>(() => new ConfigurationBuilder().SetBasePath(_folder).AddKeyValueFile("missing.env").Build());
        builder.AddKeyValueFile("missing.env", optional: true).Build().AsEnumerable().ShouldBeEmpty();
    }

    [Fact]
    public void AReloadedFile_IsReadAgain()
    {
        var file = Path.Combine(_folder, "values.env");
        File.WriteAllText(file, "A=1");
        var configuration = new ConfigurationBuilder().SetBasePath(_folder)
            .AddKeyValueFile("values.env", optional: false, reloadOnChange: false).Build();

        File.WriteAllText(file, "A=2");
        configuration.Reload();

        configuration["A"].ShouldBe("2");
    }

    [Fact]
    public async Task WithReloadOnChange_AChangedFileIsReadAgain()
    {
        var file = Path.Combine(_folder, "watched.env");
        File.WriteAllText(file, "A=1");
        using var configuration = (ConfigurationRoot)new ConfigurationBuilder().SetBasePath(_folder)
            .AddKeyValueFile("watched.env", optional: false, reloadOnChange: true).Build();

        File.WriteAllText(file, "A=2");
        var deadline = DateTime.UtcNow.AddSeconds(15);
        while (configuration["A"] != "2" && DateTime.UtcNow < deadline)
        {
            await Task.Delay(50, TestContext.Current.CancellationToken);
        }

        configuration["A"].ShouldBe("2");
    }

    [Fact]
    public void AnAbsolutePath_IsReadWithoutABasePath()
    {
        var file = Path.Combine(_folder, "absolute.env");
        File.WriteAllText(file, "A=1");

        new ConfigurationBuilder().AddKeyValueFile(file).Build()["A"].ShouldBe("1");
    }

    [Fact]
    public void ASourceConfiguredByTheCaller_IsAdded()
    {
        File.WriteAllText(Path.Combine(_folder, "custom.env"), "A=1");

        var configuration = new ConfigurationBuilder()
            .AddKeyValueFile(source =>
            {
                source.Path = Path.Combine(_folder, "custom.env");
                source.ResolveFileProvider();
            })
            .Build();

        configuration["A"].ShouldBe("1");
    }

    [Fact]
    public void InvalidArguments_AreRejected()
    {
        Should.Throw<ArgumentNullException>(() => ((IConfigurationBuilder)null!).AddKeyValueFile("a.env"));
        Should.Throw<ArgumentNullException>(() => new ConfigurationBuilder().AddKeyValueFile((string)null!));
        Should.Throw<ArgumentException>(() => new ConfigurationBuilder().AddKeyValueFile(""));
        Should.Throw<ArgumentNullException>(() => new ConfigurationBuilder().AddKeyValueFile((Action<KeyValueFileConfigurationSource>)null!));
    }

    private IConfigurationRoot Load(string text)
    {
        File.WriteAllText(Path.Combine(_folder, "values.env"), text);
        return new ConfigurationBuilder().SetBasePath(_folder).AddKeyValueFile("values.env").Build();
    }
}
