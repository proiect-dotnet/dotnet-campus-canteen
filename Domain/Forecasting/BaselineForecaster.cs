namespace dotnet_campus_canteen.Domain.Forecasting;

// Used for a cold start and for a product whose model does not beat the baseline.
public static class BaselineForecaster
{
  private const int DaysPerWeek = 7;
  private const double Z95 = 1.96;

  public static IReadOnlyList<ForecastPoint> Forecast(IReadOnlyList<int> history, int horizon)
  {
    var predictions = history.Count >= DaysPerWeek
      ? ForecastEvaluator.SameWeekdayLastWeek(history, horizon)
      : Enumerable.Repeat(history.Count == 0 ? 0 : (int)Math.Round(history.Average()), horizon).ToList();

    var margin = Z95 * ErrorSpread(history);
    return predictions
      .Select(p => new ForecastPoint(p, (int)Math.Round(Math.Max(0, p - margin)), (int)Math.Round(p + margin)))
      .ToList();
  }

  // Interval with a normal approximation: past errors of the same rule when they exist, otherwise the spread of the history.
  private static double ErrorSpread(IReadOnlyList<int> history)
  {
    // Need at least one full week of lagged errors (DaysPerWeek) plus 2 more days so the squared-error average is meaningful.
    if (history.Count >= DaysPerWeek + 2)
    {
      var errors = Enumerable.Range(DaysPerWeek, history.Count - DaysPerWeek).Select(i => (double)(history[i] - history[i - DaysPerWeek]));
      return Math.Sqrt(errors.Average(e => e * e));
    }

    if (history.Count == 0)
    {
      return 0;
    }

    var average = history.Average();
    return Math.Sqrt(history.Average(h => (h - average) * (h - average)));
  }
}
