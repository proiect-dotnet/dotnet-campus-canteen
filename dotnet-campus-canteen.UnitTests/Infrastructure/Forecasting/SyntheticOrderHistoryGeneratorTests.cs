using FluentAssertions;
using dotnet_campus_canteen.Domain.Forecasting;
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

    private static readonly Guid FridayItem = Guid.Parse("00000000-0000-0000-0000-000000000001");
    private static readonly Guid TrendItem = Guid.Parse("00000000-0000-0000-0000-000000000002");
    private static readonly Guid FlatItem = Guid.Parse("00000000-0000-0000-0000-000000000003");
    private static readonly Guid[] ThreeItems = [FridayItem, TrendItem, FlatItem];

    private static IReadOnlyList<DailyOrderCount> SeriesOf(Guid id) =>
        SyntheticOrderHistoryGenerator.GenerateByMenuItem(ThreeItems, LastDay).Single(s => s.MenuItemId == id).History;

    private static double AverageOn(IReadOnlyList<DailyOrderCount> series, params DayOfWeek[] weekdays) =>
        series.Where(h => weekdays.Contains(h.Date.DayOfWeek)).Average(h => h.Orders);

    [Fact]
    public void Given_SameInputs_When_GeneratingByMenuItemTwice_Then_ReturnsIdenticalSeries()
    {
        // Arrange
        var first = SyntheticOrderHistoryGenerator.GenerateByMenuItem(ThreeItems, LastDay);

        // Act
        var second = SyntheticOrderHistoryGenerator.GenerateByMenuItem(ThreeItems, LastDay);

        // Assert
        second.Select(s => s.History).Should().BeEquivalentTo(first.Select(s => s.History), options => options.WithStrictOrdering());
    }

    [Fact]
    public void Given_IdsInAnotherOrder_When_GeneratingByMenuItem_Then_EachItemKeepsItsSeries()
    {
        // Arrange
        Guid[] reversed = [FlatItem, TrendItem, FridayItem];

        // Act
        var series = SyntheticOrderHistoryGenerator.GenerateByMenuItem(reversed, LastDay);

        // Assert
        series.Single(s => s.MenuItemId == TrendItem).History.Should().Equal(SeriesOf(TrendItem));
    }

    [Fact]
    public void Given_MenuItems_When_GeneratingByMenuItem_Then_ReturnsOneFullSeriesPerItem()
    {
        // Arrange
        var expectedDates = SyntheticOrderHistoryGenerator.Generate(LastDay).Select(h => h.Date).ToList();

        // Act
        var series = SyntheticOrderHistoryGenerator.GenerateByMenuItem(ThreeItems, LastDay);

        // Assert
        series.Select(s => s.MenuItemId).Should().BeEquivalentTo(ThreeItems);
        series.Should().OnlyContain(s => s.History.Select(h => h.Date).SequenceEqual(expectedDates));
    }

    [Fact]
    public void Given_NoMenuItems_When_GeneratingByMenuItem_Then_ReturnsNoSeries()
    {
        // Arrange
        var noItems = Array.Empty<Guid>();

        // Act
        var series = SyntheticOrderHistoryGenerator.GenerateByMenuItem(noItems, LastDay);

        // Assert
        series.Should().BeEmpty();
    }

    [Fact]
    public void Given_MenuItems_When_GeneratingByMenuItem_Then_AllPortionsAreNonNegative()
    {
        // Arrange
        var manyItems = Enumerable.Range(1, 14).Select(i => Guid.Parse($"00000000-0000-0000-0000-{i:D12}")).ToList();

        // Act
        var series = SyntheticOrderHistoryGenerator.GenerateByMenuItem(manyItems, LastDay);

        // Assert
        series.SelectMany(s => s.History).Should().OnlyContain(h => h.Orders >= 0);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    [InlineData(14)]
    public void Given_AnyNumberOfMenuItems_When_SummingProductsPerDay_Then_EqualsTheTotalSeries(int itemCount)
    {
        // Arrange
        var ids = Enumerable.Range(1, itemCount).Select(i => Guid.Parse($"00000000-0000-0000-0000-{i:D12}")).ToList();
        var total = SyntheticOrderHistoryGenerator.Generate(LastDay);

        // Act
        var sumPerDay = SyntheticOrderHistoryGenerator.GenerateByMenuItem(ids, LastDay)
            .SelectMany(s => s.History)
            .GroupBy(h => h.Date)
            .OrderBy(g => g.Key)
            .Select(g => new DailyOrderCount(g.Key, g.Sum(h => h.Orders)))
            .ToList();

        // Assert
        sumPerDay.Should().Equal(total);
    }

    [Fact]
    public void Given_FridayPatternItem_When_ComparingWeekdays_Then_FridayIsItsBestDay()
    {
        // Arrange
        var series = SeriesOf(FridayItem);

        // Act
        var friday = AverageOn(series, DayOfWeek.Friday);
        var otherWeekdays = AverageOn(series, DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday);

        // Assert
        friday.Should().BeGreaterThan(1.2 * otherWeekdays);
    }

    [Fact]
    public void Given_TrendPatternItem_When_ComparingFirstAndLastFourWeeks_Then_SalesGrowClearly()
    {
        // Arrange
        var series = SeriesOf(TrendItem);

        // Act
        var firstFourWeeks = series.Take(28).Average(h => h.Orders);
        var lastFourWeeks = series.TakeLast(28).Average(h => h.Orders);

        // Assert
        lastFourWeeks.Should().BeGreaterThan(1.3 * firstFourWeeks);
    }

    [Fact]
    public void Given_FlatPatternItem_When_ComparingFirstAndLastFourWeeks_Then_SalesStayAtTheSameLevel()
    {
        // Arrange
        var series = SeriesOf(FlatItem);

        // Act
        var firstFourWeeks = series.Take(28).Average(h => h.Orders);
        var lastFourWeeks = series.TakeLast(28).Average(h => h.Orders);

        // Assert
        lastFourWeeks.Should().BeInRange(0.8 * firstFourWeeks, 1.2 * firstFourWeeks);
    }

    [Theory]
    [InlineData("00000000-0000-0000-0000-000000000001")]
    [InlineData("00000000-0000-0000-0000-000000000002")]
    [InlineData("00000000-0000-0000-0000-000000000003")]
    public void Given_AnyPattern_When_ComparingWeekdaysAndWeekend_Then_WeeklySeasonalityIsVisible(string id)
    {
        // Arrange
        var series = SeriesOf(Guid.Parse(id));

        // Act
        var midweek = AverageOn(series, DayOfWeek.Tuesday, DayOfWeek.Wednesday);
        var weekend = AverageOn(series, DayOfWeek.Saturday, DayOfWeek.Sunday);

        // Assert
        midweek.Should().BeGreaterThan(1.5 * weekend);
    }
}
