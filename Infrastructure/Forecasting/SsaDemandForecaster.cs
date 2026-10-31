using dotnet_campus_canteen.Domain.Forecasting;
using Microsoft.ML;
using Microsoft.ML.Transforms.TimeSeries;

namespace dotnet_campus_canteen.Infrastructure.Forecasting;

public class SsaDemandForecaster : IDemandForecaster
{
  public const int DefaultWindowSize = 28;
  
  public const int DefaultSeriesLength = 56;

  private readonly int _windowSize;
  private readonly int _seriesLength;
  private readonly int? _rank;

  public SsaDemandForecaster(int windowSize = DefaultWindowSize, int seriesLength = DefaultSeriesLength, int? rank = null)
  {
    _windowSize = windowSize;
    _seriesLength = seriesLength;
    _rank = rank;
  }

  public IReadOnlyList<int> Forecast(IReadOnlyList<int> history, int horizon)
  {
    if (horizon <= 0)
    {
      throw new ArgumentOutOfRangeException(nameof(horizon), "Horizon must be positive.");
    }
    
    if (history.Count <= 2 * _windowSize)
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
      rank: _rank);

    var model = pipeline.Fit(data);
    using var engine = model.CreateTimeSeriesEngine<DemandInput, DemandForecastOutput>(ml);
    var prediction = engine.Predict();

    return prediction.Forecast
      .Select(v => float.IsFinite(v) ? Math.Max(0, (int)Math.Round(v)) : 0)
      .ToList();
  }
}
