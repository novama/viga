using System.ComponentModel;
using System.Reflection;
using Viga.Reflection;

namespace Viga.Tests.Reflection;

public class ReflectionExtensionsTests
{
    [Fact]
    public void TryGetAttribute_ReturnsAttributeFromMember()
    {
        var property = typeof(Sample).GetProperty(nameof(Sample.Name))!;

        property.TryGetAttribute(out DescriptionAttribute? attribute).ShouldBeTrue();
        attribute!.Description.ShouldBe("The name");
    }

    [Fact]
    public void TryGetAttribute_MissingAttribute_ReturnsFalseAndNull()
    {
        var property = typeof(Sample).GetProperty(nameof(Sample.Count))!;

        property.TryGetAttribute(out DescriptionAttribute? attribute).ShouldBeFalse();
        attribute.ShouldBeNull();
    }

    [Fact]
    public void TryGetAttributes_ByType_ReturnsAll()
    {
        MemberInfo type = typeof(Sample);

        type.TryGetAttributes(typeof(TagAttribute), out var attributes).ShouldBeTrue();
        attributes!.Length.ShouldBe(2);
    }

    [Fact]
    public void TryGetAttributes_Generic_ReturnsAllOrNull()
    {
        var type = typeof(Sample);

        type.TryGetAttributes(out TagAttribute[]? tags).ShouldBeTrue();
        tags.ShouldNotBeNull();
        tags.Length.ShouldBe(2);
        type.TryGetAttributes(out ObsoleteAttribute[]? missing).ShouldBeFalse();
        missing.ShouldBeNull();
    }

    [Fact]
    public void TryGetAttribute_ByType_ReturnsTheAttribute()
    {
        typeof(Sample).TryGetAttribute(typeof(DescriptionAttribute), out var attribute).ShouldBeTrue();
        attribute.ShouldBeOfType<DescriptionAttribute>().Description.ShouldBe("sample type");
        typeof(Sample).TryGetAttribute(typeof(ObsoleteAttribute), out var missing).ShouldBeFalse();
        missing.ShouldBeNull();
    }

    [Fact]
    public void TryGetAttribute_WithNonAttributeType_Throws()
    {
        MemberInfo type = typeof(Sample);

        Should.Throw<ArgumentException>(() => type.TryGetAttribute(typeof(string), out _));
    }

    [Fact]
    public void TypeRelationships_AreDetected()
    {
        typeof(ConcreteShape).IsConcreteSubclassOf<Shape>().ShouldBeTrue();
        typeof(Shape).IsConcreteSubclassOf<Shape>().ShouldBeFalse();
        typeof(IList<int>).ExtendsInterface<IEnumerable<int>>().ShouldBeTrue();
        typeof(List<int>).ImplementsInterface<IEnumerable<int>>().ShouldBeTrue();
        typeof(IEnumerable<int>).ImplementsInterface<IEnumerable<int>>().ShouldBeFalse();
    }

    [Fact]
    public void IsOpenGenericInterface_DistinguishesOpenAndClosed()
    {
        typeof(IEnumerable<>).IsOpenGenericInterface().ShouldBeTrue();
        typeof(IEnumerable<int>).IsOpenGenericInterface().ShouldBeFalse();
    }

    [Tag("first")]
    [Tag("second")]
    [Description("sample type")]
    private sealed class Sample
    {
        [Description("The name")]
        public string Name { get; } = "alpha";

        public int Count { get; } = 3;
    }

    [AttributeUsage(AttributeTargets.All, AllowMultiple = true)]
    private sealed class TagAttribute(string name) : Attribute
    {
        public string Name { get; } = name;
    }

    private abstract class Shape;

    private sealed class ConcreteShape : Shape;
}
