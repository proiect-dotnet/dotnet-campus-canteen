namespace dotnet_campus_canteen.Infrastructure.ExchangeRates;

/// <summary>
/// Persistence type for the daily-polled FX rate used by the display-only RON -> EUR
/// conversion. A single logical row per Base/Quote pair (unique index) is upserted by
/// <c>ExchangeRateRefreshBackgroundService</c>. The cached value survives restarts so the
/// app shows a live-ish rate without blocking on the network; when no row exists or the
/// stored value is invalid, callers fall back to <c>CurrencyConversion.RonPerEur</c>.
///
/// Canonical amounts always stay in RON. This cache only affects the approximate EUR
/// figure shown next to a RON amount; it never changes a persisted order/menu amount.
/// </summary>
public class CachedExchangeRate
{
  /// <summary>Surrogate key. The Base/Quote pair carries a unique index.</summary>
  public int Id { get; set; }

  /// <summary>Base currency (1 unit of this), e.g. "EUR".</summary>
  public string Base { get; set; } = string.Empty;

  /// <summary>Quote currency, e.g. "RON".</summary>
  public string Quote { get; set; } = string.Empty;

  /// <summary>How many Quote units equal one Base unit (RON per 1 EUR).</summary>
  public decimal RatePerBaseUnit { get; set; }

  /// <summary>When this rate was fetched and cached.</summary>
  public DateTimeOffset FetchedAt { get; set; }
}
