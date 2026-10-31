using FluentAssertions;
using dotnet_campus_canteen.Infrastructure.Forecasting;

namespace dotnet_campus_canteen.Tests.Infrastructure.Forecasting;

public sealed class SyntheticOrderHistoryGeneratorTests
{
    private static readonly DateOnly LastDay = new(2026, 10, 31);

    [Fact]
    public void Given_SameSeedAndLastDay_When_GeneratingTwice_Then_ReturnsIdenticalSeries()
    {
        // Arrange
        var first = SyntheticOrderHistoryGenerator.Generate(LastDay);

        // Act
        var second = SyntheticOrderHistoryGenerator.Generate(LastDay);

        // Assert
        second.Should().Equal(first);
    }

    [Fact]
    public void Given_DefaultArguments_When_Generating_Then_Returns120ConsecutiveDaysEndingOnLastDay()
    {
        // Arrange
        var expectedFirstDay = LastDay.AddDays(-119);

        // Act
        var history = SyntheticOrderHistoryGenerator.Generate(LastDay);

        // Assert
        history.Should().HaveCount(120);
        history[0].Date.Should().Be(expectedFirstDay);
        history[^1].Date.Should().Be(LastDay);
        history.Select(h => h.Date).Should().BeInAscendingOrder().And.OnlyHaveUniqueItems();
    }

    [Fact]
    public void Given_DefaultArguments_When_Generating_Then_AllCountsAreNonNegative()
    {
        // Arrange
        var seed = SyntheticOrderHistoryGenerator.DefaultSeed;

        // Act
        var history = SyntheticOrderHistoryGenerator.Generate(LastDay, 120, seed);

        // Assert
        history.Should().OnlyContain(h => h.Orders >= 0);
    }

    [Fact]
    public void Given_GeneratedHistory_When_ComparingWeekdaysAndWeekends_Then_WeekdaysAreHigher()
    {
        // Arrange
        var history = SyntheticOrderHistoryGenerator.Generate(LastDay);

        // Act
        var weekdayAverage = history.Where(h => h.Date.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday)).Average(h => h.Orders);
        var weekendAverage = history.Where(h => h.Date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday).Average(h => h.Orders);

        // Assert
        weekdayAverage.Should().BeGreaterThan(2 * weekendAverage);
    }

    [Fact]
    public void Given_GeneratedHistory_When_ComparingFirstAndLastFourWeeks_Then_ShowsUpwardTrend()
    {
        // Arrange
        var history = SyntheticOrderHistoryGenerator.Generate(LastDay);

        // Act
        var firstFourWeeks = history.Take(28).Average(h => h.Orders);
        var lastFourWeeks = history.TakeLast(28).Average(h => h.Orders);

        // Assert
        lastFourWeeks.Should().BeGreaterThan(firstFourWeeks);
    }

    [Fact]
    public void Given_DifferentSeeds_When_Generating_Then_SeriesDiffer()
    {
        // Arrange
        var first = SyntheticOrderHistoryGenerator.Generate(LastDay, 120, 1);

        // Act
        var second = SyntheticOrderHistoryGenerator.Generate(LastDay, 120, 2);

        // Assert
        second.Should().NotEqual(first);
    }

    [Fact]
    public void Given_NonPositiveDays_When_Generating_Then_Throws()
    {
        // Arrange
        var days = 0;

        // Act
        var act = () => SyntheticOrderHistoryGenerator.Generate(LastDay, days);

        // Assert
        act.Should().Throw<ArgumentOutOfRangeException>();
    }
}
