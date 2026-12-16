namespace dotnet_campus_canteen.Infrastructure.ExchangeRates;

/// <summary>
/// Binds the <c>ExchangeRate</c> configuration section. Controls the daily refresh poller
/// (<see cref="ExchangeRateRefreshBackgroundService"/>), which self-disables via
/// <see cref="RefreshEnabled"/> and is registered unconditionally so it simply no-ops when
/// turned off (e.g. in the Testing environment, where it must make no outbound HTTP call).
/// </summary>
public class ExchangeRateOptions
{
  public const string SectionName = "ExchangeRate";

  /// <summary>When true, the background poller fetches and caches a live rate once per interval.</summary>
  public bool RefreshEnabled { get; set; } = true;

  /// <summary>How often the poller refreshes the cached rate. Defaults to once a day.</summary>
  public int RefreshIntervalHours { get; set; } = 24;

  /// <summary>Base currency (1 unit of this). The converter reads RON per 1 EUR, so "EUR".</summary>
  public string BaseCurrency { get; set; } = "EUR";

  /// <summary>Quote currency. "RON" — the cached rate is RON per 1 EUR.</summary>
  public string QuoteCurrency { get; set; } = "RON";
}
