namespace dotnet_campus_canteen.Domain.MenuItems;

/// <summary>
/// Display-only conversion from the canonical currency (RON) to EUR.
///
/// RON is the canonical storage currency across the backend; this helper exists purely
/// so response/display DTOs can show an approximate EUR figure next to a RON amount.
/// It uses a fixed, hard-coded rate and must never be used to compute or persist a
/// canonical amount. There is no live FX integration by design.
/// </summary>
public static class CurrencyConversion
{
  /// <summary>
  /// Fixed approximate exchange rate: 1 EUR = 5.0 RON. Display-only; not a live rate.
  /// </summary>
  public const decimal RonPerEur = 5.0m;

  /// <summary>
  /// Converts a RON amount to an approximate EUR amount for display, rounded to 2 decimals.
  /// The result is never persisted; canonical amounts stay in RON.
  /// </summary>
  /// <param name="ronAmount">A RON amount (expected non-negative for canteen prices).</param>
  /// <returns>The approximate EUR equivalent, rounded to 2 decimal places.</returns>
  public static decimal RonToEur(decimal ronAmount) =>
    Math.Round(ronAmount / RonPerEur, 2, MidpointRounding.ToEven);
}
