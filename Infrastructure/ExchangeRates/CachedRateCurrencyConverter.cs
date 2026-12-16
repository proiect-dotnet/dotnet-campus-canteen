using dotnet_campus_canteen.Domain.MenuItems;
using Microsoft.Extensions.Options;

namespace dotnet_campus_canteen.Infrastructure.ExchangeRates;

/// <summary>
/// <see cref="ICurrencyConverter"/> backed by the SQLite rate cache. Reads the latest cached
/// RON-per-EUR row for the configured pair and uses it when it is valid; otherwise falls back
/// to the fixed <see cref="CurrencyConversion.RonPerEur"/>. Rounding matches
/// <see cref="CurrencyConversion.RonToEur"/> (2 dp, banker's rounding).
///
/// Scoped: the effective rate is read once and memoized for the lifetime of the scope (one
/// request / one background tick), so multiple conversions do not re-query the DB and all
/// stay internally consistent. Reads never block on the network — only a local SQLite query.
/// </summary>
public class CachedRateCurrencyConverter : ICurrencyConverter
{
  private readonly IExchangeRateStore _store;
  private readonly ExchangeRateOptions _options;
  private readonly ILogger<CachedRateCurrencyConverter> _logger;

  private EffectiveExchangeRate? _effective;

  public CachedRateCurrencyConverter(
    IExchangeRateStore store,
    IOptions<ExchangeRateOptions> options,
    ILogger<CachedRateCurrencyConverter> logger)
  {
    _store = store;
    _options = options.Value;
    _logger = logger;
  }

  public decimal RonToEur(decimal ronAmount)
  {
    var rate = GetEffectiveRate().RonPerEur;
    return Math.Round(ronAmount / rate, 2, MidpointRounding.ToEven);
  }

  public EffectiveExchangeRate GetEffectiveRate()
  {
    _effective ??= ResolveEffectiveRate();
    return _effective.Value;
  }

  private EffectiveExchangeRate ResolveEffectiveRate()
  {
    try
    {
      // Sync contract mirrors CurrencyConversion.RonToEur; this is a single indexed local
      // SQLite lookup, memoized once per scope, never a network call.
      var cached = _store
        .GetLatestAsync(_options.BaseCurrency, _options.QuoteCurrency)
        .GetAwaiter()
        .GetResult();

      if (cached is not null && ExchangeRateValidation.IsPlausible(cached.RatePerBaseUnit))
      {
        return new EffectiveExchangeRate(cached.RatePerBaseUnit, ExchangeRateSource.Live);
      }

      if (cached is not null)
      {
        _logger.LogWarning(
          "Cached exchange rate {Rate} for {Base}->{Quote} is out of range; using fixed fallback {Fallback}.",
          cached.RatePerBaseUnit, _options.BaseCurrency, _options.QuoteCurrency, CurrencyConversion.RonPerEur);
      }
    }
    catch (Exception ex)
    {
      // Never let a cache read break a display conversion: fall back to the fixed rate.
      _logger.LogWarning(ex, "Could not read cached exchange rate; using fixed fallback {Fallback}.", CurrencyConversion.RonPerEur);
    }

    return new EffectiveExchangeRate(CurrencyConversion.RonPerEur, ExchangeRateSource.Fallback);
  }
}
