using dotnet_campus_canteen.Domain.ReadyTimes;
using dotnet_campus_canteen.Infrastructure.ReadyTimes;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;

namespace dotnet_campus_canteen.Tests.Infrastructure.ReadyTimes;

public sealed class ResilientReadyTimeEstimatorTests
{
    private static readonly ReadyTimeInput Input = new(ItemCount: 2, IngredientCount: 6, OrdersInQueue: 4, HourOfDay: 10);

    private sealed class StubEstimator : IReadyTimeEstimator
    {
        private readonly ReadyTimeEstimate _result;
        public int Calls { get; private set; }

        public StubEstimator(ReadyTimeEstimate result) => _result = result;

        public ReadyTimeEstimate Estimate(ReadyTimeInput input)
        {
            Calls++;
            return _result;
        }
    }

    private sealed class ThrowingEstimator : IReadyTimeEstimator
    {
        public int Calls { get; private set; }

        public ReadyTimeEstimate Estimate(ReadyTimeInput input)
        {
            Calls++;
            throw new InvalidOperationException("ML prediction failed");
        }
    }

    private static ResilientReadyTimeEstimator Create(
        Func<IReadyTimeEstimator> primaryFactory,
        IReadyTimeEstimator fallback) =>
        new(primaryFactory, fallback, NullLogger<ResilientReadyTimeEstimator>.Instance);

    [Fact]
    public void Given_PrimaryWorks_When_Estimating_Then_UsesPrimaryResult()
    {
        var primary = new StubEstimator(new ReadyTimeEstimate(5, 7));
        var fallback = new StubEstimator(new ReadyTimeEstimate(99, 99));
        var sut = Create(() => primary, fallback);

        var result = sut.Estimate(Input);

        result.Should().Be(new ReadyTimeEstimate(5, 7));
        primary.Calls.Should().Be(1);
        fallback.Calls.Should().Be(0);
    }

    [Fact]
    public void Given_PrimaryConstructionThrows_When_Estimating_Then_UsesFallback()
    {
        var fallback = new StubEstimator(new ReadyTimeEstimate(10, 12));
        var sut = Create(() => throw new InvalidOperationException("MKL not available"), fallback);

        var result = sut.Estimate(Input);

        result.Should().Be(new ReadyTimeEstimate(10, 12));
        fallback.Calls.Should().Be(1);
    }

    [Fact]
    public void Given_PrimaryEstimateThrows_When_Estimating_Then_UsesFallback()
    {
        var primary = new ThrowingEstimator();
        var fallback = new StubEstimator(new ReadyTimeEstimate(10, 12));
        var sut = Create(() => primary, fallback);

        var result = sut.Estimate(Input);

        result.Should().Be(new ReadyTimeEstimate(10, 12));
        primary.Calls.Should().Be(1);
        fallback.Calls.Should().Be(1);
    }

    [Fact]
    public void Given_PrimaryConstructionThrows_When_EstimatingManyTimes_Then_FactoryIsCalledOnce()
    {
        var factoryCalls = 0;
        var fallback = new StubEstimator(new ReadyTimeEstimate(10, 12));
        var sut = Create(
            () => { factoryCalls++; throw new InvalidOperationException("MKL not available"); },
            fallback);

        sut.Estimate(Input);
        sut.Estimate(Input);
        sut.Estimate(Input);

        // The failed primary is not retried on every call.
        factoryCalls.Should().Be(1);
        fallback.Calls.Should().Be(3);
    }

    [Fact]
    public void Given_PrimaryEstimateThrowsOnce_When_EstimatingAgain_Then_StaysOnFallbackWithoutCallingPrimary()
    {
        var primary = new ThrowingEstimator();
        var fallback = new StubEstimator(new ReadyTimeEstimate(10, 12));
        var sut = Create(() => primary, fallback);

        sut.Estimate(Input);
        sut.Estimate(Input);

        // After the first failure it degrades permanently: primary is not called again.
        primary.Calls.Should().Be(1);
        fallback.Calls.Should().Be(2);
    }
}
