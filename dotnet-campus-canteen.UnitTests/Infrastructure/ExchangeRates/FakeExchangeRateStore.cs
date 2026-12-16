using dotnet_campus_canteen.Infrastructure.ExchangeRates;

namespace dotnet_campus_canteen.UnitTests.Infrastructure.ExchangeRates;

/// <summary>
/// In-memory <see cref="IExchangeRateStore"/> for converter unit tests. Holds a single row
/// and optionally throws on read to exercise the converter's defensive fallback.
/// </summary>
public sealed class FakeExchangeRateStore : IExchangeRateStore
{
  private CachedExchangeRate? _row;
  public bool ThrowOnRead { get; set; }

  public FakeExchangeRateStore(CachedExchangeRate? seed = null) => _row = seed;

  public static FakeExchangeRateStore WithRate(decimal ronPerEur, string baseCurrency = "EUR", string quoteCurrency = "RON") =>
    new(new CachedExchangeRate
    {
      Id = 1,
      Base = baseCurrency,
      Quote = quoteCurrency,
      RatePerBaseUnit = ronPerEur,
      FetchedAt = DateTimeOffset.UtcNow,
    });

  public Task<CachedExchangeRate?> GetLatestAsync(string baseCurrency, string quoteCurrency, CancellationToken cancellationToken = default)
  {
    if (ThrowOnRead)
    {
      throw new InvalidOperationException("store unavailable");
    }

    var match = _row is not null && _row.Base == baseCurrency && _row.Quote == quoteCurrency ? _row : null;
    return Task.FromResult(match);
  }

  public Task UpsertAsync(string baseCurrency, string quoteCurrency, decimal ratePerBaseUnit, DateTimeOffset fetchedAt, CancellationToken cancellationToken = default)
  {
    _row = new CachedExchangeRate
    {
      Id = 1,
      Base = baseCurrency,
      Quote = quoteCurrency,
      RatePerBaseUnit = ratePerBaseUnit,
      FetchedAt = fetchedAt,
    };
    return Task.CompletedTask;
  }
}
