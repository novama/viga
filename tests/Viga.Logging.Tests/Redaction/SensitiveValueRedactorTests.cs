using System.Diagnostics;
using Viga.Logging.Redaction;

namespace Viga.Logging.Tests.Redaction;

public class SensitiveValueRedactorTests
{
    private const string Redacted = SensitiveDataSettings.DefaultRedactionText;

    [Theory]
    [InlineData("password")]
    [InlineData("Password")]
    [InlineData("PASSWORD")]
    [InlineData("apiKey")]
    [InlineData("api_key")]
    [InlineData("API-KEY")]
    [InlineData("access_token")]
    [InlineData("accessToken")]
    [InlineData("set-cookie")]
    [InlineData("SetCookie")]
    [InlineData("connection_string")]
    [InlineData("Authorization")]
    public void DefaultNames_AreSensitive_IgnoringCaseUnderscoresAndHyphens(string name)
    {
        Redactor().IsSensitivePropertyName(name).ShouldBeTrue();
    }

    [Theory]
    [InlineData("userName")]
    [InlineData("passwordPolicy")]
    [InlineData("tokenCount")]
    [InlineData("")]
    [InlineData("_")]
    public void OtherNames_AreNotSensitive(string name)
    {
        Redactor().IsSensitivePropertyName(name).ShouldBeFalse();
    }

    [Theory]
    [InlineData("pass word")]
    [InlineData("api key")]
    public void NamesWithSpaces_DoNotMatch(string name)
    {
        // Only case, underscores and hyphens are ignored.
        Redactor().IsSensitivePropertyName(name).ShouldBeFalse();
    }

    [Fact]
    public void ConfiguredNames_AddToTheDefaultOnes()
    {
        var redactor = Redactor(settings => settings.PropertyNamesToRedact.Add("employee_number"));

        redactor.IsSensitivePropertyName("EmployeeNumber").ShouldBeTrue();
        redactor.IsSensitivePropertyName("password").ShouldBeTrue();
    }

    [Fact]
    public void WithoutTheDefaultNames_OnlyTheConfiguredOnesAreSensitive()
    {
        var redactor = Redactor(settings =>
        {
            settings.UseDefaultPropertyNames = false;
            settings.PropertyNamesToRedact.Add("ssn");
        });

        redactor.IsSensitivePropertyName("ssn").ShouldBeTrue();
        redactor.IsSensitivePropertyName("password").ShouldBeFalse();
    }

    [Fact]
    public void BlankConfiguredNames_AreIgnored()
    {
        var redactor = Redactor(settings =>
        {
            settings.UseDefaultPropertyNames = false;
            settings.PropertyNamesToRedact.AddRange(["", "  ", "-"]);
        });

        redactor.IsSensitivePropertyName("").ShouldBeFalse();
        redactor.IsSensitivePropertyName("  ").ShouldBeFalse();
        redactor.IsSensitivePropertyName("x").ShouldBeFalse();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void ABlankRedactionText_MeansTheDefaultOne(string text)
    {
        Redactor(settings => settings.RedactionText = text).RedactionText.ShouldBe(Redacted);
    }

    [Fact]
    public void TheRedactionText_IsTheConfiguredOne()
    {
        var redactor = Redactor(settings => settings.RedactionText = "[hidden]");

        redactor.RedactionText.ShouldBe("[hidden]");
        redactor.RedactString("mail ana@example.com").ShouldBe("mail [hidden]");
    }

    [Theory]
    [InlineData("write to ana.p@example.co.cr now", $"write to {Redacted} now")]
    [InlineData("A.B+tag@Sub.Example.COM", Redacted)]
    [InlineData("two: a@b.io, c@d.io", $"two: {Redacted}, {Redacted}")]
    public void EmailAddresses_AreRedacted(string text, string expected)
    {
        Redactor().RedactString(text).ShouldBe(expected);
    }

    [Theory]
    [InlineData("Authorization: Bearer abc.def-ghi_jkl~m+n/o==", $"Authorization: Bearer {Redacted}")]
    [InlineData("bearer   eyJhbGciOiJIUzI1NiJ9.e30.x", $"bearer   {Redacted}")]
    public void BearerTokens_AreRedacted_KeepingTheScheme(string text, string expected)
    {
        Redactor().RedactString(text).ShouldBe(expected);
    }

    [Theory]
    [InlineData("card 4111 1111 1111 1111 ok", $"card {Redacted} ok")]
    [InlineData("4111-1111-1111-1111", Redacted)]
    [InlineData("4111111111111111", Redacted)]
    [InlineData("amex 3782 822463 10005", $"amex {Redacted}")]
    [InlineData("4111 1111 1111 1111 2026", $"{Redacted} 2026")]
    [InlineData("visa13 4222222222222", $"visa13 {Redacted}")]
    [InlineData("card19 6011000000000000001", $"card19 {Redacted}")]
    public void CardNumbersThatPassTheLuhnCheck_AreRedacted(string text, string expected)
    {
        Redactor().RedactString(text).ShouldBe(expected);
    }

    [Theory]
    [InlineData("4111 1111 1111 1112")]
    [InlineData("order 1234567890123")]
    [InlineData("twenty digits 40000000000000000002")]
    [InlineData("phone 8888-1234")]
    [InlineData("at 2026-12-05 10:15:30.123")]
    [InlineData("id 3fa85f64-5717-4562-b3fc-2c963f66afa6")]
    public void OtherNumbers_AreKept(string text)
    {
        Redactor().RedactString(text).ShouldBe(text);
    }

    [Fact]
    public void WithoutPatternRedaction_TextIsKept()
    {
        const string text = "ana@example.com Bearer abc 4111111111111111";

        Redactor(settings => settings.EnablePatternRedactionInStrings = false).RedactString(text).ShouldBe(text);
    }

    [Fact]
    public void LongTextWithoutMatches_IsScannedInLinearTime()
    {
        // With backtracking, the email pattern tried every start position against the whole remaining text.
        var text = new string('a', 200_000) + " " + string.Concat(Enumerable.Repeat("a.", 50_000)) + "@";
        var stopwatch = Stopwatch.StartNew();

        Redactor().RedactString(text).ShouldBe(text);

        stopwatch.Elapsed.ShouldBeLessThan(TimeSpan.FromSeconds(5));
    }

    [Fact]
    public void NullArguments_AreRejected()
    {
        Should.Throw<ArgumentNullException>(() => new SensitiveValueRedactor(null!));
        Should.Throw<ArgumentNullException>(() => Redactor().IsSensitivePropertyName(null!));
        Should.Throw<ArgumentNullException>(() => Redactor().RedactString(null!));
    }

    [Fact]
    public void TheDefaultSettings_UseTheDefaultNamesAndPatterns()
    {
        var settings = new SensitiveDataSettings();

        settings.Enabled.ShouldBeTrue();
        settings.UseDefaultPropertyNames.ShouldBeTrue();
        settings.PropertyNamesToRedact.ShouldBeEmpty();
        settings.EnablePatternRedactionInStrings.ShouldBeTrue();
        settings.RedactionText.ShouldBe(Redacted);
        SensitiveDataSettings.DefaultPropertyNames.ShouldContain("password");
    }

    private static SensitiveValueRedactor Redactor(Action<SensitiveDataSettings>? configure = null)
    {
        var settings = new SensitiveDataSettings();
        configure?.Invoke(settings);
        return new SensitiveValueRedactor(settings);
    }
}
