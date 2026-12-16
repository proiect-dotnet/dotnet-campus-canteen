using dotnet_campus_canteen.Domain.StockAlerts;

namespace dotnet_campus_canteen.Features.StockAlerts;

/// <summary>Configuration section "StockAlerts". Out-of-range values fall back to the defaults.</summary>
public class StockAlertOptions
{
  public const string SectionName = "StockAlerts";

  public const int DefaultCheckIntervalSeconds = 60;
  public const int DefaultCooldownMinutes = 30;

  /// <summary>Runs the periodic check (off in appsettings.Testing.json; tests call POST .../check instead).</summary>
  public bool BackgroundCheckEnabled { get; set; } = true;

  /// <summary>How often the stock is compared with the need, in seconds (10-3600).</summary>
  public int CheckIntervalSeconds { get; set; } = DefaultCheckIntervalSeconds;

  /// <summary>Spare stock under which an ingredient is "Warning", in percent of the need (0-200).</summary>
  public int WarningMarginPercent { get; set; } = StockRiskCalculator.DefaultWarningMarginPercent;

  /// <summary>The same ingredient + level is not pushed again within this pause, in minutes (0-1440).</summary>
  public int CooldownMinutes { get; set; } = DefaultCooldownMinutes;

  /// <summary>Default margin of the shopping list, in percent (0-100).</summary>
  public int ShoppingListMarginPercent { get; set; } = ShoppingListCalculator.DefaultMarginPercent;

  public TimeSpan GetEffectiveCheckInterval() =>
    TimeSpan.FromSeconds(CheckIntervalSeconds is >= 10 and <= 3600 ? CheckIntervalSeconds : DefaultCheckIntervalSeconds);

  public int GetEffectiveWarningMarginPercent() =>
    WarningMarginPercent is >= 0 and <= 200 ? WarningMarginPercent : StockRiskCalculator.DefaultWarningMarginPercent;

  public TimeSpan GetEffectiveCooldown() =>
    TimeSpan.FromMinutes(CooldownMinutes is >= 0 and <= 1440 ? CooldownMinutes : DefaultCooldownMinutes);

  public int GetEffectiveShoppingListMarginPercent() =>
    ShoppingListMarginPercent is >= ShoppingListCalculator.MinMarginPercent and <= ShoppingListCalculator.MaxMarginPercent
      ? ShoppingListMarginPercent
      : ShoppingListCalculator.DefaultMarginPercent;
}
