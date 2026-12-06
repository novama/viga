using Viga.Diagnostics;

namespace Viga.Tests.Diagnostics;

public class ExceptionExtensionsTests
{
    private static InvalidOperationException CreateChain()
    {
        var innermost = new ArgumentException("innermost");
        var middle = new InvalidOperationException("middle", innermost);
        return new InvalidOperationException("outer", middle);
    }

    [Fact]
    public void GetInnermostException_ReturnsDeepestInnerException()
    {
        CreateChain().GetInnermostException().Message.ShouldBe("innermost");
    }

    [Fact]
    public void GetInnermostException_WithoutInner_ReturnsSameException()
    {
        var exception = new InvalidOperationException("alone");

        exception.GetInnermostException().ShouldBeSameAs(exception);
    }

    [Fact]
    public void GetExceptionChain_ReturnsOutermostToInnermost()
    {
        CreateChain().GetExceptionChain().Select(e => e.Message).ShouldBe(["outer", "middle", "innermost"]);
    }

    [Fact]
    public void GetExceptionChain_NullException_ThrowsImmediately()
    {
        Exception? exception = null;

        Should.Throw<ArgumentNullException>(() => exception!.GetExceptionChain());
    }

    [Fact]
    public void GetFullMessage_JoinsMessagesWithSeparator()
    {
        CreateChain().GetFullMessage(" | ").ShouldBe("outer | middle | innermost");
    }

    [Fact]
    public void GetDetailedMessage_IncludesTypesAndAggregateChildren()
    {
        var aggregate = new AggregateException("many", new InvalidOperationException("first"), new FormatException("second"));

        var text = aggregate.GetDetailedMessage();

        text.ShouldContain("Type: System.AggregateException");
        text.ShouldContain("Aggregate Exception with 2 inner exception(s):");
        text.ShouldContain("[2] FormatException: second");
        text.ShouldContain("--- Inner Exception ---");
    }

    [Fact]
    public void ContainsException_FindsTypeAnywhereInChain()
    {
        var chain = CreateChain();

        chain.ContainsException<ArgumentException>().ShouldBeTrue();
        chain.ContainsException<FormatException>().ShouldBeFalse();
    }

    [Fact]
    public void TryFindException_ReturnsFirstMatch()
    {
        CreateChain().TryFindException<ArgumentException>(out var found).ShouldBeTrue();

        found!.Message.ShouldBe("innermost");
    }

    [Fact]
    public void Rethrow_PreservesOriginalStackTrace()
    {
        Exception captured;
        try
        {
            ThrowFromHelper();
            throw new InvalidOperationException("unreachable");
        }
        catch (InvalidOperationException ex)
        {
            captured = ex;
        }

        var rethrown = Should.Throw<InvalidOperationException>(() => captured.Rethrow());

        rethrown.StackTrace.ShouldNotBeNull().ShouldContain(nameof(ThrowFromHelper));
    }

    [Fact]
    public void GetExceptionData_CopiesEntries()
    {
        var exception = new InvalidOperationException("with data");
        exception.Data["orderId"] = 42;

        exception.GetExceptionData().ShouldContainKeyAndValue("orderId", 42);
    }

    [Fact]
    public void IsFatal_DetectsUnrecoverableExceptions()
    {
#pragma warning disable CA2201 // Creating a runtime-reserved exception is the point of this test.
        new OutOfMemoryException().IsFatal().ShouldBeTrue();
#pragma warning restore CA2201
        new InvalidOperationException().IsFatal().ShouldBeFalse();
    }

    private static void ThrowFromHelper()
    {
        throw new InvalidOperationException("from helper");
    }

    [Fact]
    public void AggregateInnerExceptions_AreAllVisited()
    {
        var aggregate = new AggregateException(
            new IOException("io", new FormatException("format")), new TimeoutException("timeout"));

        aggregate.GetExceptionChain().Select(exception => exception.GetType())
            .ShouldBe([typeof(AggregateException), typeof(IOException), typeof(FormatException), typeof(TimeoutException)]);
        aggregate.ContainsException<TimeoutException>().ShouldBeTrue();
        aggregate.TryFindException<FormatException>(out var format).ShouldBeTrue();
        format!.Message.ShouldBe("format");
        aggregate.GetFullMessage().ShouldBe("One or more errors occurred. --> io --> format --> timeout");
        new AggregateException("Batch failed", new IOException("io")).GetFullMessage().ShouldBe("Batch failed --> io");
    }

    [Fact]
    public void GetDetailedMessage_DescribesEveryAggregateChild()
    {
        var text = new AggregateException(new IOException("io"), new TimeoutException("timeout")).GetDetailedMessage();

        text.ShouldContain("Type: System.IO.IOException");
        text.ShouldContain("Type: System.TimeoutException");
    }
}
