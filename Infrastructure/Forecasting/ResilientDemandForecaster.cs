using dotnet_campus_canteen.Domain.Forecasting;

namespace dotnet_campus_canteen.Infrastructure.Forecasting;

/// <summary>
/// Wraps the ML (SSA) demand forecaster so an ML.NET failure never takes the forecast
/// endpoints down. SSA relies on native MKL/time-series code (<c>FftUtils</c>) that can
/// fail to load on some platforms (for example arm64 macOS); when a forecast call throws,
/// this logs once and returns a <see cref="BaselineForecaster"/> result ("same weekday
/// last week") instead. On the happy path it is fully transparent, so the existing
/// accuracy-based SSA-vs-baseline selection in <see cref="MenuItemDemandForecaster"/> is
/// unchanged. The failure fallback is visible only in logs (response shapes are untouched).
/// </summary>
public sealed class ResilientDemandForecaster : IDemandForecaster
{
  private readonly IDemandForecaster _inner;
  private readonly ILogger<ResilientDemandForecaster> _logger;
  private bool _warned;

  public ResilientDemandForecaster(IDemandForecaster inner, ILogger<ResilientDemandForecaster> logger)
  {
    _inner = inner;
    _logger = logger;
  }

  public int MinHistoryDays => _inner.MinHistoryDays;

  public IReadOnlyList<int> Forecast(IReadOnlyList<int> history, int horizon)
  {
    try
    {
      return _inner.Forecast(history, horizon);
    }
    catch (Exception ex)
    {
      WarnOnce(ex);
      return BaselineForecaster.Forecast(history, horizon).Select(p => p.Predicted).ToList();
    }
  }

  public IReadOnlyList<ForecastPoint> ForecastWithInterval(IReadOnlyList<int> history, int horizon)
  {
    try
    {
      return _inner.ForecastWithInterval(history, horizon);
    }
    catch (Exception ex)
    {
      WarnOnce(ex);
      return BaselineForecaster.Forecast(history, horizon);
    }
  }

  private void WarnOnce(Exception ex)
  {
    if (_warned)
    {
      return;
    }

    _warned = true;
    _logger.LogWarning(ex, "Demand forecasting ML model failed; falling back to the baseline forecaster. {Message}", ex.Message);
  }
}
