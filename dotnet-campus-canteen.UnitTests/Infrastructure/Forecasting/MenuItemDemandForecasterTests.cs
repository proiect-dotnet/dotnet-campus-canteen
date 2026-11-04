using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit.Abstractions;
using dotnet_campus_canteen.Domain.Forecasting;
using dotnet_campus_canteen.Domain.Ingredients;
using dotnet_campus_canteen.Domain.MenuItems;
using dotnet_campus_canteen.Infrastructure.Forecasting;
using dotnet_campus_canteen.Tests.TestDoubles;

namespace dotnet_campus_canteen.Tests.Infrastructure.Forecasting;

public sealed class MenuItemDemandForecasterTests
{
    private static readonly DateOnly LastDay = FakeOrderHistoryProvider.LastDay;
    private readonly ITestOutputHelper _output;

    public MenuItemDemandForecasterTests(ITestOutputHelper output)
    {
        _output = output;
    }

    private static MenuItem AMenuItem(int number) =>
        MenuItem.Create(Guid.Parse($"00000000-0000-0000-0000-{number:D12}"), new Price(5m, Currency.EUR), $"Item {number}", ingredients: [Ingredient.Rice]).Value;

    private static List<MenuItem> AMenu(int size) => Enumerable.Range(1, size).Select(AMenuItem).ToList();

    private static MenuItemDemandForecaster SsaOverSyntheticHistory(IReadOnlyCollection<MenuItem> menu)
    {
        var provider = new FakeOrderHistoryProvider();
        provider.History.Clear();
        provider.History.AddRange(SyntheticOrderHistoryGenerator.Generate(LastDay));
        foreach (var series in SyntheticOrderHistoryGenerator.GenerateByMenuItem(menu.Select(m => m.Id).ToList(), LastDay))
        {
            provider.SalesByMenuItem[series.MenuItemId] = series.History;
        }

        return new MenuItemDemandForecaster(provider, new SsaDemandForecaster(), NullLogger<MenuItemDemandForecaster>.Instance);
    }

    private static MenuItemDemandForecaster WithFakeModel(FakeDemandForecaster model, MenuItem item, params int[] sales)
    {
        var provider = new FakeOrderHistoryProvider();
        provider.SetSales(item.Id, sales);
        return new MenuItemDemandForecaster(provider, model, NullLogger<MenuItemDemandForecaster>.Instance);
    }

    // Holdout is 10s: a constant model of 10 is perfect, while "same weekday last week" repeats the 20s before it.
    private static int[] SeriesTheFakeModelWins() =>
        [.. Enumerable.Repeat(10, 14), .. Enumerable.Repeat(20, 7), .. Enumerable.Repeat(10, 14)];

    // All 20s: "same weekday last week" is perfect, while a constant model of 10 is always wrong.
    private static int[] SeriesTheFakeModelLoses() => [.. Enumerable.Repeat(20, 35)];

    [Theory]
    [InlineData(1)]
    [InlineData(7)]
    [InlineData(14)]
    public void Given_SyntheticHistory_When_Forecasting_Then_EveryProductHasExactlyDaysValuesWithValidBounds(int days)
    {
        // Arrange
        var menu = AMenu(6);
        var forecaster = SsaOverSyntheticHistory(menu);

        // Act
        var forecasts = forecaster.Forecast(menu, days);

        // Assert
        forecasts.Select(f => f.MenuItemId).Should().BeEquivalentTo(menu.Select(m => m.Id));
        forecasts.Should().OnlyContain(f => f.Points.Count == days);
        forecasts.SelectMany(f => f.Points).Should().OnlyContain(p => 0 <= p.LowerBound && p.LowerBound <= p.Predicted && p.Predicted <= p.UpperBound);
    }

    [Fact]
    public void Given_SyntheticHistory_When_ForecastingTwice_Then_ReturnsTheSameOutput()
    {
        // Arrange
        var menu = AMenu(6);
        var forecaster = SsaOverSyntheticHistory(menu);
        var first = forecaster.Forecast(menu, 7);

        // Act
        var second = forecaster.Forecast(menu, 7);

        // Assert
        second.Should().BeEquivalentTo(first, options => options.WithStrictOrdering());
    }

    [Fact]
    public void Given_History_When_Forecasting_Then_ForecastStartsTheDayAfterTheHistory()
    {
        // Arrange
        var item = AMenuItem(1);
        var forecaster = WithFakeModel(new FakeDemandForecaster(), item, 1, 2, 3);

        // Act
        var forecast = forecaster.Forecast([item], 3).Single();

        // Assert
        forecast.FirstDay.Should().Be(LastDay.AddDays(1));
    }

    [Fact]
    public void Given_LessThanAWeekOfHistory_When_Forecasting_Then_UsesProductAverageAndMarksBaseline()
    {
        // Arrange
        var item = AMenuItem(1);
        var model = new FakeDemandForecaster();
        var forecaster = WithFakeModel(model, item, 1, 2, 3);

        // Act
        var forecast = forecaster.Forecast([item], 2).Single();

        // Assert
        forecast.Method.Should().Be("baseline");
        forecast.Points.Select(p => p.Predicted).Should().Equal(2, 2);
        model.LastHorizon.Should().BeNull();
    }

    [Fact]
    public void Given_AWeekOfHistoryButTooFewDaysForSsa_When_Forecasting_Then_UsesSameWeekdayLastWeekAndMarksBaseline()
    {
        // Arrange
        var item = AMenuItem(1);
        var forecaster = WithFakeModel(new FakeDemandForecaster(), item, 1, 2, 3, 4, 5, 6, 7, 8);

        // Act
        var forecast = forecaster.Forecast([item], 3).Single();

        // Assert
        forecast.Method.Should().Be("baseline");
        forecast.Points.Select(p => p.Predicted).Should().Equal(2, 3, 4);
    }

    [Fact]
    public void Given_ProductWithoutAnySales_When_Forecasting_Then_ReturnsZerosAndMarksBaselineWithoutFailing()
    {
        // Arrange
        var item = AMenuItem(1);
        var forecaster = WithFakeModel(new FakeDemandForecaster(), item);

        // Act
        var forecast = forecaster.Forecast([item], 2).Single();

        // Assert
        forecast.Method.Should().Be("baseline");
        forecast.Points.Should().Equal(new ForecastPoint(0, 0, 0), new ForecastPoint(0, 0, 0));
    }

    [Fact]
    public void Given_ModelBeatsBaseline_When_Forecasting_Then_UsesModelAndMarksSsa()
    {
        // Arrange
        var item = AMenuItem(1);
        var model = new FakeDemandForecaster { OrdersPerDay = 10, IntervalMargin = 3 };
        var forecaster = WithFakeModel(model, item, SeriesTheFakeModelWins());

        // Act
        var forecast = forecaster.Forecast([item], 2).Single();

        // Assert
        forecast.Method.Should().Be("ssa");
        forecast.Points.Should().Equal(new ForecastPoint(10, 7, 13), new ForecastPoint(10, 7, 13));
    }

    [Fact]
    public void Given_ModelLosesToBaseline_When_Forecasting_Then_UsesBaselineAndMarksIt()
    {
        // Arrange
        var item = AMenuItem(1);
        var forecaster = WithFakeModel(new FakeDemandForecaster { OrdersPerDay = 10 }, item, SeriesTheFakeModelLoses());

        // Act
        var forecast = forecaster.Forecast([item], 2).Single();

        // Assert
        forecast.Method.Should().Be("baseline");
        forecast.Points.Select(p => p.Predicted).Should().Equal(20, 20);
    }

    [Fact]
    public void Given_ModelLosesToBaseline_When_Evaluating_Then_ReportsItWithBeatsBaselineFalse()
    {
        // Arrange
        var item = AMenuItem(1);
        var forecaster = WithFakeModel(new FakeDemandForecaster { OrdersPerDay = 10 }, item, SeriesTheFakeModelLoses());

        // Act
        var report = forecaster.Evaluate([item]);

        // Assert
        var evaluation = report.MenuItems.Single().Evaluation;
        evaluation.Should().Be(new ForecastEvaluation(14, 10.0, 0.0));
        evaluation!.BeatsBaseline.Should().BeFalse();
    }

    [Fact]
    public void Given_ReferenceMenu_When_Evaluating_Then_EveryProductAndTheTotalHaveHonestNumbers()
    {
        // Arrange
        var menu = AMenu(14);
        var forecaster = SsaOverSyntheticHistory(menu);

        // Act
        var report = forecaster.Evaluate(menu);

        // Assert
        _output.WriteLine($"TOTAL: model MAE {report.Total!.ModelMae:F2}, baseline MAE {report.Total.BaselineMae:F2}, beatsBaseline {report.Total.BeatsBaseline}");
        _output.WriteLine(string.Join(Environment.NewLine, report.MenuItems.Select(e => $"{e.MenuItemId}: model MAE {e.Evaluation!.ModelMae:F2}, baseline MAE {e.Evaluation.BaselineMae:F2}, beatsBaseline {e.Evaluation.BeatsBaseline}, method {e.Method}")));
        report.Total.BeatsBaseline.Should().BeTrue();
        report.MenuItems.Should().HaveCount(14);
        report.MenuItems.Should().OnlyContain(e => e.Evaluation != null && e.Evaluation.HoldoutDays == 14);
        report.MenuItems.Should().OnlyContain(e => (e.Method == "ssa") == e.Evaluation!.BeatsBaseline);
    }

    [Fact]
    public void Given_ReferenceMenu_When_Forecasting_Then_ProductsWhoseModelLostUseTheBaseline()
    {
        // Arrange
        var menu = AMenu(14);
        var forecaster = SsaOverSyntheticHistory(menu);
        var report = forecaster.Evaluate(menu);

        // Act
        var forecasts = forecaster.Forecast(menu, 7);

        // Assert
        forecasts.Select(f => (f.MenuItemId, f.Method)).Should().BeEquivalentTo(report.MenuItems.Select(e => (e.MenuItemId, e.Method)));
    }
}
