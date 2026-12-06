using System.Runtime.InteropServices;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Viga.Hosting.Tests;

public class LifetimeLoggingTests
{
    [Fact]
    public async Task TheApplicationAndRuntime_AreLoggedWhenTheHostStartsAndStops()
    {
        // Not the entry assembly, which is this test assembly, so the registered one is seen to be used.
        var app = new AppInfo(typeof(EnvironmentKind).Assembly);
        var builder = Host.CreateApplicationBuilder();
        builder.Logging.ClearProviders();
        builder.Services.AddFakeLogging();
        builder.Services.AddSingleton(app);
        builder.Services.AddLifetimeLogging().AddLifetimeLogging();

        using (var host = builder.Build())
        {
            await host.StartAsync(TestContext.Current.CancellationToken);
            await host.StopAsync(TestContext.Current.CancellationToken);
            var records = host.Services.GetFakeLogCollector().GetSnapshot()
                .Where(r => r.Category == "Viga.Hosting.LifetimeLoggingService").ToList();

            records.Count.ShouldBe(2);
            records[0].Level.ShouldBe(LogLevel.Information);
            records[0].Message.ShouldBe(
                $"{app.ProductName} {app.SemanticVersion} starting on .NET {app.DotNetVersion}, {RuntimeInformation.OSDescription}");
            records[0].GetStructuredStateValue("Version").ShouldBe(app.SemanticVersion);
            records[0].GetStructuredStateValue("OperatingSystem").ShouldBe(RuntimeInformation.OSDescription);
            records[1].Message.ShouldBe($"{app.ProductName} {app.SemanticVersion} stopping");
        }
    }

    [Fact]
    public void WithoutAnAppInfo_TheEntryAssemblyIsRegistered()
    {
        var services = new ServiceCollection().AddLifetimeLogging();
        using var provider = services.BuildServiceProvider();

        provider.GetRequiredService<AppInfo>().Assembly.ShouldBe(System.Reflection.Assembly.GetEntryAssembly());
    }

    [Fact]
    public void ANullServiceCollection_IsRejected()
    {
        Should.Throw<ArgumentNullException>(() => ((IServiceCollection)null!).AddLifetimeLogging());
    }
}
