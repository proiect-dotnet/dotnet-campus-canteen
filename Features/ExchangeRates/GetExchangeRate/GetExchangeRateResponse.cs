namespace dotnet_campus_canteen.Features.ExchangeRates.GetExchangeRate;

/// <summary>
/// The current effective RON &lt;-&gt; EUR rate for display-only conversion in the UI.
///
/// <paramref name="RonPerEur"/> is RON per 1 EUR, matching the backend converter, so the UI
/// computes an approximate EUR figure as <c>EUR = ronAmount / RonPerEur</c>. This is a
/// display rate only; canonical amounts always stay in RON.
/// </summary>
/// <param name="Base">The base currency (1 unit of this). Always "EUR".</param>
/// <param name="Quote">The quote currency. Always "RON".</param>
/// <param name="RonPerEur">How many RON equal one EUR (the effective rate in use).</param>
/// <param name="Source">"Live" when the rate came from the cached fetched value, "Fallback" when it is the fixed 5.0 default.</param>
/// <param name="FetchedAt">When the live rate was fetched and cached; <c>null</c> for the fixed fallback (no fetch happened).</param>
public record GetExchangeRateResponse(
  string Base,
  string Quote,
  decimal RonPerEur,
  string Source,
  DateTimeOffset? FetchedAt);
