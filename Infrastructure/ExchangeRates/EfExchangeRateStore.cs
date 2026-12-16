using Microsoft.EntityFrameworkCore;

namespace dotnet_campus_canteen.Infrastructure.ExchangeRates;

/// <summary>
/// EF Core + SQLite implementation of <see cref="IExchangeRateStore"/> over
/// <see cref="CampusCanteenDbContext"/>. Keeps a single logical row per currency pair.
/// </summary>
public class EfExchangeRateStore : IExchangeRateStore
{
  private readonly CampusCanteenDbContext _dbContext;

  public EfExchangeRateStore(CampusCanteenDbContext dbContext)
  {
    _dbContext = dbContext;
  }

  public async Task<CachedExchangeRate?> GetLatestAsync(string baseCurrency, string quoteCurrency, CancellationToken cancellationToken = default)
  {
    // One logical row per pair (unique index on Base+Quote), so no ordering is needed.
    return await _dbContext.CachedExchangeRates
      .AsNoTracking()
      .FirstOrDefaultAsync(r => r.Base == baseCurrency && r.Quote == quoteCurrency, cancellationToken);
  }

  public async Task UpsertAsync(string baseCurrency, string quoteCurrency, decimal ratePerBaseUnit, DateTimeOffset fetchedAt, CancellationToken cancellationToken = default)
  {
    var existing = await _dbContext.CachedExchangeRates
      .FirstOrDefaultAsync(r => r.Base == baseCurrency && r.Quote == quoteCurrency, cancellationToken);

    if (existing is null)
    {
      _dbContext.CachedExchangeRates.Add(new CachedExchangeRate
      {
        Base = baseCurrency,
        Quote = quoteCurrency,
        RatePerBaseUnit = ratePerBaseUnit,
        FetchedAt = fetchedAt,
      });
    }
    else
    {
      existing.RatePerBaseUnit = ratePerBaseUnit;
      existing.FetchedAt = fetchedAt;
    }

    await _dbContext.SaveChangesAsync(cancellationToken);
  }
}
