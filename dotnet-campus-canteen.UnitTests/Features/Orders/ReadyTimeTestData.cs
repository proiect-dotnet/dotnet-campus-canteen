using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Domain.ReadyTimes;

namespace dotnet_campus_canteen.Tests.Features.Orders;

internal static class ReadyTimeTestData
{
    public static readonly DateTimeOffset Noon = new(2026, 11, 3, 12, 0, 0, TimeSpan.Zero);

    public static readonly MenuItem Burger = MenuItem.Create(
        Guid.Parse("00000000-0000-0000-0000-000000000021"),
        new Price(10m, Currency.EUR),
        "Burger",
        ingredients: [Ingredient.Bun, Ingredient.BeefPatty, Ingredient.Cheese]).Value;

    public static Order APlacedOrder(Guid? id = null, int quantity = 2)
    {
        var line = OrderLine.Create(Guid.NewGuid(), Burger.Id, quantity, Burger.Price).Value;
        var window = PickupWindow.Create(new DateTime(2026, 11, 3, 13, 0, 0), new DateTime(2026, 11, 3, 13, 15, 0)).Value;
        return Order.Create(id ?? Guid.NewGuid(), Guid.Parse("00000000-0000-0000-0000-000000000002"), window, [line]).Value;
    }

    public static Order ACookingOrder(Guid? id = null, double readyFromMinutes = 10)
    {
        var order = APlacedOrder(id);
        order.Confirm(Noon, new ReadyTimeEstimate(readyFromMinutes, readyFromMinutes + 4));
        return order;
    }
}
