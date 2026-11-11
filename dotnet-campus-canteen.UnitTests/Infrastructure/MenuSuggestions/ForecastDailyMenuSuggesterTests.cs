using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit.Abstractions;
using dotnet_campus_canteen.Domain.MenuSuggestions;
using dotnet_campus_canteen.Domain.ReadyTimes;
using dotnet_campus_canteen.Infrastructure.Forecasting;
using dotnet_campus_canteen.Infrastructure.MenuSuggestions;
using dotnet_campus_canteen.Tests.TestDoubles;

namespace dotnet_campus_canteen.Tests.Infrastructure.MenuSuggestions;

public sealed class ForecastDailyMenuSuggesterTests
{
    private static readonly DateOnly LastDay = FakeOrderHistoryProvider.LastDay;
    private static readonly DateOnly Tomorrow = LastDay.AddDays(1);
    private readonly ITestOutputHelper _output;

    public ForecastDailyMenuSuggesterTests(ITestOutputHelper output)
    {
        _output = output;
    }

    private static MenuItem AMenuItem(int number, params Ingredient[] ingredients) =>
        MenuItem.Create(Guid.Parse($"00000000-0000-0000-0000-{number:D12}"), new Price(5m, Currency.EUR), $"Item {number}", ingredients: ingredients).Value;

    private static List<MenuItem> AMenu(int size) => Enumerable.Range(1, size).Select(n => AMenuItem(n, Ingredient.Rice)).ToList();

    private static Dictionary<Ingredient, int> PlentyOfStock() => Enum.GetValues<Ingredient>().ToDictionary(i => i, _ => 100_000);

    private static DailyMenuSuggestionInput AnInput(IReadOnlyCollection<MenuItem> menu, int daysAhead, int size) =>
        new(LastDay.AddDays(daysAhead), daysAhead, size, menu, PlentyOfStock(), []);

    private static ForecastDailyMenuSuggester WithFakes(FakeMenuItemDemandForecaster menuItemForecaster, FakeReadyTimeEstimator estimator) =>
        new(menuItemForecaster, estimator, new FakeOrderHistoryProvider(), new FakeDemandForecaster(), NullLogger<ForecastDailyMenuSuggester>.Instance);

    // SYNTHETIC DATA: the same deterministic history (seed 42) as the per-product forecast, ending on LastDay.
    private static ForecastDailyMenuSuggester OverSyntheticHistory(IReadOnlyCollection<MenuItem> menu, DateOnly lastDay)
    {
        var provider = new FakeOrderHistoryProvider();
        provider.History.Clear();
        provider.History.AddRange(SyntheticOrderHistoryGenerator.Generate(lastDay));
        foreach (var series in SyntheticOrderHistoryGenerator.GenerateByMenuItem(menu.Select(m => m.Id).ToList(), lastDay))
        {
            provider.SalesByMenuItem[series.MenuItemId] = series.History;
        }

        var ssa = new SsaDemandForecaster();
        var menuItemForecaster = new MenuItemDemandForecaster(provider, ssa, NullLogger<MenuItemDemandForecaster>.Instance);
        return new ForecastDailyMenuSuggester(menuItemForecaster, new FakeReadyTimeEstimator(), provider, ssa, NullLogger<ForecastDailyMenuSuggester>.Instance);
    }

    [Fact]
    public void Given_PerProductForecast_When_Suggesting_Then_ForecastsUpToTheTargetDateAndRanksByPredictedPortions()
    {
        // Arrange
        var menu = AMenu(3);
        var menuItemForecaster = new FakeMenuItemDemandForecaster();
        menuItemForecaster.PortionsPerDay[menu[0].Id] = 30;
        menuItemForecaster.PortionsPerDay[menu[1].Id] = 50;
        menuItemForecaster.PortionsPerDay[menu[2].Id] = 10;
        var suggester = WithFakes(menuItemForecaster, new FakeReadyTimeEstimator());

        // Act
        var suggestion = suggester.Suggest(AnInput(menu, 3, 2));

        // Assert
        menuItemForecaster.LastHorizon.Should().Be(3);
        suggestion.Date.Should().Be(LastDay.AddDays(3));
        suggestion.Items.Select(i => (i.MenuItemId, i.PredictedPortions)).Should().Equal((menu[1].Id, 50), (menu[0].Id, 30));
    }

    [Fact]
    public void Given_MenuItem_When_Suggesting_Then_EstimatesOnePortionAtLunchWithAnEmptyQueue()
    {
        // Arrange
        var menu = new List<MenuItem> { AMenuItem(1, Ingredient.Bun, Ingredient.BeefPatty, Ingredient.Cheese) };
        var estimator = new FakeReadyTimeEstimator();
        var suggester = WithFakes(new FakeMenuItemDemandForecaster(), estimator);

        // Act
        suggester.Suggest(AnInput(menu, 1, 1));

        // Assert
        estimator.LastInput.Should().Be(new ReadyTimeInput(1, 3, 0, ForecastDailyMenuSuggester.ReferenceHour));
    }

    [Fact]
    public void Given_NoMenuItems_When_Suggesting_Then_ReturnsAnEmptySuggestionWithoutForecasting()
    {
        // Arrange
        var menuItemForecaster = new FakeMenuItemDemandForecaster();
        var suggester = WithFakes(menuItemForecaster, new FakeReadyTimeEstimator());

        // Act
        var suggestion = suggester.Suggest(AnInput([], 1, 5));

        // Assert
        suggestion.Items.Should().BeEmpty();
        menuItemForecaster.LastHorizon.Should().BeNull();
    }

    [Fact]
    public void Given_SyntheticHistory_When_SuggestingTwice_Then_ReturnsTheSameSuggestion()
    {
        // Arrange
        var menu = AMenu(8);
        var suggester = OverSyntheticHistory(menu, LastDay);
        var first = suggester.Suggest(AnInput(menu, 1, 5));

        // Act
        var second = suggester.Suggest(AnInput(menu, 1, 5));

        // Assert
        second.Items.Should().Equal(first.Items);
        second.Items.Should().HaveCount(5);
        second.Date.Should().Be(Tomorrow);
    }

    [Fact]
    public void Given_ReferenceMenu_When_EvaluatingTheDefaultSize_Then_TheForecastRankingBeatsBothBaselines()
    {
        // Arrange
        var menu = AMenu(14);
        var suggester = OverSyntheticHistory(menu, LastDay);

        // Act
        var evaluation = suggester.Evaluate(menu, DailyMenuSuggestionLimits.DefaultSize);

        // Assert
        _output.WriteLine($"Held-out days: {evaluation!.HoldoutDays}, top {evaluation.Size} of {menu.Count} products");
        _output.WriteLine($"Model (per-product SSA) overlap: {evaluation.ModelOverlap:P1}");
        _output.WriteLine($"Baseline same weekday last week overlap: {evaluation.SameWeekdayOverlap:P1}");
        _output.WriteLine($"Baseline most sold overlap: {evaluation.MostSoldOverlap:P1}");
        evaluation.HoldoutDays.Should().Be(14);
        evaluation.Size.Should().Be(5);
        evaluation.BeatsBaselines.Should().BeTrue();
    }

    // Honest check over 28 end dates: the model wins on average for the default size of 5, but not for every
    // end date, and not for every size (see the output for 3 and 7).
    [Fact]
    public void Given_28EndDates_When_Backtesting_Then_TheDefaultSizeBeatsBothBaselinesOnAverage()
    {
        // Arrange
        var menu = AMenu(14);
        var sizes = new[] { 3, 5, 7 };

        // Act
        var runs = sizes.ToDictionary(
            size => size,
            size => Enumerable.Range(0, 28).Select(k => OverSyntheticHistory(menu, LastDay.AddDays(-k)).Evaluate(menu, size)!).ToList());

        // Assert
        _output.WriteLine(string.Join(Environment.NewLine, runs.Select(r =>
            $"top {r.Key}: model {r.Value.Average(e => e.ModelOverlap):P1}, same weekday {r.Value.Average(e => e.SameWeekdayOverlap):P1}, most sold {r.Value.Average(e => e.MostSoldOverlap):P1}, model wins {r.Value.Count(e => e.BeatsBaselines)}/28")));
        var defaultSize = runs[DailyMenuSuggestionLimits.DefaultSize];
        defaultSize.Average(e => e.ModelOverlap).Should().BeGreaterThan(defaultSize.Average(e => e.SameWeekdayOverlap));
        defaultSize.Average(e => e.ModelOverlap).Should().BeGreaterThan(defaultSize.Average(e => e.MostSoldOverlap));
    }
}
