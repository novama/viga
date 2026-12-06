using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Hosting.Internal;

namespace Viga.Hosting.Tests;

public class EnvironmentKindTests
{
    [Theory]
    [InlineData("Development", EnvironmentKind.Development)]
    [InlineData("dev", EnvironmentKind.Development)]
    [InlineData(" DEV ", EnvironmentKind.Development)]
    [InlineData("Testing", EnvironmentKind.Testing)]
    [InlineData("QA", EnvironmentKind.Testing)]
    [InlineData("qa2", EnvironmentKind.Testing)]
    [InlineData("Staging", EnvironmentKind.Staging)]
    [InlineData("stg", EnvironmentKind.Staging)]
    [InlineData("UAT", EnvironmentKind.Acceptance)]
    [InlineData("Production", EnvironmentKind.Production)]
    [InlineData("prod", EnvironmentKind.Production)]
    [InlineData("Local", EnvironmentKind.Other)]
    [InlineData("Test", EnvironmentKind.Other)]
    [InlineData("Productions", EnvironmentKind.Other)]
    [InlineData("", EnvironmentKind.Other)]
    public void Names_HaveTheirKind(string name, EnvironmentKind expected)
    {
        EnvironmentKind.FromName(name).ShouldBe(expected);
    }

    [Fact]
    public void AHostEnvironment_HasTheKindOfItsName()
    {
        // The Novutils 1.x helpers read ASPNETCORE_ENVIRONMENT once, so they missed DOTNET_ENVIRONMENT and any later change.
        var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings { EnvironmentName = "Prod" });

        builder.Environment.Kind.ShouldBe(EnvironmentKind.Production);
        new HostingEnvironment { EnvironmentName = null! }.Kind.ShouldBe(EnvironmentKind.Other);
    }

    [Fact]
    public void NullArguments_AreRejected()
    {
        Should.Throw<ArgumentNullException>(() => EnvironmentKind.FromName(null!));
        Should.Throw<ArgumentNullException>(() => ((IHostEnvironment)null!).Kind);
    }
}
