using dotnet_campus_canteen.Domain.Ingredients;

namespace dotnet_campus_canteen.Domain.StockAlerts;

public sealed record ShoppingListLine(
  Ingredient Ingredient,
  int Needed,
  int NeededWithMargin,
  int InStock,
  int ToBuy,
  decimal UnitPrice,
  decimal EstimatedCost);

public static class ShoppingListCalculator
{
  public const int MinMarginPercent = 0;
  public const int MaxMarginPercent = 100;
  public const int DefaultMarginPercent = 10;

  /// <summary>
  /// One line per ingredient that is needed: to buy = ceil(needed * (1 + margin %)) - current stock, at least 0.
  /// The cost uses the stock's unit price (0 when the ingredient has no price). Lines to buy come first.
  /// </summary>
  public static IReadOnlyList<ShoppingListLine> Build(
    IReadOnlyDictionary<Ingredient, int> needs,
    IReadOnlyDictionary<Ingredient, int> stock,
    IReadOnlyDictionary<Ingredient, decimal> prices,
    int marginPercent)
  {
    var factor = 1 + Math.Clamp(marginPercent, MinMarginPercent, MaxMarginPercent) / 100m;
    return needs
      .Where(pair => pair.Value > 0)
      .Select(pair =>
      {
        var withMargin = (int)Math.Ceiling(pair.Value * factor);
        var inStock = stock.GetValueOrDefault(pair.Key);
        var toBuy = Math.Max(0, withMargin - inStock);
        var price = prices.GetValueOrDefault(pair.Key);
        return new ShoppingListLine(pair.Key, pair.Value, withMargin, inStock, toBuy, price, Math.Round(toBuy * price, 2, MidpointRounding.AwayFromZero));
      })
      .OrderByDescending(l => l.ToBuy > 0)
      .ThenByDescending(l => l.EstimatedCost)
      .ThenBy(l => l.Ingredient)
      .ToList();
  }
}
