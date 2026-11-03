using dotnet_campus_canteen.Domain.MenuItems;
using dotnet_campus_canteen.Domain.Orders;

namespace dotnet_campus_canteen.Domain.ReadyTimes;

public record ReadyTimeInput(int ItemCount, int IngredientCount, int OrdersInQueue, int HourOfDay)
{
  public static ReadyTimeInput FromOrder(Order order, IReadOnlyDictionary<Guid, MenuItem> menuItems, int ordersInQueue, int hourOfDay)
  {
    var itemCount = order.Lines.Sum(l => l.Quantity);
    var ingredientCount = order.Lines.Sum(l =>
      menuItems.TryGetValue(l.MenuItemId, out var menuItem)
        ? Math.Max(0, menuItem.Ingredients.Count - l.RemovedIngredients.Count) * l.Quantity
        : 0);

    return new ReadyTimeInput(itemCount, ingredientCount, ordersInQueue, hourOfDay);
  }
}
