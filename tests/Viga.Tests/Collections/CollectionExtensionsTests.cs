using System.Collections.ObjectModel;
using System.Runtime.InteropServices;
using Viga.Collections;
using Viga.Interop;

namespace Viga.Tests.Collections;

public class CollectionExtensionsTests
{
    [Fact]
    public void Merge_FirstWinsByDefaultAndKeepsTheComparer()
    {
        var source = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { ["a"] = 1 };
        var other = new Dictionary<string, int> { ["A"] = 2, ["b"] = 3 };

        var merged = source.Merge(other);

        merged.Count.ShouldBe(2);
        merged["a"].ShouldBe(1);
        merged["B"].ShouldBe(3);
        source.Count.ShouldBe(1);
    }

    [Fact]
    public void Merge_CanOverwriteAndTakesManySources()
    {
        IDictionary<string, int> source = new Dictionary<string, int> { ["a"] = 1 };

        var merged = source.Merge(true, new Dictionary<string, int> { ["a"] = 2 }, [new("a", 3), new("c", 4)]);

        merged["a"].ShouldBe(3);
        merged["c"].ShouldBe(4);
        Should.Throw<ArgumentNullException>(() => source.Merge(new Dictionary<string, int>(), null!));
    }

    [Fact]
    public void GetOrDefault_WorksOnIDictionary()
    {
        IDictionary<string, int> numbers = new Dictionary<string, int> { ["one"] = 1 };

        numbers.GetOrDefault("one").ShouldBe(1);
        numbers.GetOrDefault("two").ShouldBe(0);
        numbers.GetOrDefault("two", key => key.Length).ShouldBe(3);
        numbers.ContainsKey("two").ShouldBeFalse();
    }

    [Fact]
    public void GetOrAdd_AddsOnlyWhenMissing()
    {
        IDictionary<string, int> numbers = new Dictionary<string, int> { ["one"] = 1 };
        var calls = 0;

        numbers.GetOrAdd("one", _ => ++calls).ShouldBe(1);
        numbers.GetOrAdd("two", _ => ++calls).ShouldBe(1);
        numbers.GetOrAdd("three", 3).ShouldBe(3);
        numbers.GetOrAdd("three", 30).ShouldBe(3);
        calls.ShouldBe(1);
        numbers.Count.ShouldBe(3);
    }

    [Fact]
    public void AddOrUpdate_AddsOrUpdates()
    {
        IDictionary<string, int> counts = new Dictionary<string, int>();

        counts.AddOrUpdate("x", 1, (_, current) => current + 1).ShouldBe(1);
        counts.AddOrUpdate("x", 1, (_, current) => current + 1).ShouldBe(2);
        counts.AddOrUpdate("y", key => key.Length, (_, current) => current * 10).ShouldBe(1);
        counts.AddOrUpdate("y", key => key.Length, (_, current) => current * 10).ShouldBe(10);
    }

    [Theory]
    [InlineData(new[] { 1, 2, 2, 3 }, 2)]
    [InlineData(new[] { 5 }, 5)]
    [InlineData(new[] { 1, 2, 3 }, -1)]
    [InlineData(new[] { 3, 3, 4, 4 }, 3)]
    [InlineData(new int[0], -1)]
    public void Majority(int[] values, int expected)
    {
        values.Majority(-1).ShouldBe(expected);
    }

    [Theory]
    [InlineData(new[] { 1, 1, 2, 3, 3 }, 2)]
    [InlineData(new[] { 4, 5 }, 4)]
    [InlineData(new int[0], -1)]
    public void Minority(int[] values, int expected)
    {
        values.Minority(-1).ShouldBe(expected);
    }

    [Fact]
    public void MajorityAndMinority_RejectNull()
    {
        IEnumerable<string>? missing = null;
        Should.Throw<ArgumentNullException>(() => missing!.Majority());
        Should.Throw<ArgumentNullException>(() => missing!.Minority("none"));
    }

    [Fact]
    public void ListRanges_WorkOnAnyIList()
    {
        IList<int> list = new Collection<int> { 1, 2 };

        list.AddRange([3, 4, 5]);
        list.UpdateRange(1, [20, 30]);
        list.ShouldBe([1, 20, 30, 4, 5]);
        list.GetRange(1, 3).ShouldBe([20, 30, 4]);
        list.FindIndex(item => item > 25).ShouldBe(2);
        list.FindIndex(item => item > 99).ShouldBe(-1);
        Should.Throw<ArgumentOutOfRangeException>(() => list.GetRange(3, 3));
    }

    [Fact]
    public void UpdateRange_WritesNothingWhenTheItemsDoNotFit()
    {
        IList<int> list = new Collection<int> { 1, 2 };

        Should.Throw<ArgumentOutOfRangeException>(() => list.UpdateRange(1, [8, 9]));
        Should.Throw<ArgumentOutOfRangeException>(() => list.UpdateRange(3, []));
        list.ShouldBe([1, 2]);

        int[] array = [1, 2, 3];
        array.UpdateRange(1, [8, 9]);
        array.ShouldBe([1, 8, 9]);
    }

    [Fact]
    public void FindIndex_IsNotHiddenByIListIndexOf()
    {
        // IList.IndexOf(object) would take a lambda on an IList<object> and return -1.
        IList<object> items = ["a", 2];

        items.FindIndex(item => item is int).ShouldBe(1);
    }

    [Fact]
    public void LoadDelimitedString_SplitsTrimsAndConverts()
    {
        var numbers = new List<int>();
        numbers.LoadDelimitedString(" 1| 2 |3", int.Parse);
        numbers.LoadDelimitedString("4;5", ';', int.Parse);
        numbers.LoadDelimitedString("6, 7 and 8", [",", "and"], int.Parse);

        numbers.ShouldBe([1, 2, 3, 4, 5, 6, 7, 8]);
        Should.Throw<NotSupportedException>(() => new ReadOnlyCollection<int>([]).LoadDelimitedString("1", int.Parse));
        Should.Throw<NotSupportedException>(() => new int[1].LoadDelimitedString("1", int.Parse));
        Should.Throw<NotSupportedException>(() => ((IList<int>)new int[1]).AddRange([1]));
    }

    [Fact]
    public void Scramble_MatchesNovutils1AndUnscrambles()
    {
        var list = Enumerable.Range(0, 10).ToList();

        list.Scramble(42);
        list.ShouldBe([6, 8, 3, 5, 2, 0, 7, 9, 4, 1]);

        list.Unscramble(42);
        list.ShouldBe(Enumerable.Range(0, 10));
    }

    [Fact]
    public void Scramble_AcceptsArraysButNotReadOnlyLists()
    {
        var array = Enumerable.Range(0, 10).ToArray();

        array.Scramble(42);
        array.ShouldBe([6, 8, 3, 5, 2, 0, 7, 9, 4, 1]);
        array.Unscramble(42);
        array.ShouldBe(Enumerable.Range(0, 10));
        Should.Throw<NotSupportedException>(() => new ReadOnlyCollection<int>([1, 2]).Scramble(42));
    }

    [Fact]
    public void ThrowIfRangeInvalid_NamesTheCallersArguments()
    {
        int[] array = [1, 2, 3];

        Should.NotThrow(() => array.ThrowIfRangeInvalid(3, 0));
        Should.Throw<ArgumentOutOfRangeException>(() => array.ThrowIfRangeInvalid(-1, 1));
        Should.Throw<ArgumentOutOfRangeException>(() => array.ThrowIfRangeInvalid(2, 2));
        Should.Throw<ArgumentOutOfRangeException>(() => array.ThrowIfRangeInvalid(1, int.MaxValue));

        var offset = 4;
        Should.Throw<ArgumentOutOfRangeException>(() => array.ThrowIfRangeInvalid(offset, 0)).ParamName.ShouldBe("offset");
    }

    [Fact]
    public void Copy_ClampsTheLength()
    {
        int[] array = [1, 2, 3, 4];

        array.Copy(1, 2).ShouldBe([2, 3]);
        array.Copy(2, 10).ShouldBe([3, 4]);
        array.Copy(4, 1).ShouldBeEmpty();
        Should.Throw<ArgumentOutOfRangeException>(() => array.Copy(5, 1));
    }

    [Fact]
    public void Combine_WorksForAnyElementType()
    {
        string[] first = ["a"];

        first.Combine(["b", "c"], [], ["d"]).ShouldBe(["a", "b", "c", "d"]);
        first.Combine().ShouldBe(["a"]);
        new[] { 1, 2, 3 }.Combine(1, 2, [4, 5, 6], 0, 1).ShouldBe([2, 3, 4]);


        Should.Throw<ArgumentNullException>(() => first.Combine(["b"], null!));
    }

    [Fact]
    public void IndexOfSequence_ReturnsIndexInWholeArray()
    {
        byte[] data = [0, 1, 2, 0, 1, 2];
        byte[] oneTwo = [1, 2];
        byte[] twoZeroOne = [2, 0, 1];

        data.IndexOfSequence(oneTwo).ShouldBe(1);
        data.IndexOfSequence(oneTwo, 2).ShouldBe(4);
        data.IndexOfSequence(oneTwo, 2, 3).ShouldBe(-1);
        data.IndexOfSequence(twoZeroOne).ShouldBe(2);
        Should.Throw<ArgumentException>(() => data.IndexOfSequence(Array.Empty<byte>()));
    }

    [Fact]
    public void CompareTo_ComparesNullThenLengthThenElements()
    {
        int[]? missing = null;

        missing.CompareTo(null).ShouldBe(0);
        missing.CompareTo([1]).ShouldBeLessThan(0);
        new[] { 9 }.CompareTo([1, 1]).ShouldBeLessThan(0);
        new[] { 1, 3 }.CompareTo([1, 2]).ShouldBeGreaterThan(0);
        new[] { 1, 2, 3 }.CompareTo(1, [0, 2, 3], 1, 2).ShouldBe(0);
    }

    [Fact]
    public void CompareTo_SortsNullElementsFirst()
    {
        string[] withNull = [null!];

        withNull.CompareTo(["a"]).ShouldBeLessThan(0);
        new[] { "a" }.CompareTo(withNull).ShouldBeGreaterThan(0);
    }

    [Fact]
    public void CompareTo_CanIgnoreOrder()
    {
        new[] { 2, 1 }.CompareTo([1, 2], false).ShouldBe(0);
        new[] { 2, 1 }.CompareTo([1, 2], true).ShouldBeGreaterThan(0);
        new[] { "b", "a" }.CompareTo(["a", "b"], false).ShouldBe(0);
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    private struct Header
    {
        public short Version;
        public int Length;
    }

    [Fact]
    public void ReadStructure_CopiesUnmanagedLayouts()
    {
        byte[] bytes = [2, 0, 10, 0, 0, 0, 0xFF];

        using var reader = new BinaryReader(new MemoryStream(bytes));
        var header = reader.ReadStructure<Header>();
        header.Version.ShouldBe((short)2);
        header.Length.ShouldBe(10);
        Should.Throw<EndOfStreamException>(() => reader.ReadStructure<Header>());
    }

    [Fact]
    public void UpdateRange_ReadsAllItemsBeforeWriting()
    {
        var list = new List<int> { 1, 2, 3, 4 };
        list.UpdateRange(1, list.Take(3));
        list.ShouldBe([1, 1, 2, 3]);

        list.UpdateRange(0, list);
        list.ShouldBe([1, 1, 2, 3]);
    }

    [Fact]
    public void CompareTo_AcceptsArraysOfNullableReferences()
    {
        string?[] withNull = [null];

        withNull.CompareTo(["a"]).ShouldBeLessThan(0);
    }
}
