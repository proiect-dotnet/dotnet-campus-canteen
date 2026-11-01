using dotnet_campus_canteen.Domain.Ingredients;
using dotnet_campus_canteen.Domain.MenuItems;

namespace dotnet_campus_canteen.Domain.Forecasting;

public static class StockNeedsCalculator
{
  public static IReadOnlyDictionary<Ingredient, int> CalculateNeeds(int totalOrders, IReadOnlyCollection<MenuItem> menuItems)
  {
    var needs = Enum.GetValues<Ingredient>().ToDictionary(i => i, _ => 0);
    if (totalOrders <= 0 || menuItems.Count == 0)
    {
      return needs;
    }

    var countsPerIngredient = menuItems
      .SelectMany(item => item.Ingredients)
      .GroupBy(i => i)
      .ToDictionary(g => g.Key, g => (long)g.Count());

    foreach (var (ingredient, count) in countsPerIngredient)
    {
      long itemCount = menuItems.Count;
      needs[ingredient] = (int)((totalOrders * count + itemCount - 1) / itemCount);
    }

    return needs;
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
