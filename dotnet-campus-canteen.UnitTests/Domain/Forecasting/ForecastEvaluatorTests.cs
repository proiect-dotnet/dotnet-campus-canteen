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

    [Theory]
    [InlineData(4.0, 5.0, true)]
    [InlineData(5.0, 5.0, false)]
    [InlineData(6.0, 5.0, false)]
    public void Given_ModelAndBaselineMae_When_ReadingBeatsBaseline_Then_OnlyAStrictWinCounts(double modelMae, double baselineMae, bool expected)
    {
        // Arrange
        var evaluation = new ForecastEvaluation(14, modelMae, baselineMae);

        // Act
        var beatsBaseline = evaluation.BeatsBaseline;

        // Assert
        beatsBaseline.Should().Be(expected);
    }

    [Theory]
    [InlineData(21, 0, false)]
    [InlineData(22, 0, true)]
    [InlineData(70, 57, false)]
    [InlineData(71, 57, true)]
    public void Given_HistoryLength_When_CheckingCanEvaluate_Then_NeedsHoldoutPlusTrainingData(int historyDays, int minHistoryDays, bool expected)
    {
        // Arrange
        var forecaster = new FakeDemandForecaster { MinHistoryDays = minHistoryDays };

        // Act
        var canEvaluate = ForecastEvaluator.CanEvaluate(forecaster, historyDays);

        // Assert
        canEvaluate.Should().Be(expected);
    }

    [Fact]
    public void Given_LongAndShortSeries_When_EvaluatingAll_Then_OnlyTheShortOneHasNoEvaluationAndUsesBaseline()
    {
        // Arrange
        var forecaster = new FakeDemandForecaster { OrdersPerDay = 10 };
        var total = Enumerable.Repeat(10, 21).Concat(Enumerable.Repeat(14, 14)).ToList();
        var longId = Guid.Parse("00000000-0000-0000-0000-000000000001");
        var shortId = Guid.Parse("00000000-0000-0000-0000-000000000002");
        var day = new DateOnly(2026, 10, 31);
        var longSeries = Enumerable.Repeat(new DailyOrderCount(day, 10), 35).ToList();
        var shortSeries = Enumerable.Repeat(new DailyOrderCount(day, 10), 3).ToList();

        // Act
        var report = ForecastEvaluator.EvaluateAll(forecaster, total, [new MenuItemSalesHistory(longId, longSeries), new MenuItemSalesHistory(shortId, shortSeries)]);

        // Assert
        report.Total.Should().Be(new ForecastEvaluation(14, 4.0, 4.0));
        report.MenuItems.Should().Equal(
            new MenuItemEvaluation(longId, new ForecastEvaluation(14, 0.0, 0.0)),
            new MenuItemEvaluation(shortId, null));
        report.MenuItems[1].Method.Should().Be(ForecastMethod.Baseline);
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
