namespace dotnet_campus_canteen.Domain.MenuItems;

/// <summary>
/// Where an effective RON-per-EUR rate came from, for display/debug.
/// </summary>
public enum ExchangeRateSource
{
  /// <summary>The fixed <see cref="CurrencyConversion.RonPerEur"/> constant.</summary>
  Fallback = 0,

  /// <summary>A live rate fetched from the FX API and cached.</summary>
  Live = 1,
}

/// <summary>
/// The effective rate currently in use and where it came from.
/// </summary>
/// <param name="RonPerEur">How many RON equal one EUR.</param>
/// <param name="Source">Whether the rate is the live cached value or the fixed fallback.</param>
public readonly record struct EffectiveExchangeRate(decimal RonPerEur, ExchangeRateSource Source);

/// <summary>
/// Injectable display-only RON -> EUR converter. Prefers the live cached rate and falls back
/// to the fixed <see cref="CurrencyConversion.RonPerEur"/> when no valid cached rate exists.
/// Rounding semantics match <see cref="CurrencyConversion.RonToEur"/> (2 dp, banker's).
/// The result is never persisted; canonical amounts stay in RON.
/// </summary>
public interface ICurrencyConverter
{
  /// <summary>Converts a RON amount to an approximate EUR amount for display.</summary>
  decimal RonToEur(decimal ronAmount);

  /// <summary>The rate currently in effect and its source, for display/debug.</summary>
  EffectiveExchangeRate GetEffectiveRate();
}
