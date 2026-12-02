using dotnet_campus_canteen.Domain.ReadyTimes;

namespace dotnet_campus_canteen.Infrastructure.ReadyTimes;

/// <summary>
/// Wraps the ML (SDCA) ready-time estimator so that ML.NET never takes the feature down.
/// The primary estimator is built lazily, because <see cref="SdcaReadyTimeEstimator"/>
/// trains in its constructor and that training can fail when native MKL/OpenMP libraries
/// are unavailable (for example on some macOS setups). If building the primary throws, or
/// a later <see cref="Estimate"/> call throws, this logs once and then permanently delegates
/// to the non-ML <see cref="HeuristicReadyTimeEstimator"/>. Construction of this type never
/// touches ML.NET, so it is always safe to register in DI.
/// </summary>
public sealed class ResilientReadyTimeEstimator : IReadyTimeEstimator
{
  private readonly Func<IReadyTimeEstimator> _primaryFactory;
  private readonly IReadyTimeEstimator _fallback;
  private readonly ILogger<ResilientReadyTimeEstimator> _logger;
  private readonly object _gate = new();

  private IReadyTimeEstimator? _primary;
  private bool _initialized;
  private bool _degraded;

  public ResilientReadyTimeEstimator(
    Func<IReadyTimeEstimator> primaryFactory,
    IReadyTimeEstimator fallback,
    ILogger<ResilientReadyTimeEstimator> logger)
  {
    _primaryFactory = primaryFactory;
    _fallback = fallback;
    _logger = logger;
  }

  public ReadyTimeEstimate Estimate(ReadyTimeInput input)
  {
    var primary = GetPrimaryOrNull();
    if (primary is null)
    {
      return _fallback.Estimate(input);
    }

    try
    {
      return primary.Estimate(input);
    }
    catch (Exception ex)
    {
      Degrade("Ready-time ML estimate failed; using the heuristic fallback from now on.", ex);
      return _fallback.Estimate(input);
    }
  }

  // Builds the primary estimator once. A build failure degrades permanently to the fallback.
  private IReadyTimeEstimator? GetPrimaryOrNull()
  {
    lock (_gate)
    {
      if (_initialized)
      {
        return _degraded ? null : _primary;
      }

      _initialized = true;
      try
      {
        _primary = _primaryFactory();
        return _primary;
      }
      catch (Exception ex)
      {
        Degrade("Ready-time ML model could not be initialized; using the heuristic fallback.", ex);
        return null;
      }
    }
  }

  private void Degrade(string message, Exception ex)
  {
    lock (_gate)
    {
      if (_degraded)
      {
        return;
      }

      _degraded = true;
      _primary = null;
      _logger.LogWarning(ex, "{Message}", message);
    }
  }
}
