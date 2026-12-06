using System.ComponentModel.DataAnnotations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Viga.Configuration.Tests;

public sealed class SettingsTests
{
    [Fact]
    public void TheSectionNamedAfterTheClass_IsBound_ReturnedAndRegistered()
    {
        var services = new ServiceCollection();
        var configuration = Configuration(new() { ["SmtpSettings:Host"] = "mail", ["SmtpSettings:Port"] = "25" });

        var settings = services.AddSettings<SmtpSettings>(configuration);

        settings.Host.ShouldBe("mail");
        settings.Port.ShouldBe(25);
        using var provider = services.BuildServiceProvider();
        provider.GetRequiredService<SmtpSettings>().ShouldBeSameAs(settings);
        provider.GetRequiredService<IOptions<SmtpSettings>>().Value.Host.ShouldBe("mail");
    }

    [Fact]
    public void ANamedSection_IsBound()
    {
        var configuration = Configuration(new() { ["Mail:Smtp:Host"] = "mail" });

        new ServiceCollection().AddSettings<SmtpSettings>(configuration, "Mail:Smtp").Host.ShouldBe("mail");
    }

    [Fact]
    public void AMissingSection_IsRejected_NamingItAndTheClass()
    {
        var exception = Should.Throw<ConfigurationException>(() =>
            new ServiceCollection().AddSettings<SmtpSettings>(Configuration(new() { ["Other:Host"] = "x" })));

        exception.Message.ShouldContain("'SmtpSettings'");
        exception.Message.ShouldContain("was not found");
    }

    [Fact]
    public void AnUnknownKey_IsRejected_NamingIt()
    {
        // ConfigurationBinder ignores unknown keys, so a typo left the setting at its default.
        var configuration = Configuration(new() { ["SmtpSettings:Host"] = "mail", ["SmtpSettings:Prot"] = "25" });

        var exception = Should.Throw<ConfigurationException>(() => new ServiceCollection().AddSettings<SmtpSettings>(configuration));

        exception.Message.ShouldContain("'SmtpSettings'");
        exception.Message.ShouldContain("Prot");
        exception.InnerException.ShouldBeOfType<InvalidOperationException>();
    }

    [Fact]
    public void AValueThatDoesNotConvert_IsRejected()
    {
        var configuration = Configuration(new() { ["SmtpSettings:Host"] = "mail", ["SmtpSettings:Port"] = "twenty" });

        Should.Throw<ConfigurationException>(() => new ServiceCollection().AddSettings<SmtpSettings>(configuration))
            .Message.ShouldContain("Port");
    }

    [Fact]
    public void FailedDataAnnotations_AreRejected_ListingEveryFailure()
    {
        var configuration = Configuration(new() { ["SmtpSettings:Port"] = "70000" });

        var exception = Should.Throw<ConfigurationException>(() => new ServiceCollection().AddSettings<SmtpSettings>(configuration));

        exception.Message.ShouldContain("is not valid for SmtpSettings");
        exception.Message.ShouldContain("Host");
        exception.Message.ShouldContain("Port");
    }

    [Fact]
    public void ValidatableObjects_AndNestedObjectsMarkedForValidation_AreValidated()
    {
        var configuration = Configuration(new()
        {
            ["Queue:From"] = "5",
            ["Queue:To"] = "1",
            ["Queue:Retry:Attempts"] = "0",
        });

        var exception = Should.Throw<ConfigurationException>(() => new ServiceCollection().AddSettings<QueueSettings>(configuration, "Queue"));

        exception.Message.ShouldContain("From must not be greater than To");
        exception.Message.ShouldContain("Attempts");
    }

    [Fact]
    public void TryAddSettings_ReturnsFalse_ForAMissingSection_AndRegistersNothing()
    {
        var services = new ServiceCollection();

        services.TryAddSettings<SmtpSettings>(Configuration([]), out var settings).ShouldBeFalse();

        settings.ShouldBeNull();
        services.ShouldBeEmpty();
    }

    [Fact]
    public void TryAddSettings_BindsAnExistingSection_AndRejectsAnInvalidOne()
    {
        var services = new ServiceCollection();

        services.TryAddSettings<SmtpSettings>(Configuration(new() { ["Mail:Host"] = "mail" }), "Mail", out var settings).ShouldBeTrue();
        settings!.Host.ShouldBe("mail");
        Should.Throw<ConfigurationException>(() =>
            services.TryAddSettings<SmtpSettings>(Configuration(new() { ["SmtpSettings:Port"] = "0" }), out _));
    }

    [Fact]
    public void TheOptions_FollowReloads_WithTheSameValidation()
    {
        var services = new ServiceCollection();
        var configuration = Configuration(new() { ["SmtpSettings:Host"] = "mail", ["SmtpSettings:Port"] = "25" });
        var settings = services.AddSettings<SmtpSettings>(configuration);
        using var provider = services.BuildServiceProvider();
        var monitor = provider.GetRequiredService<IOptionsMonitor<SmtpSettings>>();

        configuration["SmtpSettings:Port"] = "26";
        configuration.Reload();
        monitor.CurrentValue.Port.ShouldBe(26);
        settings.Port.ShouldBe(25);

        // The monitor recomputes the value when the configuration reloads, so an invalid reload throws there.
        configuration["SmtpSettings:Port"] = "0";
        Should.Throw<AggregateException>(configuration.Reload).InnerException.ShouldBeOfType<OptionsValidationException>()
            .Message.ShouldContain("Port");

        configuration["SmtpSettings:Port"] = "26";
        configuration["SmtpSettings:Unknown"] = "x";
        Should.Throw<AggregateException>(configuration.Reload).InnerException.ShouldBeOfType<InvalidOperationException>()
            .Message.ShouldContain("Unknown");
        Should.Throw<InvalidOperationException>(() => monitor.CurrentValue);
    }

    [Fact]
    public void InvalidArguments_AreRejected()
    {
        var services = new ServiceCollection();
        var configuration = Configuration([]);

        Should.Throw<ArgumentNullException>(() => ((IServiceCollection)null!).AddSettings<SmtpSettings>(configuration));
        Should.Throw<ArgumentNullException>(() => services.AddSettings<SmtpSettings>(null!));
        Should.Throw<ArgumentNullException>(() => services.AddSettings<SmtpSettings>(configuration, null!));
        Should.Throw<ArgumentException>(() => services.AddSettings<SmtpSettings>(configuration, " "));
        Should.Throw<ArgumentException>(() => services.TryAddSettings<SmtpSettings>(configuration, "", out _));
    }

    private static IConfigurationRoot Configuration(Dictionary<string, string?> values) =>
        new ConfigurationBuilder().AddInMemoryCollection(values).Build();

    public sealed class SmtpSettings
    {
        [Required]
        public string Host { get; set; } = "";

        [Range(1, 65535)]
        public int Port { get; set; } = 587;
    }

    public sealed class QueueSettings : IValidatableObject
    {
        public int From { get; set; }

        public int To { get; set; }

        [ValidateObjectMembers]
        public RetrySettings Retry { get; set; } = new();

        public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
        {
            if (From > To)
            {
                yield return new ValidationResult("From must not be greater than To.", [nameof(From), nameof(To)]);
            }
        }
    }

    public sealed class RetrySettings
    {
        [Range(1, 10)]
        public int Attempts { get; set; } = 3;
    }
}
