using dotnet_campus_canteen.Domain.Ingredients;
using dotnet_campus_canteen.Domain.MenuItems;

namespace dotnet_campus_canteen.Domain.Forecasting;

public static class StockNeedsCalculator
{
  public static IReadOnlyDictionary<Ingredient, int> CalculateNeeds(IReadOnlyCollection<MenuItem> menuItems, IReadOnlyDictionary<Guid, decimal> predictedPortions)
  {
    var totals = Enum.GetValues<Ingredient>().ToDictionary(i => i, _ => 0m);
    foreach (var item in menuItems)
    {
      var portions = predictedPortions.GetValueOrDefault(item.Id);
      foreach (var (ingredient, usedTimes) in item.IngredientCounts)
      {
        totals[ingredient] += portions * usedTimes;
      }
    }

    return totals.ToDictionary(t => t.Key, t => (int)Math.Ceiling(t.Value));
  }

  public static IReadOnlyList<IngredientNeed> CompareWithStock(IReadOnlyDictionary<Ingredient, int> needs, IReadOnlyDictionary<Ingredient, int> stocks)
  {
    return needs.Keys
      .Union(stocks.Keys)
      .Order()
      .Select(ingredient =>
      {
        var needed = needs.TryGetValue(ingredient, out var n) ? n : 0;
        var inStock = stocks.TryGetValue(ingredient, out var s) ? s : 0;
        return new IngredientNeed(ingredient, needed, inStock, Math.Max(0, needed - inStock));
      })
      .ToList();
  }
}
