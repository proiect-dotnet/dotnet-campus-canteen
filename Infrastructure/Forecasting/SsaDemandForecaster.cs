using dotnet_campus_canteen.Domain.Forecasting;
using Microsoft.ML;
using Microsoft.ML.Transforms.TimeSeries;

namespace dotnet_campus_canteen.Infrastructure.Forecasting;

public class SsaDemandForecaster : IDemandForecaster
{
  public const int DefaultWindowSize = 28;

  public const int DefaultSeriesLength = 56;

  public const float ConfidenceLevel = 0.95f;

  private readonly int _windowSize;
  private readonly int _seriesLength;
  private readonly int? _rank;

  public SsaDemandForecaster(int windowSize = DefaultWindowSize, int seriesLength = DefaultSeriesLength, int? rank = null)
  {
    _windowSize = windowSize;
    _seriesLength = seriesLength;
    _rank = rank;
  }

  // ML.NET rejects trainSize <= 2 * windowSize at Fit, even though its XML docs say "at least twice".
  public int MinHistoryDays => 2 * _windowSize + 1;

  public IReadOnlyList<int> Forecast(IReadOnlyList<int> history, int horizon)
  {
    return ForecastWithInterval(history, horizon).Select(p => p.Predicted).ToList();
  }

  public IReadOnlyList<ForecastPoint> ForecastWithInterval(IReadOnlyList<int> history, int horizon)
  {
    if (horizon <= 0)
    {
      throw new ArgumentOutOfRangeException(nameof(horizon), "Horizon must be positive.");
    }

    if (history.Count < MinHistoryDays)
    {
      throw new ArgumentException($"History must contain more than {2 * _windowSize} days.", nameof(history));
    }

    var ml = new MLContext(seed: 0);
    var data = ml.Data.LoadFromEnumerable(history.Select(h => new DemandInput { Orders = h }));

    var pipeline = ml.Forecasting.ForecastBySsa(
      outputColumnName: nameof(DemandForecastOutput.Forecast),
      inputColumnName: nameof(DemandInput.Orders),
      windowSize: _windowSize,
      seriesLength: _seriesLength,
      trainSize: history.Count,
      horizon: horizon,
      rankSelectionMethod: _rank.HasValue ? RankSelectionMethod.Fixed : RankSelectionMethod.Exact,
      rank: _rank,
      confidenceLowerBoundColumn: nameof(DemandForecastOutput.LowerBound),
      confidenceUpperBoundColumn: nameof(DemandForecastOutput.UpperBound),
      confidenceLevel: ConfidenceLevel);

    var model = pipeline.Fit(data);
    using var engine = model.CreateTimeSeriesEngine<DemandInput, DemandForecastOutput>(ml);
    var prediction = engine.Predict();

    return prediction.Forecast
      .Select((value, i) =>
      {
        var predicted = RoundAndClamp(value);
        return new ForecastPoint(
          predicted,
          Math.Min(predicted, RoundAndClamp(prediction.LowerBound[i])),
          Math.Max(predicted, RoundAndClamp(prediction.UpperBound[i])));
      })
      .ToList();
  }

  private static int RoundAndClamp(float value)
  {
    return float.IsFinite(value) ? Math.Max(0, (int)Math.Round(value)) : 0;
  }
}
