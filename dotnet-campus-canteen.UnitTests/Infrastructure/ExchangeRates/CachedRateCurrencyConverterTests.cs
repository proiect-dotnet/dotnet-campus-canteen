using dotnet_campus_canteen.Domain.MenuItems;
using dotnet_campus_canteen.Infrastructure.ExchangeRates;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace dotnet_campus_canteen.UnitTests.Infrastructure.ExchangeRates;

/// <summary>
/// The injectable converter prefers a valid cached rate and falls back to the fixed
/// <see cref="CurrencyConversion.RonPerEur"/> (5.0) when no valid cached rate is available.
/// Rounding matches the Wave 0 static helper (2 dp, banker's).
/// </summary>
public class CachedRateCurrencyConverterTests
{
  private static readonly ExchangeRateOptions Options = new()
  {
    BaseCurrency = "EUR",
    QuoteCurrency = "RON",
  };

  private static CachedRateCurrencyConverter Build(IExchangeRateStore store) =>
    new(store, Microsoft.Extensions.Options.Options.Create(Options), NullLogger<CachedRateCurrencyConverter>.Instance);

  [Fact]
  public void Given_ValidCachedRate_When_Converting_Then_UsesCachedRate()
  {
    // 1 EUR = 4.0 RON cached -> 10 RON / 4.0 = 2.50 EUR.
    var converter = Build(FakeExchangeRateStore.WithRate(4.0m));

    converter.RonToEur(10m).Should().Be(2.50m);
    converter.GetEffectiveRate().Should().Be(new EffectiveExchangeRate(4.0m, ExchangeRateSource.Live));
  }

  [Fact]
  public void Given_NoCachedRate_When_Converting_Then_FallsBackToFixedRate()
  {
    // Empty store -> fixed 5.0 fallback -> 10 RON / 5.0 = 2.00 EUR.
    var converter = Build(new FakeExchangeRateStore());

    converter.RonToEur(10m).Should().Be(2.00m);
    converter.GetEffectiveRate().Should().Be(new EffectiveExchangeRate(CurrencyConversion.RonPerEur, ExchangeRateSource.Fallback));
  }

  [Theory]
  [InlineData(0)]      // non-positive
  [InlineData(-3.2)]   // negative
  [InlineData(1)]      // on the exclusive lower bound -> rejected
  [InlineData(100)]    // on the exclusive upper bound -> rejected
  [InlineData(250.5)]  // out of range
  public void Given_InvalidCachedRate_When_Converting_Then_FallsBackToFixedRate(double invalidRate)
  {
    var converter = Build(FakeExchangeRateStore.WithRate((decimal)invalidRate));

    // Falls back to 5.0: 10 / 5.0 = 2.00.
    converter.RonToEur(10m).Should().Be(2.00m);
    converter.GetEffectiveRate().Source.Should().Be(ExchangeRateSource.Fallback);
  }

  [Fact]
  public void Given_StoreThrows_When_Converting_Then_FallsBackToFixedRate()
  {
    var store = new FakeExchangeRateStore { ThrowOnRead = true };
    var converter = Build(store);

    converter.RonToEur(10m).Should().Be(2.00m);
    converter.GetEffectiveRate().Source.Should().Be(ExchangeRateSource.Fallback);
  }

  [Fact]
  public void Given_Zero_When_Converting_Then_ReturnsZero()
  {
    var converter = Build(FakeExchangeRateStore.WithRate(4.97m));

    converter.RonToEur(0m).Should().Be(0m);
  }

  [Fact]
  public void Given_RateForDifferentPair_When_Converting_Then_FallsBack()
  {
    // Store holds USD/RON, converter asks for EUR/RON -> no match -> fallback.
    var converter = Build(FakeExchangeRateStore.WithRate(4.0m, baseCurrency: "USD"));

    converter.GetEffectiveRate().Source.Should().Be(ExchangeRateSource.Fallback);
  }
}
