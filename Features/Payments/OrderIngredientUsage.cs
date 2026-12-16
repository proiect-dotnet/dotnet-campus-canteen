using dotnet_campus_canteen.Domain.Ingredients;
using dotnet_campus_canteen.Domain.MenuItems;
using dotnet_campus_canteen.Domain.Orders;

namespace dotnet_campus_canteen.Features.Payments;

/// <summary>
/// Computes the ingredient quantities an order reserved, matching exactly how
/// <c>CreateOrderHandler</c> built its deduct set: for every line, the menu item's remaining
/// ingredients (after removals) multiplied by the line quantity. The cancel/restock path uses
/// this to return precisely what was deducted at submission.
/// </summary>
public static class OrderIngredientUsage
{
  public static Dictionary<Ingredient, int> Compute(Order order, IReadOnlyDictionary<Guid, MenuItem> menuItemsMap)
  {
    var usage = new Dictionary<Ingredient, int>();
    foreach (var line in order.Lines)
    {
      if (!menuItemsMap.TryGetValue(line.MenuItemId, out var menuItem))
      {
        continue;
      }

      var remainingIngredients = menuItem.Ingredients.ToList();
      foreach (var removed in line.RemovedIngredients)
      {
        remainingIngredients.Remove(removed);
      }

      foreach (var ing in remainingIngredients)
      {
        usage[ing] = usage.GetValueOrDefault(ing, 0) + line.Quantity;
      }
    }

    return usage;
  }
}
