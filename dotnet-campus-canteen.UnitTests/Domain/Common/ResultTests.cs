using FluentAssertions;
using dotnet_campus_canteen.Domain.Common;

namespace dotnet_campus_canteen.Tests.Domain.Common;

public sealed class ResultTests
{
    [Fact]
    public void Given_SuccessResult_When_ReadingState_Then_HasNoError()
    {
        var result = Result.Success();

        result.IsSuccess.Should().BeTrue();
        result.IsFailure.Should().BeFalse();
        result.Error.Should().BeNull();
    }

    [Fact]
    public void Given_FailureResult_When_ReadingState_Then_HasError()
    {
        var error = new Error("Failure", "Expected failure");

        var result = Result.Failure(error);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(error);
    }

    [Fact]
    public void Given_SuccessResultWithError_When_Constructing_Then_Throws()
    {
        var action = () => new ExposedResult(true, new Error("Invalid", "Invalid"));

        action.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void Given_FailureResultWithoutError_When_Constructing_Then_Throws()
    {
        var action = () => new ExposedResult(false, null);

        action.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void Given_SuccessGenericResult_When_ReadingValue_Then_ReturnsValue()
    {
        var result = Result.Success(42);

        result.Value.Should().Be(42);
    }

    [Fact]
    public void Given_FailureGenericResult_When_ReadingValue_Then_Throws()
    {
        var result = Result.Failure<int>(new Error("Failure", "Expected failure"));

        var action = () => result.Value;

        action.Should().Throw<InvalidOperationException>();
    }

    private sealed class ExposedResult : Result
    {
        public ExposedResult(bool isSuccess, Error? error)
            : base(isSuccess, error)
        {
        }
    }
}
