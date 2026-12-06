using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Text;
using Viga.Collections;
using Viga.Diagnostics;
using Viga.Reflection;
using Viga.Reflection.Objects;
using Viga.Text;
using Viga.Time;

namespace Viga.Tests;

// Contracts checked across areas: documented exceptions, parameter names in ArgumentException, and the
// Try pattern. Found by the fourth pre-release review, which compared every member with its documentation.
public class ContractTests
{
    private static readonly string Emoji = char.ConvertFromUtf32(0x1F600);

    private enum Empty;

    [Fact]
    public void TryGetAttribute_ReturnsTheFirstOfSeveralAttributes()
    {
        typeof(Tagged).TryGetAttribute<TagAttribute>(out var attribute).ShouldBeTrue();
        attribute!.Name.ShouldBeOneOf("first", "second");

        typeof(Tagged).TryGetAttribute(typeof(TagAttribute), out var untyped).ShouldBeTrue();
        untyped.ShouldBeOfType<TagAttribute>();
    }

    [Fact]
    public void TextCuts_NeverSplitASurrogatePair()
    {
        var text = "a" + Emoji + "b";

        foreach (var segment in text.SplitIntoSegments(2))
        {
            segment.EnumerateRunes().ShouldNotContain(Rune.ReplacementChar);
        }

        string.Concat(text.SplitIntoSegments(2)).ShouldBe(text);
        ("a" + Emoji).CenterText(2).EnumerateRunes().ShouldNotContain(Rune.ReplacementChar);
        text.AddRandomHexText(4).EnumerateRunes().ShouldNotContain(Rune.ReplacementChar);
    }

    [Fact]
    public void RemoveSpecialCharacters_AcceptsLoneSurrogates()
    {
        "ab\uD800c".RemoveSpecialCharacters().ShouldBe("abc");
    }

    [Fact]
    public void ArgumentExceptions_NameTheMembersOwnParameters()
    {
        int[] array = [1, 2, 3, 4, 5];

        Should.Throw<ArgumentOutOfRangeException>(() => array.Combine(0, 1, array, -1, 1)).ParamName.ShouldBe("otherOffset");
        Should.Throw<ArgumentOutOfRangeException>(() => array.CompareTo(0, array, 0, 9)).ParamName.ShouldBe("count");
        Should.Throw<ArgumentOutOfRangeException>(() => new Collection<int> { 1 }.GetRange(5, 0)).ParamName.ShouldBe("index");
        Should.Throw<ArgumentOutOfRangeException>(() => new DateTime(1, 1, 2).GetPastDateRange(5)).ParamName.ShouldBe("daysBefore");
        Should.Throw<ArgumentOutOfRangeException>(() => DateTime.MaxValue.GetFutureDateRange(5)).ParamName.ShouldBe("daysAfter");
        Should.Throw<ArgumentOutOfRangeException>(() =>
            TimeProvider.System.EveryDayOfWeekInRange(int.MaxValue, [DayOfWeek.Monday])).ParamName.ShouldBe("dayCount");
        Should.Throw<ArgumentException>(() => 5.GetEnumValueOrDefault<Empty>()).ParamName.ShouldBeNull();
    }

    [Fact]
    public async Task RunAsync_ValidatesBeforeStartingAndNamesTheArgument()
    {
        // Thrown synchronously, before a task exists (Action lambdas, so Shouldly does not await a task).
        Should.Throw<ArgumentNullException>(() => { _ = Process.RunAsync((ProcessStartInfo)null!); });
        Should.Throw<ArgumentNullException>(() => { _ = Process.RunAsync("dotnet", [null!]); })
            .ParamName.ShouldBe("arguments");
        Should.Throw<ArgumentException>(() => { _ = Process.RunAsync(new ProcessStartInfo()); })
            .ParamName.ShouldBe("startInfo");

        if (OperatingSystem.IsWindows())
        {
            Should.Throw<ArgumentException>(() => { _ = Process.RunAsync("cmd.exe", ["/d", "/c", "echo a&b"]); })
                .ParamName.ShouldBe("arguments");
        }

        using var canceled = new CancellationTokenSource();
        await canceled.CancelAsync();
        var watch = Stopwatch.StartNew();
        await Should.ThrowAsync<OperationCanceledException>(() => Process.RunAsync("dotnet", ["--version"], canceled.Token));
        watch.ElapsedMilliseconds.ShouldBeLessThan(500);
    }

    [Fact]
    public void DayOfWeekArguments_MustBeDefined()
    {
        var date = new DateTime(2026, 2, 10);

        Should.Throw<ArgumentOutOfRangeException>(() => date.FirstDayOfWeekInTheMonth((DayOfWeek)(-10)));
        Should.Throw<ArgumentOutOfRangeException>(() => date.LastDayOfWeekInTheMonth((DayOfWeek)7));
        Should.Throw<ArgumentOutOfRangeException>(() => date.NthDayOfWeekInTheMonth((DayOfWeek)9, 0));
    }

    [Fact]
    public void EveryDayOfWeekInRange_KeepsTheKindOfTheReceiver()
    {
        var utc = new DateTime(2026, 2, 10, 0, 0, 0, DateTimeKind.Utc);
        var local = new DateTime(2026, 2, 1, 0, 0, 0, DateTimeKind.Local);

        utc.EveryDayOfWeekInRange(local, [DayOfWeek.Monday]).ShouldAllBe(day => day.Kind == DateTimeKind.Utc);
    }

    [Fact]
    public void LoadDelimitedString_RejectsAnEmptyListOfDelimiters()
    {
        Should.Throw<ArgumentException>(() => new List<string>().LoadDelimitedString("a b,c", [], text => text))
            .ParamName.ShouldBe("delimiters");
    }

    [Fact]
    public void UpdateRange_RejectsReadOnlyListsEvenWithNoItems()
    {
        Should.Throw<NotSupportedException>(() => new ReadOnlyCollection<int>([1]).UpdateRange(0, []));
    }

    [Fact]
    public void DetectFileEncoding_RejectsWhiteSpacePaths()
    {
        Should.Throw<ArgumentException>(() => TextEncodings.DetectFileEncoding("   ")).ParamName.ShouldBe("filePath");
    }

    [Fact]
    public void ProcessRunResult_RejectsNullOutput()
    {
        Should.Throw<ArgumentNullException>(() => new ProcessRunResult(0, null!, string.Empty));
        Should.Throw<ArgumentNullException>(() => new ProcessRunResult(0, string.Empty, null!));
    }

    [Fact]
    public void RunAsync_RejectsNulCharactersAndExtensionlessShellNames()
    {
        // A NUL ends the Windows command line, silently dropping every later argument.
        Should.Throw<ArgumentException>(() => { _ = Process.RunAsync("dotnet", ["a\0b", "--dry-run"]); })
            .ParamName.ShouldBe("arguments");

        if (OperatingSystem.IsWindows())
        {
            // The shell resolves "build" to build.bat through PATHEXT.
            var startInfo = new ProcessStartInfo(@"C:\tools\build") { UseShellExecute = true };
            startInfo.ArgumentList.Add("x&echo.INJECTED");
            Should.Throw<ArgumentException>(() => { _ = Process.RunAsync(startInfo); });
        }
    }

    [Fact]
    public void GetAttribute_OnEnumConstants_ReturnsTheFirstOfSeveral()
    {
        Labels.Two.GetAttribute<TagAttribute>().ShouldNotBeNull();
    }

    [Fact]
    public void AddRange_CanAddAListToItself()
    {
        IList<int> items = new Collection<int> { 1, 2 };

        items.AddRange(items);

        items.ShouldBe([1, 2, 1, 2]);
    }

    [Theory]
    [InlineData("A\u2102")]
    [InlineData("A\u03D2b")]
    public void SnakeCase_IsIdempotentForLettersWithoutALowerCaseForm(string value)
    {
        var once = value.ToSnakeCase();

        once.ToSnakeCase().ShouldBe(once);
    }

    [Fact]
    public void OperationError_RejectsNullWithArgumentNullException()
    {
        Should.Throw<ArgumentNullException>(() => new OperationError(null!, "message")).ParamName.ShouldBe("Code");
        Should.Throw<ArgumentException>(() => new OperationError(" ", "message")).ParamName.ShouldBe("Code");
    }

    [Fact]
    public void GetEmbeddedResource_HandlesDynamicAssembliesAndNulNames()
    {
        var dynamic = System.Reflection.Emit.AssemblyBuilder.DefineDynamicAssembly(
            new System.Reflection.AssemblyName("Viga.Dynamic"), System.Reflection.Emit.AssemblyBuilderAccess.Run);

        dynamic.GetEmbeddedResource("any.txt").ShouldBeNull();
        Should.Throw<ArgumentException>(() => typeof(ContractTests).Assembly.GetEmbeddedResource("\0x"))
            .ParamName.ShouldBe("resourceName");
    }

    [Fact]
    public void TryGetAttribute_ByType_FindsAttributesInheritedOnOverriddenProperties()
    {
        var property = typeof(DerivedWithProperty).GetProperty(nameof(DerivedWithProperty.Value))!;

        property.TryGetAttribute(typeof(TagAttribute), out var attribute).ShouldBeTrue();
        ((TagAttribute)attribute!).Name.ShouldBe("base");
        property.TryGetAttributes(typeof(TagAttribute), out var attributes).ShouldBeTrue();
        attributes!.Length.ShouldBe(1);
    }

    [Fact]
    public void AddRange_CanAddALazyViewOfAList()
    {
        IList<int> items = new List<int> { 1, 2 };

        items.AddRange(items.Where(item => item > 0));

        items.ShouldBe([1, 2, 1, 2]);
    }

    [Fact]
    public void ProcessRunResult_RejectsNullOutputInWithExpressions()
    {
        var result = new ProcessRunResult(0, "out", "err");

        Should.Throw<ArgumentNullException>(() => result with { StandardOutput = null! });
        Should.Throw<ArgumentNullException>(() => result with { StandardError = null! });
    }

    [Fact]
    public void RunAsync_RejectsNulAndWhiteSpaceFileNamesInBothOverloads()
    {
        var startInfo = new ProcessStartInfo("dotnet\0garbage");
        Should.Throw<ArgumentException>(() => { _ = Process.RunAsync(startInfo); }).ParamName.ShouldBe("startInfo");
        Should.Throw<ArgumentException>(() => { _ = Process.RunAsync(" ", []); }).ParamName.ShouldBe("fileName");
    }
    private enum Labels
    {
        [Tag("a")]
        [Tag("b")]
        Two,
    }

    private class BaseWithProperty
    {
        [Tag("base")]
        public virtual int Value { get; set; }
    }

    private sealed class DerivedWithProperty : BaseWithProperty
    {
        public override int Value { get; set; }
    }

    [Tag("first")]
    [Tag("second")]
    private sealed class Tagged;

    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Field | AttributeTargets.Property, AllowMultiple = true, Inherited = true)]
    private sealed class TagAttribute(string name) : Attribute
    {
        public string Name { get; } = name;
    }
}
