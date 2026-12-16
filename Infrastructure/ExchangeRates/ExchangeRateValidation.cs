namespace dotnet_campus_canteen.Infrastructure.ExchangeRates;

/// <summary>
/// Shared sanity check for a RON-per-EUR rate. Both the provider (before caching a fetched
/// value) and the converter (before trusting a stored value) use this, so an out-of-range
/// number can never flow into display from either path.
/// </summary>
public static class ExchangeRateValidation
{
  /// <summary>Exclusive lower bound for a plausible RON-per-EUR rate.</summary>
  public const decimal MinRonPerEur = 1m;

  /// <summary>Exclusive upper bound for a plausible RON-per-EUR rate.</summary>
  public const decimal MaxRonPerEur = 100m;

  /// <summary>
  /// True when <paramref name="ronPerEur"/> is a positive, finite rate strictly inside the
  /// plausible range (1 &lt; rate &lt; 100). <c>decimal</c> cannot be NaN or infinite, so the
  /// range check also rejects the garbage values a malformed parse would surface as 0 or
  /// something absurd.
  /// </summary>
  public static bool IsPlausible(decimal ronPerEur) =>
    ronPerEur > MinRonPerEur && ronPerEur < MaxRonPerEur;
}
