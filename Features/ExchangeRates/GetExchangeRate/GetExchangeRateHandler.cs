using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.MenuItems;
using dotnet_campus_canteen.Features.Common;
using dotnet_campus_canteen.Infrastructure.ExchangeRates;
using Microsoft.Extensions.Options;

namespace dotnet_campus_canteen.Features.ExchangeRates.GetExchangeRate;

/// <summary>
/// Returns the effective RON-per-EUR rate for display, reading only already-resolved state:
/// the <see cref="ICurrencyConverter"/> supplies the effective rate and its source (applying
/// the same validation/fallback logic every conversion uses), and the <see cref="IExchangeRateStore"/>
/// supplies the <c>FetchedAt</c> timestamp when a live cached row exists. Neither path makes a
/// network call — the store read is a single local SQLite lookup. For the fixed fallback there
/// is no fetch, so <c>FetchedAt</c> is <c>null</c>.
/// </summary>
public class GetExchangeRateHandler : IQueryHandler<GetExchangeRateQuery, GetExchangeRateResponse>
{
  private readonly ICurrencyConverter _converter;
  private readonly IExchangeRateStore _store;
  private readonly ExchangeRateOptions _options;

  public GetExchangeRateHandler(
    ICurrencyConverter converter,
    IExchangeRateStore store,
    IOptions<ExchangeRateOptions> options)
  {
    _converter = converter;
    _store = store;
    _options = options.Value;
  }

  public async Task<Result<GetExchangeRateResponse>> HandleAsync(GetExchangeRateQuery query)
  {
    // The converter is the single source of truth for which rate is actually in effect and
    // whether it is Live or Fallback (it validates the cached value before trusting it).
    var effective = _converter.GetEffectiveRate();

    // Only surface a timestamp when the converter is actually using the cached live rate.
    DateTimeOffset? fetchedAt = null;
    if (effective.Source == ExchangeRateSource.Live)
    {
      var cached = await _store.GetLatestAsync(_options.BaseCurrency, _options.QuoteCurrency);
      fetchedAt = cached?.FetchedAt;
    }

    var response = new GetExchangeRateResponse(
      _options.BaseCurrency,
      _options.QuoteCurrency,
      effective.RonPerEur,
      effective.Source.ToString(),
      fetchedAt);

    return Result.Success(response);
  }
}
