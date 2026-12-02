using dotnet_campus_canteen.Domain.Forecasting;
using dotnet_campus_canteen.Infrastructure.Forecasting;
using dotnet_campus_canteen.Tests.TestDoubles;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;

namespace dotnet_campus_canteen.Tests.Infrastructure.Forecasting;

public sealed class ResilientDemandForecasterTests
{
    // A deterministic weekly history (>= one week) so the baseline "same weekday last week" applies.
    private static readonly IReadOnlyList<int> History =
        [100, 110, 120, 115, 118, 30, 25, 102, 112, 121, 116, 119, 31, 26];

    private const int Horizon = 7;

    private sealed class ThrowingForecaster : IDemandForecaster
    {
        public int MinHistoryDays => 14;
        public int ForecastCalls { get; private set; }
        public int IntervalCalls { get; private set; }

        public IReadOnlyList<int> Forecast(IReadOnlyList<int> history, int horizon)
        {
            ForecastCalls++;
            throw new InvalidOperationException("FftUtils native load failed");
        }

        public IReadOnlyList<ForecastPoint> ForecastWithInterval(IReadOnlyList<int> history, int horizon)
        {
            IntervalCalls++;
            throw new InvalidOperationException("FftUtils native load failed");
        }
    }

    private static ResilientDemandForecaster Create(IDemandForecaster inner) =>
        new(inner, NullLogger<ResilientDemandForecaster>.Instance);

    [Fact]
    public void Given_InnerWorks_When_Forecasting_Then_UsesInnerResultTransparently()
    {
        var inner = new FakeDemandForecaster { OrdersPerDay = 42 };
        var sut = Create(inner);

        var result = sut.Forecast(History, Horizon);

        result.Should().AllBeEquivalentTo(42);
        result.Should().HaveCount(Horizon);
    }

    [Fact]
    public void Given_InnerWorks_When_ForecastingWithInterval_Then_UsesInnerResultTransparently()
    {
        var inner = new FakeDemandForecaster { OrdersPerDay = 42, IntervalMargin = 3 };
        var sut = Create(inner);

        var result = sut.ForecastWithInterval(History, Horizon);

        result.Should().HaveCount(Horizon);
        result.Should().AllBeEquivalentTo(new ForecastPoint(42, 39, 45));
    }

    [Fact]
    public void Given_InnerThrows_When_Forecasting_Then_ReturnsBaselinePredictions()
    {
        var sut = Create(new ThrowingForecaster());
        var expected = BaselineForecaster.Forecast(History, Horizon).Select(p => p.Predicted).ToList();

        var result = sut.Forecast(History, Horizon);

        result.Should().Equal(expected);
    }

    [Fact]
    public void Given_InnerThrows_When_ForecastingWithInterval_Then_ReturnsBaselineForecast()
    {
        var sut = Create(new ThrowingForecaster());
        var expected = BaselineForecaster.Forecast(History, Horizon);

        var result = sut.ForecastWithInterval(History, Horizon);

        result.Should().BeEquivalentTo(expected, options => options.WithStrictOrdering());
    }

    [Fact]
    public void Given_InnerThrows_When_ForecastingManyTimes_Then_FallbackIsUsedEveryTime()
    {
        var inner = new ThrowingForecaster();
        var sut = Create(inner);
        var expected = BaselineForecaster.Forecast(History, Horizon).Select(p => p.Predicted).ToList();

        var first = sut.Forecast(History, Horizon);
        var second = sut.Forecast(History, Horizon);

        first.Should().Equal(expected);
        second.Should().Equal(expected);
        inner.ForecastCalls.Should().Be(2, "each call still tries the inner forecaster, then falls back");
    }

    [Fact]
    public void Given_Inner_When_ReadingMinHistoryDays_Then_DelegatesToInner()
    {
        var inner = new FakeDemandForecaster { MinHistoryDays = 57 };
        var sut = Create(inner);

        sut.MinHistoryDays.Should().Be(57);
    }
}
