using dotnet_campus_canteen.Domain.MenuItems;
using dotnet_campus_canteen.Infrastructure.ExchangeRates;
using FsCheck;
using FsCheck.Fluent;
using FsCheck.Xunit;

namespace dotnet_campus_canteen.UnitTests.Infrastructure.ExchangeRates;

/// <summary>
/// Properties of the injectable converter that must hold for ANY valid dynamic rate in
/// (1, 100), not just the fixed 5.0: non-negativity, linear scaling within rounding, and
/// f(0) == 0.
/// </summary>
public class CurrencyConverterPropertyTests
{
  // Valid RON-per-EUR rates strictly inside (1, 100), limited to 4 dp like the API.
  private static Arbitrary<decimal> ValidRateArb() =>
    Gen.Choose(10_001, 999_999)
      .Select(hundredths => hundredths / 10_000m)
      .ToArbitrary();

  // Non-negative RON amounts within a realistic range, limited to 2 decimals.
  private static Arbitrary<decimal> NonNegativeRonArb() =>
    Gen.Choose(0, 100_000)
      .Select(cents => cents / 100m)
      .ToArbitrary();

  private static ICurrencyConverter ConverterWithRate(decimal ronPerEur) =>
    new CachedRateCurrencyConverter(
      FakeExchangeRateStore.WithRate(ronPerEur),
      Microsoft.Extensions.Options.Options.Create(new ExchangeRateOptions
      {
        BaseCurrency = "EUR",
        QuoteCurrency = "RON",
      }),
      Microsoft.Extensions.Logging.Abstractions.NullLogger<CachedRateCurrencyConverter>.Instance);

  [Property]
  public Property Converting_a_non_negative_amount_yields_a_non_negative_result()
  {
    return Prop.ForAll(ValidRateArb(), NonNegativeRonArb(), (rate, ron) =>
      ConverterWithRate(rate).RonToEur(ron) >= 0m);
  }

  [Property]
  public Property Converting_zero_yields_zero_for_any_rate()
  {
    return Prop.ForAll(ValidRateArb(), rate =>
      ConverterWithRate(rate).RonToEur(0m) == 0m);
  }

  [Property]
  public Property Doubling_the_amount_doubles_the_result_within_rounding()
  {
    return Prop.ForAll(ValidRateArb(), NonNegativeRonArb(), (rate, ron) =>
    {
      var converter = ConverterWithRate(rate);
      var single = converter.RonToEur(ron);
      var doubled = converter.RonToEur(2m * ron);

      // Each conversion rounds to 2 dp independently, so they can differ by at most 0.01 EUR.
      return Math.Abs(doubled - 2m * single) <= 0.01m;
    });
  }
}
