using System.ComponentModel;
using Viga.Reflection;

namespace Viga.Tests.Reflection;

public class EnumExtensionsTests
{
    public enum Status
    {
        [Description("Waiting for approval")]
        Pending = 1,

        Approved = 2,

        HTTPError = 3
    }

    private enum Small : byte
    {
        One = 1
    }

    [Flags]
    public enum Access
    {
        None = 0,
        Read = 1,
        Write = 2
    }

    public enum Legacy
    {
        Not_Set = 0
    }

    [Theory]
    [InlineData(Status.Pending, "Waiting for approval")]
    [InlineData(Status.Approved, "Approved")]
    public void GetDescription_UsesAttributeOrName(Status status, string expected)
    {
        status.GetDescription().ShouldBe(expected);
    }

    [Fact]
    public void DescriptionEquals_IgnoresCase()
    {
        Status.Pending.DescriptionEquals("WAITING FOR APPROVAL").ShouldBeTrue();
        Status.Pending.DescriptionEquals("Pending").ShouldBeFalse();
    }

    [Theory]
    [InlineData(Status.Approved, "Approved")]
    [InlineData(Status.HTTPError, "HTTP Error")]
    public void GetFormattedName_SplitsWordsAndKeepsAcronyms(Status status, string expected)
    {
        status.GetFormattedName().ShouldBe(expected);
        Legacy.Not_Set.GetFormattedName().ShouldBe("Not Set");
    }

    [Fact]
    public void GetAttribute_ReturnsAttributeOrNull()
    {
        Status.Pending.GetAttribute<DescriptionAttribute>()!.Description.ShouldBe("Waiting for approval");
        Status.Approved.GetAttribute<DescriptionAttribute>().ShouldBeNull();
    }

    [Fact]
    public void NumericConversions_MatchUnderlyingType()
    {
        Status.Approved.ToInt().ShouldBe(2);
        Small.One.ToByte().ShouldBe((byte)1);
        Should.Throw<InvalidCastException>(() => Status.Approved.ToLong());
    }

    [Theory]
    [InlineData("Waiting for approval", false, Status.Pending)]
    [InlineData("waiting for approval", true, Status.Pending)]
    [InlineData("waiting for approval", false, null)]
    public void ParseEnumFromDescription_MatchesDescriptions(string text, bool ignoreCase, Status? expected)
    {
        text.ParseEnumFromDescription<Status>(ignoreCase).ShouldBe(expected);
    }

    [Theory]
    [InlineData("Approved", false, Status.Approved)]
    [InlineData("approved", true, Status.Approved)]
    [InlineData("approved", false, null)]
    [InlineData("2", false, Status.Approved)]
    [InlineData("99", false, null)]
    [InlineData("Pending, Approved", false, null)]
    public void ParseEnumFromName_ReturnsOnlyDefinedConstants(string text, bool ignoreCase, Status? expected)
    {
        text.ParseEnumFromName<Status>(ignoreCase).ShouldBe(expected);
    }

    [Theory]
    [InlineData("Read, Write", Access.Read | Access.Write)]
    [InlineData("3", Access.Read | Access.Write)]
    [InlineData("4", null)]
    public void ParseEnumFromName_AcceptsCombinationsOfDefinedFlags(string text, Access? expected)
    {
        text.ParseEnumFromName<Access>().ShouldBe(expected);
    }

    [Fact]
    public void GetDescriptions_ListsAllConstants()
    {
        Enum.GetDescriptions<Status>().ShouldBe(["Waiting for approval", "Approved", "HTTPError"]);
        var runtimeType = typeof(Status); // Known only at run time in real callers.
        Enum.GetDescriptions(runtimeType).ShouldBe(["Waiting for approval", "Approved", "HTTPError"]);
    }

    [Fact]
    public void GetFormattedName_KeepsUndefinedNumbersAsTheyAre()
    {
        ((DayOfWeek)(-3)).GetFormattedName().ShouldBe("-3");
        ((Status)42).GetFormattedName().ShouldBe("42");
        (Access.Read | Access.Write).GetFormattedName().ShouldBe("Read, Write");
    }
}
