using dotnet_campus_canteen.Domain.Common;

namespace dotnet_campus_canteen.Infrastructure.ExchangeRates;

/// <summary>
/// Fetches a validated RON-per-EUR rate from an external source. Implementations must treat
/// the response as untrusted data and return a <see cref="Result{T}"/> failure (never throw)
/// when the source is unreachable, slow, or returns a value outside a sane range.
/// </summary>
public interface IExchangeRateProvider
{
  /// <summary>
  /// Returns how many RON equal one EUR (RON per 1 EUR), or a failure if the rate could not
  /// be fetched and validated.
  /// </summary>
  Task<Result<decimal>> GetRonPerEurAsync(CancellationToken cancellationToken = default);
}
