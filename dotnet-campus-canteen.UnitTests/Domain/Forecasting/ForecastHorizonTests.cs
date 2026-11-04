using FluentAssertions;
using dotnet_campus_canteen.Domain.Forecasting;

namespace dotnet_campus_canteen.Tests.Domain.Forecasting;

public sealed class ForecastHorizonTests
{
    [Theory]
    [InlineData(1)]
    [InlineData(7)]
    [InlineData(14)]
    public void Given_DaysWithinRange_When_Validating_Then_ReturnsSuccess(int days)
    {
        // Arrange
        var horizon = days;

        // Act
        var result = ForecastHorizon.Validate(horizon);

        // Assert
        result.IsSuccess.Should().BeTrue();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-3)]
    [InlineData(15)]
    public void Given_DaysOutOfRange_When_Validating_Then_ReturnsInvalidForecastHorizon(int days)
    {
        // Arrange
        var horizon = days;

        // Act
        var result = ForecastHorizon.Validate(horizon);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be("InvalidForecastHorizon");
    }
}
