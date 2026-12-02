using dotnet_campus_canteen.Domain.Forecasting;

namespace dotnet_campus_canteen.Domain.MenuSuggestions;

// Backtest of the ranking used by the suggestion: train on all but the last held-out days, then compare, day by day,
// the top N of each ranking with the N items that really sold best. Stock and variety rules are left out on purpose:
// past sales do not depend on them, so they cannot be scored this way.
public static class DailyMenuSuggestionEvaluator
{
  public static DailyMenuSuggestionEvaluation? Evaluate(IDemandForecaster forecaster, IReadOnlyList<MenuItemSalesHistory> histories, int size, int holdoutDays = ForecastEvaluator.DefaultHoldoutDays)
  {
    // Each history needs the holdout period plus at least one extra full week (7 days) of training data to backtest.
    if (histories.Count == 0 || size <= 0 || holdoutDays <= 0 || histories.Any(h => h.History.Count <= holdoutDays + 7))
    {
      return null;
    }

    var actual = new List<IReadOnlyList<int>>();
    var model = new List<IReadOnlyList<int>>();
    var sameWeekday = new List<IReadOnlyList<int>>();
    var mostSold = new List<IReadOnlyList<int>>();
    foreach (var item in histories)
    {
      var series = item.History.Select(h => h.Orders).ToList();
      var train = series.Take(series.Count - holdoutDays).ToList();
      actual.Add(series.Skip(series.Count - holdoutDays).ToList());

      // Same rule as the per-product forecast: SSA when there is enough history, otherwise the baseline forecast.
      model.Add(train.Count >= forecaster.MinHistoryDays
        ? forecaster.Forecast(train, holdoutDays)
        : BaselineForecaster.Forecast(train, holdoutDays).Select(p => p.Predicted).ToList());

      // Baseline 1: the items that sold best on the same weekday last week.
      sameWeekday.Add(ForecastEvaluator.SameWeekdayLastWeek(train, holdoutDays));

      // Baseline 2: the items that sold most over the whole training period.
      mostSold.Add(Enumerable.Repeat(train.Sum(), holdoutDays).ToList());
    }

    var n = Math.Min(size, histories.Count);
    return new DailyMenuSuggestionEvaluation(
      holdoutDays,
      n,
      AverageOverlap(model, actual, n, holdoutDays),
      AverageOverlap(sameWeekday, actual, n, holdoutDays),
      AverageOverlap(mostSold, actual, n, holdoutDays));
  }

  private static double AverageOverlap(IReadOnlyList<IReadOnlyList<int>> predicted, IReadOnlyList<IReadOnlyList<int>> actual, int n, int days)
  {
    return Enumerable.Range(0, days)
      .Average(day =>
      {
        var realTop = TopN(actual, day, n);
        return TopN(predicted, day, n).Count(realTop.Contains) / (double)n;
      });
  }

  // Ties are broken by position (the histories come in menu item id order), the same way for every ranking.
  private static HashSet<int> TopN(IReadOnlyList<IReadOnlyList<int>> values, int day, int n)
  {
    return Enumerable.Range(0, values.Count)
      .OrderByDescending(item => values[item][day])
      .ThenBy(item => item)
      .Take(n)
      .ToHashSet();
  }
}
