using FluentAssertions;
using Xunit.Abstractions;
using dotnet_campus_canteen.Domain.Forecasting;
using dotnet_campus_canteen.Infrastructure.Forecasting;

namespace dotnet_campus_canteen.Tests.Infrastructure.Forecasting;

public sealed class SsaDemandForecasterTests
{
    private static readonly DateOnly LastDay = new(2026, 10, 31);
    private readonly ITestOutputHelper _output;

    public SsaDemandForecasterTests(ITestOutputHelper output)
    {
        _output = output;
    }

    private static List<int> SyntheticHistory() =>
        SyntheticOrderHistoryGenerator.Generate(LastDay).Select(h => h.Orders).ToList();

    [Theory]
    [InlineData(1)]
    [InlineData(7)]
    [InlineData(14)]
    public void Given_SyntheticHistory_When_Forecasting_Then_ReturnsExactlyDaysNonNegativeValues(int days)
    {
        // Arrange
        var forecaster = new SsaDemandForecaster();

        // Act
        var forecast = forecaster.Forecast(SyntheticHistory(), days);

        // Assert
        forecast.Should().HaveCount(days);
        forecast.Should().OnlyContain(v => v >= 0);
    }

    [Fact]
    public void Given_SeriesTrendingTowardsZero_When_Forecasting_Then_ClampsNegativePredictionsToZero()
    {
        // Arrange
        var forecaster = new SsaDemandForecaster();
        var history = Enumerable.Range(0, 120).Select(i => Math.Max(0, 240 - 2 * i)).ToList();

        // Act
        var forecast = forecaster.Forecast(history, 14);

        // Assert
        forecast.Should().HaveCount(14);
        forecast.Should().OnlyContain(v => v >= 0);
    }

    [Fact]
    public void Given_SameHistory_When_ForecastingTwice_Then_ReturnsSameValues()
    {
        // Arrange
        var forecaster = new SsaDemandForecaster();
        var first = forecaster.Forecast(SyntheticHistory(), 7);

        // Act
        var second = forecaster.Forecast(SyntheticHistory(), 7);

        // Assert
        second.Should().Equal(first);
    }

    [Fact]
    public void Given_SyntheticHistory_When_Backtesting14Days_Then_ModelBeatsSameWeekdayLastWeekBaseline()
    {
        // Arrange
        var forecaster = new SsaDemandForecaster();

        // Act
        var evaluation = ForecastEvaluator.Evaluate(forecaster, SyntheticHistory());

        // Assert
        _output.WriteLine($"Holdout days: {evaluation.HoldoutDays}");
        _output.WriteLine($"SSA model MAE: {evaluation.ModelMae:F2}");
        _output.WriteLine($"Baseline (same weekday last week) MAE: {evaluation.BaselineMae:F2}");
        evaluation.ModelMae.Should().BeLessThan(evaluation.BaselineMae);
    }

    [Fact]
    public void Given_FixedRank_When_Forecasting_Then_ReturnsExactlyDaysNonNegativeValues()
    {
        // Arrange
        var forecaster = new SsaDemandForecaster(rank: 7);

        // Act
        var forecast = forecaster.Forecast(SyntheticHistory(), 7);

        // Assert
        forecast.Should().HaveCount(7);
        forecast.Should().OnlyContain(v => v >= 0);
    }

    [Fact]
    public void Given_TooShortHistory_When_Forecasting_Then_Throws()
    {
        // Arrange
        var forecaster = new SsaDemandForecaster();
        var history = Enumerable.Repeat(100, 2 * SsaDemandForecaster.DefaultWindowSize).ToList();

        // Act
        var act = () => forecaster.Forecast(history, 7);

        // Assert
        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Given_NonPositiveHorizon_When_Forecasting_Then_Throws()
    {
        // Arrange
        var forecaster = new SsaDemandForecaster();

        // Act
        var act = () => forecaster.Forecast(SyntheticHistory(), 0);

        // Assert
        act.Should().Throw<ArgumentOutOfRangeException>();
    }
}
