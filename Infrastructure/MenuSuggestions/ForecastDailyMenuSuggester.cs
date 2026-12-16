using dotnet_campus_canteen.Domain.Forecasting;
using dotnet_campus_canteen.Domain.MenuItems;
using dotnet_campus_canteen.Domain.MenuSuggestions;
using dotnet_campus_canteen.Domain.ReadyTimes;

namespace dotnet_campus_canteen.Infrastructure.MenuSuggestions;

// No new model: the score of a menu item is its existing per-product forecast (SSA, or the baseline when SSA did not
// beat it) for the target date, and DailyMenuSelector applies the stock, variety and quick/slow rules on top.
// It only reads: it never creates or changes a DailyMenu and never changes the stock.
public class ForecastDailyMenuSuggester : IDailyMenuSuggester
{
  // Preparation time of one portion at lunch with an empty queue: only used to compare dishes with each other.
  public const int ReferenceHour = 12;

  private readonly IMenuItemDemandForecaster _menuItemForecaster;
  private readonly IReadyTimeEstimator _readyTimeEstimator;
  private readonly IOrderHistoryProvider _historyProvider;
  private readonly IDemandForecaster _forecaster;
  private readonly ILogger<ForecastDailyMenuSuggester> _logger;

  public ForecastDailyMenuSuggester(
      IMenuItemDemandForecaster menuItemForecaster,
      IReadyTimeEstimator readyTimeEstimator,
      IOrderHistoryProvider historyProvider,
      IDemandForecaster forecaster,
      ILogger<ForecastDailyMenuSuggester> logger)
  {
    _menuItemForecaster = menuItemForecaster;
    _readyTimeEstimator = readyTimeEstimator;
    _historyProvider = historyProvider;
    _forecaster = forecaster;
    _logger = logger;
  }

  public DailyMenuSuggestion Suggest(DailyMenuSuggestionInput input)
  {
    if (input.MenuItems.Count == 0)
    {
      return new DailyMenuSuggestion(input.Date, []);
    }

    var portions = _menuItemForecaster.Forecast(input.MenuItems, input.DaysAhead)
      .ToDictionary(forecast => forecast.MenuItemId, forecast => forecast.Points[input.DaysAhead - 1].Predicted);

    var candidates = input.MenuItems
      .Select(item => new MenuItemCandidate(item, portions.GetValueOrDefault(item.Id), PreparationMinutes(item)))
      .ToList();

    var items = DailyMenuSelector.Select(candidates, input.Stock, input.PreviousDayMenuItemIds, input.Size, input.Ratings);
    LogEvaluation(Evaluate(input.MenuItems, input.Size));
    return new DailyMenuSuggestion(input.Date, items);
  }

  public DailyMenuSuggestionEvaluation? Evaluate(IReadOnlyCollection<MenuItem> menuItems, int size)
  {
    var histories = _historyProvider.GetDailySalesByMenuItem(menuItems.Select(item => item.Id).ToList());
    return DailyMenuSuggestionEvaluator.Evaluate(_forecaster, histories, size);
  }

  private double PreparationMinutes(MenuItem item)
  {
    var estimate = _readyTimeEstimator.Estimate(new ReadyTimeInput(1, item.Ingredients.Count, 0, ReferenceHour));
    return (estimate.FromMinutes + estimate.ToMinutes) / 2;
  }

  private void LogEvaluation(DailyMenuSuggestionEvaluation? evaluation)
  {
    if (evaluation is null)
    {
      _logger.LogInformation("Menu suggestion backtest: too little history for a holdout test");
      return;
    }

    var level = evaluation.BeatsBaselines ? LogLevel.Information : LogLevel.Warning;
    _logger.Log(level,
      "Menu suggestion backtest on {HoldoutDays} synthetic days, top {Size}: model overlap {ModelOverlap:P1}, same weekday last week {SameWeekdayOverlap:P1}, most sold {MostSoldOverlap:P1}, beatsBaselines {BeatsBaselines}",
      evaluation.HoldoutDays, evaluation.Size, evaluation.ModelOverlap, evaluation.SameWeekdayOverlap, evaluation.MostSoldOverlap, evaluation.BeatsBaselines);
  }
}
