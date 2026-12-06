using System.Reflection;
using Viga.Reflection.Objects;
using Status = Viga.Tests.Reflection.EnumExtensionsTests.Status;

namespace Viga.Tests.Reflection.Objects;

public class ObjectExtensionsTests
{
    private enum Empty;

    [Theory]
    [InlineData(nameof(Sample.Name), "alpha", true)]
    [InlineData(nameof(Sample.Name), "beta", false)]
    [InlineData(nameof(Sample.Count), 3, true)]
    [InlineData(nameof(Sample.Count), "3", false)]
    [InlineData("Missing", "alpha", false)]
    public void IsPropertyEqualTo_ComparesPublicPropertyValue(string property, object value, bool expected)
    {
        new Sample().IsPropertyEqualTo(property, value).ShouldBe(expected);
    }

    [Fact]
    public void IsPropertyEqualTo_WorksWithStructsHiddenPropertiesAndIndexers()
    {
        new Point { X = 1 }.IsPropertyEqualTo(nameof(Point.X), 1).ShouldBeTrue();
        new Derived().IsPropertyEqualTo(nameof(Derived.Name), "derived").ShouldBeTrue();
        new List<int> { 1 }.IsPropertyEqualTo("Item", 1).ShouldBeFalse();
        Should.Throw<TargetInvocationException>(() => new Throwing().IsPropertyEqualTo(nameof(Throwing.Value), 1));
    }

    [Theory]
    [InlineData(2, Status.Approved)]
    [InlineData("Approved", Status.Approved)]
    [InlineData(99, Status.Pending)]
    [InlineData("Nope", Status.Pending)]
    [InlineData(2L, Status.Approved)]
    [InlineData(2.0, Status.Pending)]
    public void GetEnumValueOrDefault_ResolvesNamesAndNumbers(object value, Status expected)
    {
        value.GetEnumValueOrDefault<Status>().ShouldBe(expected);
    }

    [Fact]
    public void GetEnumValueOrDefault_WithDefault_ReturnsDefaultWhenUndefined()
    {
        object value = 99;

        value.GetEnumValueOrDefault(Status.HTTPError).ShouldBe(Status.HTTPError);
        var enumType = typeof(Status);
        value.GetEnumValueOrDefault(enumType, Status.Approved).ShouldBe(Status.Approved);
    }

    [Fact]
    public void GetEnumValueOrDefault_ThrowsForNonEnumTypesAndEmptyEnums()
    {
        object value = 1;

        Should.Throw<ArgumentException>(() => value.GetEnumValueOrDefault(typeof(string)));
        Should.Throw<ArgumentException>(() => value.GetEnumValueOrDefault<Empty>());
    }

    private struct Point
    {
        public int X { get; set; }
    }

    private class Sample
    {
        public string Name { get; } = "alpha";

        public int Count { get; } = 3;
    }

    private sealed class Derived : Sample
    {
        public new string Name { get; } = "derived";
    }

    private sealed class Throwing
    {
        public int Value => throw new InvalidOperationException($"Broken getter on {GetType().Name}.");
    }

    [Fact]
    public void IsPropertyEqualTo_UsesWhatCSharpCallersSee()
    {
        new PrivateGetter().IsPropertyEqualTo(nameof(PrivateGetter.Secret), "hidden").ShouldBeFalse();
        new HidesWithPrivate().IsPropertyEqualTo(nameof(Sample.Name), "alpha").ShouldBeTrue();
    }

    [Fact]
    public void GetEnumValueOrDefault_AcceptsNativeIntegersAndChecksTheDefault()
    {
        object native = (nint)2;

        native.GetEnumValueOrDefault<Status>().ShouldBe(Status.Approved);
        Should.Throw<ArgumentException>(() => native.GetEnumValueOrDefault(typeof(Status), "not an enum"));
    }

    private sealed class PrivateGetter
    {
        public string Secret { private get; set; } = "hidden";

        public string Peek() => Secret;
    }

    private sealed class HidesWithPrivate : Sample
    {
        private new string Name { get; } = "private";

        public string Own() => Name;
    }
}
