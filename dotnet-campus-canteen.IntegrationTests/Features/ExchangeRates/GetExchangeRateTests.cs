using System.Net;
using System.Net.Http.Json;
using dotnet_campus_canteen.Domain.MenuItems;
using dotnet_campus_canteen.Features.ExchangeRates.GetExchangeRate;
using dotnet_campus_canteen.Infrastructure.ExchangeRates;
using dotnet_campus_canteen.Tests.Infrastructure;
using FluentAssertions;

namespace dotnet_campus_canteen.Tests.Features.ExchangeRates;

/// <summary>
/// End-to-end checks for GET /api/v1/exchange-rate against the real app on an in-memory
/// SQLite database. With no cached row the endpoint reports the fixed 5.0 fallback; after a
/// row is seeded it reports that live rate and its fetch time. The endpoint is anonymous
/// (public display data), matching the other read endpoints.
/// </summary>
public class GetExchangeRateTests : IntegrationTestBase
{
  [Fact]
  public async Task Given_NoCachedRate_When_GetExchangeRate_Then_Returns200WithFixedFallback()
  {
    // Act
    var response = await Client.GetAsync("/api/v1/exchange-rate");

    // Assert
    response.StatusCode.Should().Be(HttpStatusCode.OK);
    var body = await response.Content.ReadFromJsonAsync<GetExchangeRateResponse>();
    body.Should().NotBeNull();
    body!.Base.Should().Be("EUR");
    body.Quote.Should().Be("RON");
    body.RonPerEur.Should().Be(CurrencyConversion.RonPerEur); // 5.0
    body.Source.Should().Be("Fallback");
    body.FetchedAt.Should().BeNull();
  }

  [Fact]
  public async Task Given_SeededCachedRate_When_GetExchangeRate_Then_Returns200WithLiveRate()
  {
    // Arrange: seed a cached row directly into the same in-memory DB the app reads.
    var fetchedAt = new DateTimeOffset(2026, 1, 15, 8, 0, 0, TimeSpan.Zero);
    using (var scope = CreateDbScope())
    {
      scope.Db.CachedExchangeRates.Add(new CachedExchangeRate
      {
        Base = "EUR",
        Quote = "RON",
        RatePerBaseUnit = 4.97m,
        FetchedAt = fetchedAt,
      });
      await scope.Db.SaveChangesAsync();
    }

    // Act
    var response = await Client.GetAsync("/api/v1/exchange-rate");

    // Assert
    response.StatusCode.Should().Be(HttpStatusCode.OK);
    var body = await response.Content.ReadFromJsonAsync<GetExchangeRateResponse>();
    body.Should().NotBeNull();
    body!.Base.Should().Be("EUR");
    body.Quote.Should().Be("RON");
    body.RonPerEur.Should().Be(4.97m);
    body.Source.Should().Be("Live");
    body.FetchedAt.Should().Be(fetchedAt);
  }
}
