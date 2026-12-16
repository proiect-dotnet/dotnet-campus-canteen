namespace dotnet_campus_canteen.Infrastructure.ExchangeRates;

/// <summary>
/// Reads and upserts the single cached RON-per-EUR row for a currency pair. Abstracts the
/// DB so the converter can read the latest rate and the poller can upsert it, while unit
/// tests substitute an in-memory fake. Implementations never throw for a missing row; a
/// missing or unreadable rate surfaces as <c>null</c> so callers fall back.
/// </summary>
public interface IExchangeRateStore
{
  /// <summary>
  /// Returns the latest cached rate for the given pair, or <c>null</c> if none is stored or
  /// the stored value is unreadable.
  /// </summary>
  Task<CachedExchangeRate?> GetLatestAsync(string baseCurrency, string quoteCurrency, CancellationToken cancellationToken = default);

  /// <summary>
  /// Inserts or updates the single row for the pair with the new rate and fetch time.
  /// </summary>
  Task UpsertAsync(string baseCurrency, string quoteCurrency, decimal ratePerBaseUnit, DateTimeOffset fetchedAt, CancellationToken cancellationToken = default);
}
