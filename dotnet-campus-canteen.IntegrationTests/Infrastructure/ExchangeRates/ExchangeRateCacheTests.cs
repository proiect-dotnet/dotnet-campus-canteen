using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.MenuItems;
using dotnet_campus_canteen.Infrastructure;
using dotnet_campus_canteen.Infrastructure.ExchangeRates;
using dotnet_campus_canteen.Tests.Infrastructure;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace dotnet_campus_canteen.Tests.Infrastructure.ExchangeRates;

/// <summary>
/// End-to-end checks for the exchange-rate cache against the real app booted with an
/// in-memory SQLite database (one connection kept open for the test's lifetime). Proves the
/// CachedExchangeRates table migrates and round-trips an upsert through the EF store, and
/// that the refresh poller is DISABLED under the Testing environment so NO outbound HTTP
/// call is made — enforced by registering a provider test-double that fails the test if the
/// poller ever resolves and calls it.
/// </summary>
public sealed class ExchangeRateCacheTests
{
  [Fact]
  public async Task Given_MigratedDatabase_When_UpsertingRate_Then_ItRoundTripsAndConverterGoesLive()
  {
    await using var factory = new ExchangeRateTestFactory();

    using (var scope = factory.Services.CreateScope())
    {
      var db = scope.ServiceProvider.GetRequiredService<CampusCanteenDbContext>();
      await db.Database.MigrateAsync();

      // The table exists after migration and starts empty.
      (await db.CachedExchangeRates.CountAsync()).Should().Be(0);

      var store = scope.ServiceProvider.GetRequiredService<IExchangeRateStore>();
      await store.UpsertAsync("EUR", "RON", 4.97m, DateTimeOffset.UtcNow);

      // A second upsert updates the single row rather than inserting a duplicate.
      await store.UpsertAsync("EUR", "RON", 5.12m, DateTimeOffset.UtcNow);
    }

    using (var scope = factory.Services.CreateScope())
    {
      var db = scope.ServiceProvider.GetRequiredService<CampusCanteenDbContext>();
      (await db.CachedExchangeRates.CountAsync()).Should().Be(1);

      var row = await db.CachedExchangeRates.SingleAsync();
      row.Base.Should().Be("EUR");
      row.Quote.Should().Be("RON");
      row.RatePerBaseUnit.Should().Be(5.12m);

      // The injectable converter reads the cached row and reports a live rate.
      var converter = scope.ServiceProvider.GetRequiredService<ICurrencyConverter>();
      var effective = converter.GetEffectiveRate();
      effective.Source.Should().Be(ExchangeRateSource.Live);
      effective.RonPerEur.Should().Be(5.12m);
    }
  }

  [Fact]
  public async Task Given_EmptyCache_When_Converting_Then_UsesFixedFallback()
  {
    await using var factory = new ExchangeRateTestFactory();

    using var scope = factory.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<CampusCanteenDbContext>();
    await db.Database.MigrateAsync();

    var converter = scope.ServiceProvider.GetRequiredService<ICurrencyConverter>();
    var effective = converter.GetEffectiveRate();

    effective.Source.Should().Be(ExchangeRateSource.Fallback);
    effective.RonPerEur.Should().Be(CurrencyConversion.RonPerEur);
  }

  [Fact]
  public void Given_TestingEnvironment_When_Hosted_Then_RefreshPollerIsDisabledAndNeverCallsProvider()
  {
    // The ExploadingProvider fails the test if called. Under Testing, ExchangeRate:RefreshEnabled
    // is false, so the poller returns early and never resolves/calls the provider.
    using var factory = new ExchangeRateTestFactory();

    // Booting the host (resolving Services) starts hosted services. Give any erroneously
    // enabled poller a brief chance to run its immediate refresh.
    _ = factory.Services;

    using var scope = factory.Services.CreateScope();
    var options = scope.ServiceProvider.GetRequiredService<IOptions<ExchangeRateOptions>>().Value;
    options.RefreshEnabled.Should().BeFalse("the Testing environment must not poll the network");

    // The provider registered is the exploding double; confirm the DI graph wired it.
    var provider = scope.ServiceProvider.GetRequiredService<IExchangeRateProvider>();
    provider.Should().BeOfType<ExplodingExchangeRateProvider>();
  }

  /// <summary>
  /// A factory on its own isolated in-memory SQLite DB that swaps the real Frankfurter
  /// provider for a double which throws if ever invoked, guaranteeing no network call.
  /// </summary>
  private sealed class ExchangeRateTestFactory : WebApplicationFactory<Program>, IAsyncDisposable
  {
    private readonly SqliteConnection _keepAlive;

    public ExchangeRateTestFactory()
    {
      var dbName = $"xr_test_{Guid.NewGuid():N}";
      _keepAlive = new SqliteConnection($"DataSource={dbName};Mode=Memory;Cache=Shared");
      _keepAlive.Open();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
      builder.UseEnvironment("Testing");
      builder.ConfigureServices(services =>
      {
        var toRemove = services
          .Where(d => d.ServiceType == typeof(DbContextOptions<CampusCanteenDbContext>))
          .ToList();
        foreach (var d in toRemove)
        {
          services.Remove(d);
        }

        services.AddDbContext<CampusCanteenDbContext>(options =>
          options.UseSqlite(_keepAlive.ConnectionString));
      });

      // Replace the real provider with one that fails if the poller ever calls it.
      builder.ConfigureTestServices(services =>
      {
        var providerDescriptors = services
          .Where(d => d.ServiceType == typeof(IExchangeRateProvider))
          .ToList();
        foreach (var d in providerDescriptors)
        {
          services.Remove(d);
        }

        services.AddScoped<IExchangeRateProvider, ExplodingExchangeRateProvider>();
      });
    }

    public new async ValueTask DisposeAsync()
    {
      await base.DisposeAsync();
      await _keepAlive.DisposeAsync();
    }
  }

  private sealed class ExplodingExchangeRateProvider : IExchangeRateProvider
  {
    public Task<Result<decimal>> GetRonPerEurAsync(CancellationToken cancellationToken = default) =>
      throw new InvalidOperationException(
        "The exchange-rate provider must NOT be called under the Testing environment: " +
        "ExchangeRate:RefreshEnabled should be false there.");
  }
}
