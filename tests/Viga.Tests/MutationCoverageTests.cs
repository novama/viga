using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Text.Json;
using System.Xml;
using Viga.Collections;
using Viga.Diagnostics;
using Viga.Reflection;
using Viga.Reflection.Objects;
using Viga.Text;
using Viga.Time;

namespace Viga.Tests;

// Behaviors pinned by manual mutation testing: each test fails when a plausible one-line bug (a flipped
// comparison, a missing guard, a wrong offset) is introduced in the member it covers.
public class MutationCoverageTests
{
    private static readonly string Emoji = char.ConvertFromUtf32(0x1F600);

    private static readonly JsonSerializerOptions NoDuplicates = new() { AllowDuplicateProperties = false };

    // ---- StringExtensions ----

    [Fact]
    public void ExtractDigits_KeepsOnlyAsciiDigits()
    {
        "1٢３".ExtractDigits().ShouldBe("1");
    }

    [Fact]
    public void ParseAsBoolean_RejectsANullWordListForEveryValue()
    {
        Should.Throw<ArgumentNullException>(() => "1".ParseAsBoolean(null!));
    }

    [Fact]
    public void SplitIntoSegments_KeepsASurrogatePairWhole_WithSizeOne()
    {
        (Emoji + "a").SplitIntoSegments(1).ShouldBe([Emoji, "a"]);
    }

    [Fact]
    public void RankByPreferredWords_IgnoresEmptyWords()
    {
        "Report".RankByPreferredWords(["", "port"]).ShouldBe(1);
    }

    [Fact]
    public void ParseUnicodeEscape_TrimsWhiteSpace()
    {
        " \\u0041 ".ParseUnicodeEscape().ShouldBe('A');
    }

    [Fact]
    public void NegativeLengths_ThrowEvenForEmptyStrings()
    {
        Should.Throw<ArgumentOutOfRangeException>(() => "".TruncateLeft(-1));
        Should.Throw<ArgumentOutOfRangeException>(() => "".CenterText(-1));
    }

    [Fact]
    public void CenterText_PadsInnerBlankLinesAndSplitsOnCrLf()
    {
        var nl = Environment.NewLine;
        "a\n\nb".CenterText(3).ShouldBe(" a " + nl + "   " + nl + " b ");
        "a\r\nb".CenterText(3).ShouldBe(" a " + nl + " b ");
    }

    [Fact]
    public void EnsureStart_IsCaseSensitive()
    {
        "Path".EnsureStart("p").ShouldBe("pPath");
    }

    [Fact]
    public void IndexOfRepeatedChar_Edges()
    {
        "aa".IndexOfRepeatedChar(-1).ShouldBe(-1);
        "aab".IndexOfRepeatedChar().ShouldBe(0);
        "a\0\0".IndexOfRepeatedChar('\0').ShouldBe(-1);
    }

    [Fact]
    public void TruncateWithEllipsisInMiddle_KeepsAStringOfExactlyTheLength()
    {
        "abcde".TruncateWithEllipsisInMiddle(5).ShouldBe("abcde");
    }

    [Fact]
    public void NormalizeUri_LeavesAFragmentWithoutQueryAsIs()
    {
        "https://a.com//x#a//b".NormalizeUri().ShouldBe("https://a.com/x#a//b");
    }

    [Fact]
    public void NullArguments_ThrowArgumentNullException()
    {
        Should.Throw<ArgumentNullException>(() => "QQ==".Base64Decode(null!));
        Should.Throw<ArgumentNullException>(() => ((string)null!).ParseUnicodeEscape());
    }

    [Fact]
    public void IsUrlValid_AcceptsAnIPv4HostAfterUserInfo()
    {
        "http://user@127.0.0.1/".IsUrlValid().ShouldBeTrue();
    }

    // ---- ArrayExtensions / ListExtensions ----

    [Fact]
    public void Combine_UsesTheOtherOffset()
    {
        new[] { 1, 2, 3 }.Combine(0, 1, [4, 5, 6], 1, 2).ShouldBe([1, 5, 6]);
    }

    [Fact]
    public void CompareTo_UsesBothOffsetsAndValidatesTheSourceRange()
    {
        new[] { 2, 3 }.CompareTo(0, [9, 2, 3], 1, 2).ShouldBe(0);
        Should.Throw<ArgumentOutOfRangeException>(() => new[] { 1, 2 }.CompareTo(2, [1, 2, 3], 0, 1))
            .ParamName.ShouldBe("count");
    }

    [Fact]
    public void GetRange_NamesCountWhenTheRangeIsTooLong()
    {
        IList<int> list = new Collection<int> { 1, 2, 3 };

        Should.Throw<ArgumentOutOfRangeException>(() => list.GetRange(1, 3)).ParamName.ShouldBe("count");
    }

    [Fact]
    public void LoadDelimitedString_TrimsEachPart()
    {
        var words = new List<string>();

        words.LoadDelimitedString(" a | b ", text => text);

        words.ShouldBe(["a", "b"]);
    }

    // ---- DateTimeExtensions / DateRangeJsonConverter ----

    [Fact]
    public void FirstDayOfWeekInTheMonth_InAMonthThatStartsMidweek()
    {
        // April 2026 starts on a Wednesday.
        new DateTime(2026, 4, 15).FirstDayOfWeekInTheMonth(DayOfWeek.Monday).ShouldBe(new DateTime(2026, 4, 6));
    }

    [Fact]
    public void NthDayOfWeekInTheMonth_CanBeTheLastDayOfTheMonth()
    {
        new DateTime(2026, 2, 15).NthDayOfWeekInTheMonth(DayOfWeek.Saturday, 3).ShouldBe(new DateTime(2026, 2, 28));
    }

    [Fact]
    public void DateRangeJson_IsCaseSensitiveByDefault()
    {
        const string lowerCase = """{"start":"2026-01-01T00:00:00","end":"2026-01-02T00:00:00","endKind":"Exclusive"}""";

        Should.Throw<JsonException>(() => JsonSerializer.Deserialize<DateRange>(lowerCase));
    }

    [Fact]
    public void DateRangeJson_RejectsADuplicateEnd()
    {
        const string duplicate = """{"Start":"2026-01-01T00:00:00","End":"2026-01-02T00:00:00","End":"2026-01-03T00:00:00","EndKind":"Exclusive"}""";

        Should.Throw<JsonException>(() => JsonSerializer.Deserialize<DateRange>(duplicate, NoDuplicates));
    }

    // ---- ExceptionExtensions ----

    [Fact]
    public void GetFullMessage_SkipsWhiteSpaceMessages()
    {
        new InvalidOperationException("outer", new InvalidOperationException(" ")).GetFullMessage().ShouldBe("outer");
    }

    [Fact]
    public void GetDetailedMessage_OmitsEmptySections()
    {
        var text = new AggregateException("none").GetDetailedMessage();

        text.ShouldNotContain("inner exception(s)");
        text.ShouldNotContain("Stack Trace:");
    }

    [Fact]
    public void ContainsException_ChecksTheOutermostException()
    {
        new TimeoutException("alone").ContainsException<TimeoutException>().ShouldBeTrue();
    }

    [Fact]
    public void TryFindException_ReturnsTheOutermostMatch()
    {
        var chain = new InvalidOperationException("outer", new InvalidOperationException("inner"));

        chain.TryFindException<InvalidOperationException>(out var found).ShouldBeTrue();
        found.Message.ShouldBe("outer");
    }

    // ---- EnumExtensions / ObjectExtensions ----

    [Fact]
    public void GetDescription_IgnoresABlankDescription()
    {
        GapEnum.Blank.GetDescription().ShouldBe("Blank");
    }

    [Fact]
    public void GetAttribute_ReturnsNullForAnUndefinedValue()
    {
        ((GapEnum)42).GetAttribute<DescriptionAttribute>().ShouldBeNull();
    }

    [Fact]
    public void ParseEnumFromName_AcceptsNoFlagsAndRejectsUndefinedBits()
    {
        "0".ParseEnumFromName<GapFlags>().ShouldBe(GapFlags.None);
        "5".ParseEnumFromName<GapFlags>().ShouldBeNull();
    }

    [Fact]
    public void ParseEnumFromName_HandlesTheHighBitOfAnUnsignedFlagsEnum()
    {
        "High".ParseEnumFromName<GapWideFlags>().ShouldBe(GapWideFlags.High);
    }

    [Fact]
    public void IsPropertyEqualTo_DoesNotCallTheGetterForAValueOfAnotherType()
    {
        new GapThrowing().IsPropertyEqualTo(nameof(GapThrowing.Value), "1").ShouldBeFalse();
    }

    [Fact]
    public void GetEnumValueOrDefault_RejectsADefaultOfAnotherEnum()
    {
        object value = 99;

        Should.Throw<ArgumentException>(() => value.GetEnumValueOrDefault(typeof(GapEnum), DayOfWeek.Monday));
    }

    [Fact]
    public void GetEnumValueOrDefault_TreatsAConstantOfAnotherEnumAsUndefined()
    {
        object value = DayOfWeek.Monday;

        value.GetEnumValueOrDefault<GapEnum>().ShouldBe(GapEnum.Blank);
    }

    [Fact]
    public void GetEnumValueOrDefault_TreatsANumberOutsideTheUnderlyingTypeAsUndefined()
    {
        object value = long.MaxValue;

        value.GetEnumValueOrDefault<GapEnum>().ShouldBe(GapEnum.Blank);
    }

    // ---- AssemblyExtensions ----

    [Fact]
    public void GetEmbeddedXml_RejectsADtdWithoutEntityReferences()
    {
        Should.Throw<XmlException>(() =>
            typeof(MutationCoverageTests).Assembly.GetEmbeddedXml("Reflection.Resources.dtd-only.xml"));
    }

    // ---- ProcessExtensions ----

    [Fact]
    public void RunAsync_RejectsANulInTheFileName()
    {
        Should.Throw<ArgumentException>(() => { _ = Process.RunAsync("dotnet\0garbage", []); })
            .ParamName.ShouldBe("fileName");
    }

    [Fact]
    public void RunAsync_RejectsAWhiteSpaceFileNameInStartInfo()
    {
        Should.Throw<ArgumentException>(() => { _ = Process.RunAsync(new ProcessStartInfo("  ")); })
            .ParamName.ShouldBe("startInfo");
    }

    [Fact]
    public async Task RunAsync_ThrowsCancellationBeforeStartingTheProgram()
    {
        using var canceled = new CancellationTokenSource();
        await canceled.CancelAsync();

        await Should.ThrowAsync<OperationCanceledException>(() =>
            Process.RunAsync("no-such-program-viga", [], canceled.Token));
    }

    [Fact]
    public async Task RunAsync_DoesNotApplyTheCmdRulesToOtherPrograms()
    {
        await Should.ThrowAsync<Win32Exception>(() => Process.RunAsync("no-such-program-viga", ["a&b"]));
    }

    [Fact]
    public void RunAsync_RejectsDelayedExpansionForCmd()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "cmd.exe exists only on Windows.");

        Should.Throw<ArgumentException>(() => { _ = Process.RunAsync("cmd.exe", ["/d", "/c", "echo", "!PATH!"]); });
    }

    [Fact]
    public async Task RunAsync_CapturesNothingWithShellExecute()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "The shell check uses a Windows file association.");

        var missing = new ProcessStartInfo(Path.Combine(Path.GetTempPath(), "no-such-file.viga-test"))
        {
            UseShellExecute = true,
        };

        await Should.ThrowAsync<Win32Exception>(() => Process.RunAsync(missing));
    }

    [Fact]
    public async Task RunAsync_CancellationKillsTheProcessTree()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Uses cmd.exe redirection to hold a file open.");

        var path = Path.Combine(Path.GetTempPath(), $"viga-kill-{Guid.NewGuid():N}.txt");
        var startInfo = new ProcessStartInfo("cmd.exe", $"/d /c ping -n 30 127.0.0.1 > \"{path}\"");
        using var cancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(800));

        await Should.ThrowAsync<OperationCanceledException>(() => Process.RunAsync(startInfo, cancellation.Token));

        // ping keeps the redirected file open until it is killed.
        var released = false;
        for (var attempt = 0; attempt < 50 && !released; attempt++)
        {
            try
            {
                File.Delete(path);
                released = true;
            }
            catch (IOException)
            {
                await Task.Delay(100, TestContext.Current.CancellationToken);
            }
        }

        released.ShouldBeTrue();
    }

    private enum GapEnum
    {
        [Description(" ")]
        Blank = 1,

        Other = 2,
    }

    [Flags]
    private enum GapFlags
    {
        None = 0,
        Read = 1,
        Write = 2,
    }

    [Flags]
    private enum GapWideFlags : ulong
    {
        Low = 1,
        High = 1UL << 63,
    }

    private sealed class GapThrowing
    {
        public int Value => throw new InvalidOperationException($"Broken getter on {GetType().Name}.");
    }
}

public class MutationCoverageMoreTests
{
    [Fact]
    public void GetDouble_SpreadsOverTheWidestRange()
    {
        var values = Enumerable.Range(0, 400).Select(_ => Viga.Security.RandomGenerator.GetDouble(double.MinValue, double.MaxValue)).ToList();

        values.ShouldContain(value => value < 0);
        values.ShouldContain(value => value > 0);
    }

    [Fact]
    public void Shuffle_CanLeaveTheOrderUnchanged()
    {
        var orders = new HashSet<string>();
        for (var i = 0; i < 200; i++)
        {
            IList<int> list = new List<int> { 0, 1 };
            Viga.Security.RandomGenerator.Shuffle(list);
            orders.Add(string.Join(",", list));
        }

        orders.Count.ShouldBe(2);
    }

    [Fact]
    public void OperationError_RejectsANullMessage()
    {
        Should.Throw<ArgumentNullException>(() => new OperationError("code", null!)).ParamName.ShouldBe("Message");
    }

    [Fact]
    public void NotGreaterThan_KeepsAValueEqualToTheMaximum()
    {
        Viga.Comparisons.ValueExtensions.NotGreaterThan(10, 10, 99).ShouldBe(10);
    }

    [Fact]
    public void IsNumeric_AcceptsPlusAndNonAsciiDecimalDigits()
    {
        '+'.IsNumeric().ShouldBeTrue();
        '٣'.IsNumeric().ShouldBeTrue();
    }

    [Fact]
    public void ToYesNo_RejectsANullNoText()
    {
        Should.Throw<ArgumentNullException>(() => true.ToYesNo("Sí", null!));
    }

    [Fact]
    public void ReadStructure_RejectsANullReader()
    {
        Should.Throw<ArgumentNullException>(() => Viga.Interop.BinaryReaderExtensions.ReadStructure<int>(null!));
    }

    [Fact]
    public void TryGetAttribute_FindsAttributesInheritedFromABaseClass()
    {
        typeof(GapDerived).TryGetAttribute(out DescriptionAttribute? typed).ShouldBeTrue();
        typed!.Description.ShouldBe("base");
        typeof(GapDerived).TryGetAttributes(typeof(DescriptionAttribute), out var untyped).ShouldBeTrue();
        untyped!.Length.ShouldBe(1);
    }

    [Fact]
    public void TypeRelationships_RejectTheWrongKindOfType()
    {
        typeof(List<int>).IsConcreteSubclassOf<IEnumerable<int>>().ShouldBeFalse();
        typeof(List<int>).ExtendsInterface<IEnumerable<int>>().ShouldBeFalse();
        typeof(ArgumentException).ImplementsInterface<Exception>().ShouldBeFalse();
    }

    [Fact]
    public void TryLoadAllReferences_VisitsEachReferenceOnce()
    {
        var assembly = typeof(MutationCoverageMoreTests).Assembly;
        assembly.TryLoadAllReferences().ShouldBeTrue();

        var watch = Stopwatch.StartNew();
        assembly.TryLoadAllReferences().ShouldBeTrue();
        watch.Elapsed.ShouldBeLessThan(TimeSpan.FromSeconds(1));
    }

    [Description("base")]
    private class GapBase;

    private sealed class GapDerived : GapBase;
}
