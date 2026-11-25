namespace dotnet_campus_canteen.Domain.Forecasting;

public static class ForecastEvaluator
{
  public const int DefaultHoldoutDays = 14;
  
  public static ForecastEvaluation Evaluate(IDemandForecaster forecaster, IReadOnlyList<int> history, int holdoutDays = DefaultHoldoutDays)
  {
    // Require the holdout period plus at least one extra full week (7 days) of training data.
    if (holdoutDays <= 0 || history.Count <= holdoutDays + 7)
    {
      throw new ArgumentOutOfRangeException(nameof(holdoutDays), "History must be longer than the holdout period plus one week.");
    }

    var train = history.Take(history.Count - holdoutDays).ToList();
    var actual = history.Skip(history.Count - holdoutDays).ToList();

    var modelPrediction = forecaster.Forecast(train, holdoutDays);
    var baselinePrediction = SameWeekdayLastWeek(train, holdoutDays);

    return new ForecastEvaluation(holdoutDays, MeanAbsoluteError(actual, modelPrediction), MeanAbsoluteError(actual, baselinePrediction));
  }
  
  public static bool CanEvaluate(IDemandForecaster forecaster, int historyDays, int holdoutDays = DefaultHoldoutDays)
  {
    // Same rule as Evaluate: need the holdout plus a full extra week, and enough training days for the forecaster.
    return historyDays > holdoutDays + 7 && historyDays - holdoutDays >= forecaster.MinHistoryDays;
  }

  public static ForecastEvaluationReport EvaluateAll(IDemandForecaster forecaster, IReadOnlyList<int> totalHistory, IReadOnlyList<MenuItemSalesHistory> menuItems, int holdoutDays = DefaultHoldoutDays)
  {
    var evaluations = menuItems
      .Select(item => new MenuItemEvaluation(item.MenuItemId, EvaluateIfPossible(forecaster, item.History.Select(h => h.Orders).ToList(), holdoutDays)))
      .ToList();

    return new ForecastEvaluationReport(EvaluateIfPossible(forecaster, totalHistory, holdoutDays), evaluations);
  }

  private static ForecastEvaluation? EvaluateIfPossible(IDemandForecaster forecaster, IReadOnlyList<int> history, int holdoutDays)
  {
    return CanEvaluate(forecaster, history.Count, holdoutDays) ? Evaluate(forecaster, history, holdoutDays) : null;
  }

  public static IReadOnlyList<int> SameWeekdayLastWeek(IReadOnlyList<int> history, int horizon)
  {
    // Repeats the most recent 7-day week (one full weekly cycle) across the forecast horizon.
    if (history.Count < 7)
    {
      throw new ArgumentException("History must contain at least one full week.", nameof(history));
    }

    var lastWeek = history.Skip(history.Count - 7).ToList();
    return Enumerable.Range(0, horizon).Select(i => lastWeek[i % 7]).ToList();
  }

  public static double MeanAbsoluteError(IReadOnlyList<int> actual, IReadOnlyList<int> predicted)
  {
    if (actual.Count != predicted.Count || actual.Count == 0)
    {
      throw new ArgumentException("Actual and predicted series must be non-empty and of equal length.");
    }

    return actual.Zip(predicted, (a, p) => (double)Math.Abs(a - p)).Average();
  }
}
