using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Domain.ReadyTimes;
using FluentAssertions;

namespace dotnet_campus_canteen.Tests.Domain.ReadyTimes;

public sealed class ReadyTimeInputTests
{
    [Fact]
    public void Given_OrderWithRemovedIngredient_When_BuildingInput_Then_CountsPortionsAndRemainingIngredients()
    {
        // Arrange
        var burger = MenuItem.Create(Guid.Parse("00000000-0000-0000-0000-000000000021"), new Price(10m, Currency.EUR), "Burger",
            ingredients: [Ingredient.Bun, Ingredient.BeefPatty, Ingredient.Cheese]).Value;
        var fries = MenuItem.Create(Guid.Parse("00000000-0000-0000-0000-000000000022"), new Price(3m, Currency.EUR), "Fries",
            ingredients: [Ingredient.Potato]).Value;
        var burgerLine = OrderLine.Create(Guid.NewGuid(), burger.Id, 2, burger.Price, [Ingredient.Cheese]).Value;
        var friesLine = OrderLine.Create(Guid.NewGuid(), fries.Id, 1, fries.Price).Value;
        var window = PickupWindow.Create(new DateTime(2026, 11, 3, 13, 0, 0), new DateTime(2026, 11, 3, 13, 15, 0)).Value;
        var order = Order.Create(Guid.NewGuid(), Guid.NewGuid(), window, [burgerLine, friesLine]).Value;
        var menuItems = new Dictionary<Guid, MenuItem> { [burger.Id] = burger, [fries.Id] = fries };

        // Act
        var input = ReadyTimeInput.FromOrder(order, menuItems, ordersInQueue: 4, hourOfDay: 12);

        // Assert
        input.Should().Be(new ReadyTimeInput(ItemCount: 3, IngredientCount: 5, OrdersInQueue: 4, HourOfDay: 12));
    }

    [Fact]
    public void Given_LineWithUnknownMenuItem_When_BuildingInput_Then_CountsZeroIngredientsForIt()
    {
        // Arrange
        var line = OrderLine.Create(Guid.NewGuid(), Guid.NewGuid(), 2, new Price(1m, Currency.EUR)).Value;
        var window = PickupWindow.Create(new DateTime(2026, 11, 3, 13, 0, 0), new DateTime(2026, 11, 3, 13, 15, 0)).Value;
        var order = Order.Create(Guid.NewGuid(), Guid.NewGuid(), window, [line]).Value;

        // Act
        var input = ReadyTimeInput.FromOrder(order, new Dictionary<Guid, MenuItem>(), ordersInQueue: 0, hourOfDay: 10);

        // Assert
        input.ItemCount.Should().Be(2);
        input.IngredientCount.Should().Be(0);
    }
}
