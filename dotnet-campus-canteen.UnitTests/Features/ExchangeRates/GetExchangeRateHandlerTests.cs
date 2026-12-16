using dotnet_campus_canteen.Domain.MenuItems;
using dotnet_campus_canteen.Features.ExchangeRates.GetExchangeRate;
using dotnet_campus_canteen.Infrastructure.ExchangeRates;
using dotnet_campus_canteen.UnitTests.Infrastructure.ExchangeRates;
using FluentAssertions;
using Microsoft.Extensions.Options;

namespace dotnet_campus_canteen.UnitTests.Features.ExchangeRates;

/// <summary>
/// The GetExchangeRate query handler surfaces the effective rate + source that the
/// <see cref="ICurrencyConverter"/> already resolved, and attaches the cached FetchedAt
/// timestamp only when the rate is Live. It never triggers a network fetch.
/// </summary>
public class GetExchangeRateHandlerTests
{
  private static readonly ExchangeRateOptions Options = new()
  {
    BaseCurrency = "EUR",
    QuoteCurrency = "RON",
  };

  private static GetExchangeRateHandler Build(ICurrencyConverter converter, IExchangeRateStore store) =>
    new(converter, store, Microsoft.Extensions.Options.Options.Create(Options));

  [Fact]
  public async Task Given_LiveCachedRate_When_Handling_Then_ReturnsLiveRateWithTimestamp()
  {
    var fetchedAt = new DateTimeOffset(2026, 1, 15, 8, 0, 0, TimeSpan.Zero);
    var store = new FakeExchangeRateStore(new CachedExchangeRate
    {
      Id = 1,
      Base = "EUR",
      Quote = "RON",
      RatePerBaseUnit = 4.97m,
      FetchedAt = fetchedAt,
    });
    var converter = new FakeCurrencyConverter(new EffectiveExchangeRate(4.97m, ExchangeRateSource.Live));
    var handler = Build(converter, store);

    var result = await handler.HandleAsync(new GetExchangeRateQuery());

    result.IsSuccess.Should().BeTrue();
    result.Value.Should().BeEquivalentTo(new GetExchangeRateResponse(
      "EUR", "RON", 4.97m, "Live", fetchedAt));
  }

  [Fact]
  public async Task Given_NoCachedRate_When_Handling_Then_ReturnsFixedFallbackWithNullTimestamp()
  {
    var store = new FakeExchangeRateStore();
    var converter = new FakeCurrencyConverter(
      new EffectiveExchangeRate(CurrencyConversion.RonPerEur, ExchangeRateSource.Fallback));
    var handler = Build(converter, store);

    var result = await handler.HandleAsync(new GetExchangeRateQuery());

    result.IsSuccess.Should().BeTrue();
    result.Value.Base.Should().Be("EUR");
    result.Value.Quote.Should().Be("RON");
    result.Value.RonPerEur.Should().Be(5.0m);
    result.Value.Source.Should().Be("Fallback");
    result.Value.FetchedAt.Should().BeNull();
  }

  [Fact]
  public async Task Given_FallbackSource_When_Handling_Then_DoesNotReadTheStore()
  {
    // A Fallback result means no live row is trusted, so the handler must not query the store
    // for a timestamp. ThrowOnRead proves the store is never touched on the fallback path.
    var store = new FakeExchangeRateStore { ThrowOnRead = true };
    var converter = new FakeCurrencyConverter(
      new EffectiveExchangeRate(CurrencyConversion.RonPerEur, ExchangeRateSource.Fallback));
    var handler = Build(converter, store);

    var act = async () => await handler.HandleAsync(new GetExchangeRateQuery());

    await act.Should().NotThrowAsync();
  }

  private sealed class FakeCurrencyConverter : ICurrencyConverter
  {
    private readonly EffectiveExchangeRate _effective;

    public FakeCurrencyConverter(EffectiveExchangeRate effective) => _effective = effective;

    public decimal RonToEur(decimal ronAmount) =>
      Math.Round(ronAmount / _effective.RonPerEur, 2, MidpointRounding.ToEven);

    public EffectiveExchangeRate GetEffectiveRate() => _effective;
  }
}
