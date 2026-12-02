using dotnet_campus_canteen.Domain.ReadyTimes;
using dotnet_campus_canteen.Infrastructure.ReadyTimes;
using FluentAssertions;

namespace dotnet_campus_canteen.Tests.Infrastructure.ReadyTimes;

public sealed class HeuristicReadyTimeEstimatorTests
{
    private readonly HeuristicReadyTimeEstimator _estimator = new();

    private static ReadyTimeInput Input(int items = 2, int ingredients = 6, int queue = 4, int hour = 10) =>
        new(ItemCount: items, IngredientCount: ingredients, OrdersInQueue: queue, HourOfDay: hour);

    [Fact]
    public void Given_TypicalOrder_When_Estimating_Then_IntervalIsOrderedAndAboveFloor()
    {
        var estimate = _estimator.Estimate(Input());

        estimate.FromMinutes.Should().BeGreaterThanOrEqualTo(HeuristicReadyTimeEstimator.MinimumMinutes);
        estimate.ToMinutes.Should().BeGreaterThan(estimate.FromMinutes);
    }

    [Fact]
    public void Given_MoreItems_When_Estimating_Then_EstimateIncreases()
    {
        var fewer = _estimator.Estimate(Input(items: 1));
        var more = _estimator.Estimate(Input(items: 5));

        more.FromMinutes.Should().BeGreaterThan(fewer.FromMinutes);
        more.ToMinutes.Should().BeGreaterThan(fewer.ToMinutes);
    }

    [Fact]
    public void Given_MoreIngredients_When_Estimating_Then_EstimateIncreases()
    {
        var fewer = _estimator.Estimate(Input(ingredients: 2));
        var more = _estimator.Estimate(Input(ingredients: 12));

        more.FromMinutes.Should().BeGreaterThan(fewer.FromMinutes);
    }

    [Fact]
    public void Given_LongerQueue_When_Estimating_Then_EstimateIncreases()
    {
        var shorter = _estimator.Estimate(Input(queue: 0));
        var longer = _estimator.Estimate(Input(queue: 10));

        longer.FromMinutes.Should().BeGreaterThan(shorter.FromMinutes);
    }

    [Theory]
    [InlineData(12)]
    [InlineData(13)]
    public void Given_RushHour_When_Estimating_Then_AddsRushBumpOverOffPeak(int rushHour)
    {
        var offPeak = _estimator.Estimate(Input(hour: 10));
        var rush = _estimator.Estimate(Input(hour: rushHour));

        (rush.FromMinutes - offPeak.FromMinutes).Should().BeApproximately(HeuristicReadyTimeEstimator.RushHourMinutes, 0.001);
    }

    [Fact]
    public void Given_EmptyOrder_When_Estimating_Then_ClampsToAtLeastMinimum()
    {
        var estimate = _estimator.Estimate(Input(items: 0, ingredients: 0, queue: 0, hour: 9));

        estimate.FromMinutes.Should().BeGreaterThanOrEqualTo(HeuristicReadyTimeEstimator.MinimumMinutes);
        estimate.ToMinutes.Should().BeGreaterThanOrEqualTo(HeuristicReadyTimeEstimator.MinimumMinutes);
    }

    [Fact]
    public void Given_NegativeInputs_When_Estimating_Then_TreatedAsZeroAndDoesNotThrow()
    {
        var negative = _estimator.Estimate(Input(items: -5, ingredients: -3, queue: -2, hour: 10));
        var zero = _estimator.Estimate(Input(items: 0, ingredients: 0, queue: 0, hour: 10));

        negative.FromMinutes.Should().Be(zero.FromMinutes);
        negative.ToMinutes.Should().Be(zero.ToMinutes);
    }

    [Fact]
    public void Given_KnownInputs_When_Estimating_Then_MatchesLinearFormula()
    {
        // 2 items, 6 ingredients, 4 queued, off-peak (hour 10):
        // 3.0 + 1.2*2 + 0.5*6 + 0.9*4 + 0 = 12.0
        var estimate = _estimator.Estimate(Input(items: 2, ingredients: 6, queue: 4, hour: 10));

        var expectedPredicted = 12.0;
        estimate.FromMinutes.Should().BeApproximately(expectedPredicted - HeuristicReadyTimeEstimator.IntervalMarginMinutes, 0.001);
        estimate.ToMinutes.Should().BeApproximately(expectedPredicted + HeuristicReadyTimeEstimator.IntervalMarginMinutes, 0.001);
    }
}
