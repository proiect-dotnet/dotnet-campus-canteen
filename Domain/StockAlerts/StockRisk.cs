using dotnet_campus_canteen.Domain.Forecasting;
using dotnet_campus_canteen.Domain.Ingredients;

namespace dotnet_campus_canteen.Domain.StockAlerts;

/// <summary>Sent as a number: 0 Ok, 1 Warning, 2 Critical.</summary>
public enum StockLevel
{
  Ok,
  Warning,
  Critical
}

/// <summary>Current stock of one ingredient against the estimated need that is still to come.</summary>
public sealed record IngredientRisk(Ingredient Ingredient, int InStock, int Needed, int Missing, StockLevel Level);

public static class StockRiskCalculator
{
  public const int DefaultWarningMarginPercent = 20;

  /// <summary>
  /// Critical: the stock does not cover the estimated need.
  /// Warning: it covers it, but with less than <paramref name="warningMarginPercent"/> % to spare.
  /// Ok: otherwise, and always when nothing is needed.
  /// </summary>
  public static StockLevel Classify(int inStock, int needed, int warningMarginPercent)
  {
    if (needed <= 0)
    {
      return StockLevel.Ok;
    }

    if (inStock < needed)
    {
      return StockLevel.Critical;
    }

    var safe = (int)Math.Ceiling(needed * (1 + Math.Max(0, warningMarginPercent) / 100m));
    return inStock < safe ? StockLevel.Warning : StockLevel.Ok;
  }

  /// <summary>Classifies the result of <see cref="StockNeedsCalculator.CompareWithStock"/>, worst first.</summary>
  public static IReadOnlyList<IngredientRisk> Evaluate(IReadOnlyList<IngredientNeed> comparison, int warningMarginPercent) =>
    comparison
      .Select(n => new IngredientRisk(n.Ingredient, n.InStock, n.Needed, n.Shortage, Classify(n.InStock, n.Needed, warningMarginPercent)))
      .OrderByDescending(r => r.Level)
      .ThenByDescending(r => r.Missing)
      .ThenBy(r => r.Ingredient)
      .ToList();

  /// <summary>
  /// Portions still to be ordered for a day: the forecast minus what students already ordered (and the stock
  /// already lost at order time). Never negative.
  /// </summary>
  public static IReadOnlyDictionary<Guid, decimal> RemainingPortions(
    IReadOnlyDictionary<Guid, int> predictedPortions,
    IReadOnlyDictionary<Guid, int> orderedPortions) =>
    predictedPortions.ToDictionary(
      pair => pair.Key,
      pair => (decimal)Math.Max(0, pair.Value - orderedPortions.GetValueOrDefault(pair.Key)));
}
