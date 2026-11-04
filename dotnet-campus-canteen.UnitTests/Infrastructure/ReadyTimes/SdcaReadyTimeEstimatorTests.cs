using dotnet_campus_canteen.Domain.ReadyTimes;
using dotnet_campus_canteen.Infrastructure.ReadyTimes;
using FluentAssertions;
using Xunit.Abstractions;

namespace dotnet_campus_canteen.Tests.Infrastructure.ReadyTimes;

public sealed class SdcaReadyTimeEstimatorTests
{
    private static readonly ReadyTimeInput TypicalOrder = new(ItemCount: 2, IngredientCount: 6, OrdersInQueue: 4, HourOfDay: 12);
    private readonly ITestOutputHelper _output;

    public SdcaReadyTimeEstimatorTests(ITestOutputHelper output)
    {
        _output = output;
    }

    [Fact]
    public void Given_SameSeed_When_GeneratingSyntheticData_Then_SamplesAreIdentical()
    {
        // Act
        var first = SyntheticPreparationTimeGenerator.Generate();
        var second = SyntheticPreparationTimeGenerator.Generate();

        // Assert
        first.Should().HaveCount(SyntheticPreparationTimeGenerator.DefaultCount);
        second.Should().BeEquivalentTo(first, options => options.WithStrictOrdering());
    }

    [Fact]
    public void Given_TwoEstimatorsTrainedOnSameData_When_Estimating_Then_ResultsAndEvaluationAreIdentical()
    {
        // Arrange
        var first = new SdcaReadyTimeEstimator();
        var second = new SdcaReadyTimeEstimator();

        // Act
        var firstEstimate = first.Estimate(TypicalOrder);
        var secondEstimate = second.Estimate(TypicalOrder);

        // Assert
        secondEstimate.Should().Be(firstEstimate);
        second.Evaluation.Should().Be(first.Evaluation);
    }

    [Fact]
    public void Given_SyntheticData_When_EvaluatingOnHeldOutPart_Then_ModelMaeIsWellBelowGlobalAverageBaseline()
    {
        // Act
        var evaluation = new SdcaReadyTimeEstimator().Evaluation;
        _output.WriteLine($"Held-out samples: {evaluation.HoldoutSize}, model MAE: {evaluation.ModelMae:F3} min, baseline MAE: {evaluation.BaselineMae:F3} min");

        // Assert
        evaluation.HoldoutSize.Should().Be(400);
        evaluation.ModelMae.Should().BeLessThan(evaluation.BaselineMae / 2);
    }

    [Fact]
    public void Given_Estimate_When_ComparingBounds_Then_IntervalWidthIsTwiceHeldOutMae()
    {
        // Arrange
        var estimator = new SdcaReadyTimeEstimator();

        // Act
        var estimate = estimator.Estimate(TypicalOrder);

        // Assert
        estimate.FromMinutes.Should().BeGreaterThanOrEqualTo(SdcaReadyTimeEstimator.MinimumMinutes);
        (estimate.ToMinutes - estimate.FromMinutes).Should().BeApproximately(2 * estimator.Evaluation.ModelMae, 0.11);
    }

    [Fact]
    public void Given_LongerQueue_When_Estimating_Then_IntervalStartsLater()
    {
        // Arrange
        var estimator = new SdcaReadyTimeEstimator();

        // Act
        var empty = estimator.Estimate(TypicalOrder with { OrdersInQueue = 0 });
        var busy = estimator.Estimate(TypicalOrder with { OrdersInQueue = 12 });

        // Assert
        busy.FromMinutes.Should().BeGreaterThan(empty.FromMinutes);
    }
}
