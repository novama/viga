using System.Reflection;
using System.Reflection.Emit;
using System.Resources;
using System.Runtime.InteropServices;
using System.Xml;
using Viga.Reflection;

namespace Viga.Tests.Reflection;

public class AssemblyExtensionsTests
{
    private static readonly Assembly TestAssembly = typeof(AssemblyExtensionsTests).Assembly;

    internal static Assembly CreateAssembly(string? informationalVersion)
    {
        var builder = AssemblyBuilder.DefineDynamicAssembly(
            new AssemblyName("Sample.App") { Version = new Version(2, 1, 3, 4) }, AssemblyBuilderAccess.Run);

        void Add<TAttribute>(params object[] arguments)
            where TAttribute : Attribute
        {
            var constructor = typeof(TAttribute).GetConstructor([.. arguments.Select(argument => argument.GetType())])!;
            builder.SetCustomAttribute(new CustomAttributeBuilder(constructor, arguments));
        }

        Add<AssemblyTitleAttribute>("Sample Title");
        Add<AssemblyDescriptionAttribute>("Sample description");
        Add<AssemblyCompanyAttribute>("Novama");
        Add<AssemblyProductAttribute>("Sample Product");
        Add<AssemblyCopyrightAttribute>("Copyright 2026 Novama");
        Add<AssemblyTrademarkAttribute>("Sample TM");
        Add<AssemblyConfigurationAttribute>("Release");
        Add<AssemblyFileVersionAttribute>("2.1.3.0");
        Add<NeutralResourcesLanguageAttribute>("es-CR");
        Add<GuidAttribute>("7c9e6679-7425-40de-944b-e07fc1f90ae7");
        Add<ComVisibleAttribute>(true);
        Add<CLSCompliantAttribute>(true);
        if (informationalVersion is not null)
        {
            Add<AssemblyInformationalVersionAttribute>(informationalVersion);
        }

        return builder;
    }

    [Fact]
    public void MetadataProperties_ReadTheAttributes()
    {
        var assembly = CreateAssembly("2.1.3-beta.1+5f3e9a1");

        assembly.Title.ShouldBe("Sample Title");
        assembly.Description.ShouldBe("Sample description");
        assembly.Company.ShouldBe("Novama");
        assembly.Product.ShouldBe("Sample Product");
        assembly.Copyright.ShouldBe("Copyright 2026 Novama");
        assembly.Trademark.ShouldBe("Sample TM");
        assembly.Configuration.ShouldBe("Release");
        assembly.FileVersion.ShouldBe("2.1.3.0");
        assembly.InformationalVersion.ShouldBe("2.1.3-beta.1+5f3e9a1");
        assembly.NeutralResourcesLanguage.ShouldBe("es-CR");
        assembly.TypeLibraryId.ShouldBe("7c9e6679-7425-40de-944b-e07fc1f90ae7");
        assembly.ComVisible.ShouldBeTrue();
        assembly.ClsCompliant.ShouldBeTrue();
    }

    [Fact]
    public void MissingAttributes_AreEmpty()
    {
        var assembly = AssemblyBuilder.DefineDynamicAssembly(new AssemblyName("Bare"), AssemblyBuilderAccess.Run);

        assembly.Title.ShouldBeEmpty();
        assembly.InformationalVersion.ShouldBeEmpty();
        assembly.ComVisible.ShouldBeFalse();
        Should.Throw<ArgumentNullException>(() => ((Assembly)null!).Title);
    }

    [Fact]
    public void SemanticVersion_DropsBuildMetadataOrFallsBackToThreeParts()
    {
        CreateAssembly("2.1.3-beta.1+5f3e9a1").SemanticVersion.ShouldBe("2.1.3-beta.1");
        CreateAssembly("2.1.3").SemanticVersion.ShouldBe("2.1.3");
        CreateAssembly(null).SemanticVersion.ShouldBe("2.1.3");
    }

    [Fact]
    public void FileLastWriteTimeUtc_IsNullWithoutAFile()
    {
        CreateAssembly(null).FileLastWriteTimeUtc.ShouldBeNull();
        TestAssembly.FileLastWriteTimeUtc.ShouldBe(File.GetLastWriteTimeUtc(TestAssembly.Location));
    }

    [Fact]
    public void GetAttributes_ListsTheMetadataInOrder()
    {
        var attributes = CreateAssembly("2.1.3+abc").GetAttributes();

        attributes.Count.ShouldBe(18);
        attributes.Keys.First().ShouldBe("Full Name");
        attributes["Name"].ShouldBe("Sample.App");
        attributes["Version"].ShouldBe("2.1.3.4");
        attributes["Location"].ShouldBeEmpty();
        attributes["Com Visible"].ShouldBe("True");
        attributes["Type Library Id"].ShouldBe("7c9e6679-7425-40de-944b-e07fc1f90ae7");
    }

    [Fact]
    public void GetEmbeddedResource_AcceptsFullOrRelativeNames()
    {
        using (var relative = TestAssembly.GetEmbeddedResource("Reflection.Resources.sample.xml"))
        {
            relative.ShouldNotBeNull();
        }

        using (var full = TestAssembly.GetEmbeddedResource("Viga.Tests.Reflection.Resources.sample.xml"))
        {
            full.ShouldNotBeNull();
        }

        TestAssembly.GetEmbeddedResource("missing.xml").ShouldBeNull();
        Should.Throw<ArgumentException>(() => TestAssembly.GetEmbeddedResource(""));
    }

    [Fact]
    public void GetEmbeddedXml_LoadsXmlAndRejectsDtds()
    {
        var document = TestAssembly.GetEmbeddedXml("Reflection.Resources.sample.xml");

        document.ShouldNotBeNull();
        document.SelectSingleNode("/settings/city/@name")?.Value.ShouldBe("Alajuela");
        TestAssembly.GetEmbeddedXml("missing.xml").ShouldBeNull();
        Should.Throw<XmlException>(() => TestAssembly.GetEmbeddedXml("Reflection.Resources.with-dtd.xml"));
    }

    [Fact]
    public void TryLoadAllReferences_LoadsTheTestDependencies()
    {
        TestAssembly.TryLoadAllReferences().ShouldBeTrue();
        TestAssembly.TryLoadAllReferences(out var error).ShouldBeTrue();
        error.ShouldBeNull();
    }
}

public class AppInfoTests
{
    [Fact]
    public void ReadsTheMainAssembly()
    {
        var info = new AppInfo(AssemblyExtensionsTests.CreateAssembly("2.1.3-beta.1+5f3e9a1"));

        info.AssemblyName.ShouldBe("Sample.App");
        info.Version.ShouldBe(new Version(2, 1, 3, 4));
        info.VersionString.ShouldBe("2.1.3.4");
        info.SemanticVersion.ShouldBe("2.1.3-beta.1");
        info.ProductName.ShouldBe("Sample Product");
        info.Company.ShouldBe("Novama");
        info.Description.ShouldBe("Sample description");
        info.Copyright.ShouldBe("Copyright 2026 Novama");
    }

    [Fact]
    public void ReadsTheRuntimeEnvironment()
    {
        var info = new AppInfo(typeof(AppInfoTests).Assembly);

        info.BasePath.ShouldBe(Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory));
        info.BasePath.ShouldNotEndWith(Path.DirectorySeparatorChar.ToString());
        info.DotNetVersion.ShouldBe(Environment.Version.ToString());
        info.ProcessName.ShouldNotBeNullOrWhiteSpace();
    }

    [Theory]
    [InlineData(1, "2")]
    [InlineData(3, "2.1.3")]
    [InlineData(4, "2.1.3.4")]
    public void GetVersion_TakesTheRequestedParts(int parts, string expected)
    {
        new AppInfo(AssemblyExtensionsTests.CreateAssembly(null)).GetVersion(parts).ShouldBe(expected);
    }

    [Fact]
    public void GetVersion_And_Constructor_ValidateArguments()
    {
        var info = new AppInfo(AssemblyExtensionsTests.CreateAssembly(null));

        Should.Throw<ArgumentOutOfRangeException>(() => info.GetVersion(0));
        Should.Throw<ArgumentOutOfRangeException>(() => info.GetVersion(5));
        Should.Throw<ArgumentNullException>(() => new AppInfo(null!));
    }

    [Fact]
    public void FromEntryAssembly_UsesTheExecutable()
    {
        var info = AppInfo.FromEntryAssembly();

        info.Assembly.ShouldBe(Assembly.GetEntryAssembly());
    }
}
