using dotnet_campus_canteen.Domain.Forecasting;
using dotnet_campus_canteen.Domain.MenuSuggestions;

namespace dotnet_campus_canteen.Tests.TestDoubles;

public sealed class FakeDailyMenuSuggester : IDailyMenuSuggester
{
    public List<SuggestedMenuItem> Items { get; } = [];
    public DailyMenuSuggestionInput? LastInput { get; private set; }
    public int CallCount { get; private set; }

    public DailyMenuSuggestion Suggest(DailyMenuSuggestionInput input)
    {
        LastInput = input;
        CallCount++;
        return new DailyMenuSuggestion(input.Date, Items.ToList());
    }
}

/// <summary>Predicts the last training value for every future day, so tests can choose the ranking it produces.</summary>
public sealed class LastValueDemandForecaster : IDemandForecaster
{
    public int MinHistoryDays { get; set; } = 1;

    public IReadOnlyList<int> Forecast(IReadOnlyList<int> history, int horizon) =>
        Enumerable.Repeat(history[^1], horizon).ToList();

    public IReadOnlyList<ForecastPoint> ForecastWithInterval(IReadOnlyList<int> history, int horizon) =>
        Forecast(history, horizon).Select(p => new ForecastPoint(p, p, p)).ToList();
}
