using dotnet_campus_canteen.Domain.MenuItems;

namespace dotnet_campus_canteen.Domain.Payments;

/// <summary>
/// Converts a decimal amount to the minor currency unit (cents/bani) payment providers expect.
/// USD, EUR and RON all use two decimal places, so the single factor of 100 is correct for the
/// canteen's supported currencies; a currency with a different exponent would need a lookup.
/// </summary>
public static class MoneyMinorUnits
{
  public static long FromDecimal(decimal amount, Currency currency)
  {
    // Round to the minor unit before scaling so 5.005 -> 501, not 500, matching how a provider
    // would charge. Away-from-zero keeps halves predictable.
    var rounded = Math.Round(amount, 2, MidpointRounding.AwayFromZero);
    return (long)(rounded * 100m);
  }
}
