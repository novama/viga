namespace Viga.Tests;

public class OperationResultTests
{
    private static readonly OperationError SampleError = new("sample.failed", "Sample failure.");

    [Fact]
    public void Success_ReturnsSuccessfulResultWithoutErrors()
    {
        var result = OperationResult.Success();

        result.IsSuccess.ShouldBeTrue();
        result.IsFailure.ShouldBeFalse();
        result.Errors.ShouldBeEmpty();
    }

    [Fact]
    public void Failure_WithErrors_ReturnsFailedResultWithThoseErrors()
    {
        var other = new OperationError("sample.other", "Other failure.");

        var result = OperationResult.Failure(SampleError, other);

        result.IsFailure.ShouldBeTrue();
        result.Errors.ShouldBe([SampleError, other]);
    }

    [Fact]
    public void Failure_WithoutErrors_Throws()
    {
        Should.Throw<ArgumentException>(() => OperationResult.Failure());
    }

    [Fact]
    public void Failure_WithNullError_Throws()
    {
        Should.Throw<ArgumentNullException>(() => OperationResult.Failure(SampleError, null!));
    }

    [Fact]
    public void GenericSuccess_ExposesValue()
    {
        var result = OperationResult.Success(42);

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBe(42);
    }

    [Fact]
    public void GenericFailure_ValueAccess_Throws()
    {
        var result = OperationResult.Failure<int>(SampleError);

        Should.Throw<InvalidOperationException>(() => result.Value);
    }

    [Theory]
    [InlineData(true, "ok:7")]
    [InlineData(false, "fail:sample.failed")]
    public void Match_RunsTheHandlerForTheOutcome(bool succeed, string expected)
    {
        var result = succeed ? OperationResult.Success(7) : OperationResult.Failure<int>(SampleError);

        var text = result.Match(value => $"ok:{value}", errors => $"fail:{errors[0].Code}");

        text.ShouldBe(expected);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void OperationError_WithBlankCode_Throws(string code)
    {
        Should.Throw<ArgumentException>(() => new OperationError(code, "Message."));
    }

    [Fact]
    public void Errors_CannotBeChangedThroughACast()
    {
        var result = OperationResult.Failure(SampleError);

        result.Errors.ShouldNotBeAssignableTo<OperationError[]>();
        Should.Throw<NotSupportedException>(() => ((IList<OperationError>)result.Errors)[0] = SampleError);
    }
}
