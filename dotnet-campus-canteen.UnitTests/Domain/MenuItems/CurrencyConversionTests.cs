using dotnet_campus_canteen.Domain.MenuItems;
using FluentAssertions;
using FsCheck;
using FsCheck.Fluent;
using FsCheck.Xunit;

namespace dotnet_campus_canteen.UnitTests.Domain.MenuItems;

/// <summary>
/// Pins the display-only RON -> EUR conversion contract. RON stays canonical; this helper
/// only produces an approximate EUR figure for display at the fixed rate 1 EUR = 5.0 RON.
/// </summary>
public class CurrencyConversionTests
{
  // Non-negative RON amounts within a realistic catalogue range, limited to 2 decimals so
  // the linear-scaling property is not defeated by rounding noise beyond the stored precision.
  private static Arbitrary<decimal> NonNegativeRonArb() =>
    Gen.Choose(0, 100_000)
      .Select(cents => cents / 100m)
      .ToArbitrary();

  [Fact]
  public void Given_Zero_When_Converting_Then_ReturnsZero()
  {
    CurrencyConversion.RonToEur(0m).Should().Be(0m);
  }

  [Fact]
  public void Given_KnownAmount_When_Converting_Then_UsesFixedRate()
  {
    // 10 RON / 5.0 = 2.00 EUR.
    CurrencyConversion.RonToEur(10m).Should().Be(2.00m);
  }

  [Property]
  public Property Converting_a_non_negative_amount_yields_a_non_negative_result()
  {
    return Prop.ForAll(NonNegativeRonArb(), ron =>
      CurrencyConversion.RonToEur(ron) >= 0m);
  }

  [Property]
  public Property Converting_zero_yields_zero()
  {
    // Degenerate linear case: f(0) == 0.
    return (CurrencyConversion.RonToEur(0m) == 0m).ToProperty();
  }

  [Property]
  public Property Doubling_the_amount_doubles_the_result_within_rounding()
  {
    return Prop.ForAll(NonNegativeRonArb(), ron =>
    {
      var single = CurrencyConversion.RonToEur(ron);
      var doubled = CurrencyConversion.RonToEur(2m * ron);

      // Each conversion rounds to 2 decimals independently, so 2*f(x) and f(2x) can differ
      // by at most one unit in the last place (0.01 EUR).
      return Math.Abs(doubled - 2m * single) <= 0.01m;
    });
  }
}
