using FluentAssertions;
using dotnet_campus_canteen.Domain.Forecasting;

namespace dotnet_campus_canteen.Tests.Domain.Forecasting;

public sealed class BaselineForecasterTests
{
    [Fact]
    public void Given_AtLeastAWeek_When_Forecasting_Then_RepeatsSameWeekdayOfLastWeek()
    {
        // Arrange
        int[] history = [99, 1, 2, 3, 4, 5, 6, 7];

        // Act
        var forecast = BaselineForecaster.Forecast(history, 9);

        // Assert
        forecast.Select(p => p.Predicted).Should().Equal(1, 2, 3, 4, 5, 6, 7, 1, 2);
    }

    [Fact]
    public void Given_LessThanAWeek_When_Forecasting_Then_PredictsAverageWithSpreadOfHistory()
    {
        // Arrange
        int[] history = [1, 2, 3];

        // Act
        var forecast = BaselineForecaster.Forecast(history, 2);

        // Assert
        forecast.Should().Equal(new ForecastPoint(2, 0, 4), new ForecastPoint(2, 0, 4));
    }

    [Fact]
    public void Given_NoHistory_When_Forecasting_Then_PredictsZeros()
    {
        // Arrange
        var history = Array.Empty<int>();

        // Act
        var forecast = BaselineForecaster.Forecast(history, 3);

        // Assert
        forecast.Should().Equal(new ForecastPoint(0, 0, 0), new ForecastPoint(0, 0, 0), new ForecastPoint(0, 0, 0));
    }

    [Fact]
    public void Given_AtLeastTwoPastErrors_When_Forecasting_Then_IntervalComesFromThoseErrors()
    {
        // Arrange
        int[] history = [10, 10, 10, 10, 10, 10, 10, 12, 10];

        // Act
        var forecast = BaselineForecaster.Forecast(history, 1);

        // Assert
        forecast.Should().Equal(new ForecastPoint(10, 7, 13));
    }

    [Fact]
    public void Given_WideSpreadNearZero_When_Forecasting_Then_LowerBoundIsClampedToZero()
    {
        // Arrange
        int[] history = [0, 50, 0, 50, 0, 50, 0, 50, 0];

        // Act
        var forecast = BaselineForecaster.Forecast(history, 1);

        // Assert
        forecast.Should().OnlyContain(p => p.LowerBound == 0 && p.Predicted <= p.UpperBound);
    }
}
