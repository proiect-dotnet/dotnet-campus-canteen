using FluentAssertions;
using dotnet_campus_canteen.Domain.Forecasting;
using dotnet_campus_canteen.Tests.TestDoubles;

namespace dotnet_campus_canteen.Tests.Domain.Forecasting;

public sealed class ForecastEvaluatorTests
{
    [Fact]
    public void Given_ActualAndPredicted_When_ComputingMae_Then_ReturnsMeanAbsoluteDifference()
    {
        // Arrange
        int[] actual = [10, 20, 30];
        int[] predicted = [12, 17, 30];

        // Act
        var mae = ForecastEvaluator.MeanAbsoluteError(actual, predicted);

        // Assert
        mae.Should().BeApproximately(5.0 / 3.0, 1e-9);
    }

    [Fact]
    public void Given_SeriesOfDifferentLength_When_ComputingMae_Then_Throws()
    {
        // Arrange
        int[] actual = [1, 2];
        int[] predicted = [1];

        // Act
        var act = () => ForecastEvaluator.MeanAbsoluteError(actual, predicted);

        // Assert
        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Given_HorizonLongerThanAWeek_When_PredictingSameWeekdayLastWeek_Then_RepeatsLastWeek()
    {
        // Arrange
        int[] history = [99, 1, 2, 3, 4, 5, 6, 7];

        // Act
        var prediction = ForecastEvaluator.SameWeekdayLastWeek(history, 9);

        // Assert
        prediction.Should().Equal(1, 2, 3, 4, 5, 6, 7, 1, 2);
    }

    [Fact]
    public void Given_LessThanAWeekOfHistory_When_PredictingSameWeekdayLastWeek_Then_Throws()
    {
        // Arrange
        int[] history = [1, 2, 3];

        // Act
        var act = () => ForecastEvaluator.SameWeekdayLastWeek(history, 1);

        // Assert
        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Given_ConstantForecaster_When_Evaluating_Then_ComparesHoldoutWithModelAndBaseline()
    {
        // Arrange
        var forecaster = new FakeDemandForecaster { OrdersPerDay = 10 };
        var history = Enumerable.Repeat(10, 21).Concat(Enumerable.Repeat(14, 14)).ToList();

        // Act
        var evaluation = ForecastEvaluator.Evaluate(forecaster, history);

        // Assert
        evaluation.Should().Be(new ForecastEvaluation(14, 4.0, 4.0));
        forecaster.LastHorizon.Should().Be(14);
    }

    [Fact]
    public void Given_EmptySeries_When_ComputingMae_Then_Throws()
    {
        // Arrange
        int[] empty = [];

        // Act
        var act = () => ForecastEvaluator.MeanAbsoluteError(empty, empty);

        // Assert
        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Given_NonPositiveHoldout_When_Evaluating_Then_Throws()
    {
        // Arrange
        var forecaster = new FakeDemandForecaster();
        var history = Enumerable.Repeat(10, 60).ToList();

        // Act
        var act = () => ForecastEvaluator.Evaluate(forecaster, history, 0);

        // Assert
        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Given_HistoryShorterThanHoldoutPlusAWeek_When_Evaluating_Then_Throws()
    {
        // Arrange
        var forecaster = new FakeDemandForecaster();
        var history = Enumerable.Repeat(10, 20).ToList();

        // Act
        var act = () => ForecastEvaluator.Evaluate(forecaster, history);

        // Assert
        act.Should().Throw<ArgumentOutOfRangeException>();
    }
}
