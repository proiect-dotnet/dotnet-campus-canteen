using dotnet_campus_canteen.Domain.Ingredients;
using dotnet_campus_canteen.Domain.MenuItems;
using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Features.Orders.CancelOrder;
using dotnet_campus_canteen.Tests.TestDoubles;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;

namespace dotnet_campus_canteen.Tests.Features.Orders;

public class CancelOrderHandlerTests
{
    private readonly FakeOrderRepository _orderRepo = new();
    private readonly FakeMenuItemRepository _menuItemRepo = new();
    private readonly FakeStockRepository _stockRepo = new();

    private CancelOrderHandler CreateHandler(FakeTimeProvider? tp = null)
    {
        var timeProvider = tp ?? FakeTimeProvider.BeforeCutoff();
        return new CancelOrderHandler(
            _orderRepo,
            _menuItemRepo,
            _stockRepo,
            NullLogger<CancelOrderHandler>.Instance,
            timeProvider,
            clock: TestCanteenClock.Over(timeProvider)
        );
    }

    [Fact]
    public async Task Given_PlacedOrder_When_CancelOrderBefore10_Then_CancelsAndRestocksIngredients()
    {
        // Arrange
        var menuItem = MenuItem.Create(
            Guid.NewGuid(),
            new Price(10.00m, Currency.USD),
            "Cheeseburger",
            ingredients: [Ingredient.Bun, Ingredient.BeefPatty, Ingredient.Cheese]
        ).Value;
        _menuItemRepo.Items.Add(menuItem);

        _stockRepo.SetStock(Ingredient.Bun, 5);
        _stockRepo.SetStock(Ingredient.BeefPatty, 5);
        _stockRepo.SetStock(Ingredient.Cheese, 5);

        var start = DateTime.UtcNow.AddHours(1);
        var window = PickupWindow.Create(start, start.AddMinutes(15)).Value;
        var line = OrderLine.Create(Guid.NewGuid(), menuItem.Id, 2, menuItem.Price).Value;
        var order = Order.Create(Guid.NewGuid(), Guid.NewGuid(), window, [line]).Value;
        _orderRepo.Orders.Add(order);

        // Act
        var result = await CreateHandler().HandleAsync(new CancelOrderCommand(order.Id));

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Status.Should().Be(OrderStatus.Cancelled);
        order.Status.Should().Be(OrderStatus.Cancelled);

        // Quantity was 2, so 2 * each ingredient should be added back
        _stockRepo.GetStock(Ingredient.Bun).Should().Be(7);
        _stockRepo.GetStock(Ingredient.BeefPatty).Should().Be(7);
        _stockRepo.GetStock(Ingredient.Cheese).Should().Be(7);
    }

    [Fact]
    public async Task Given_PlacedOrder_When_CancelOrderAfter10_Then_FailsWithCancellationClosedForToday()
    {
        // Arrange
        var start = DateTime.UtcNow.AddHours(1);
        var window = PickupWindow.Create(start, start.AddMinutes(15)).Value;
        var line = OrderLine.Create(Guid.NewGuid(), Guid.NewGuid(), 1, new Price(5m, Currency.USD)).Value;
        var order = Order.Create(Guid.NewGuid(), Guid.NewGuid(), window, [line]).Value;
        _orderRepo.Orders.Add(order);

        // Act
        var result = await CreateHandler(FakeTimeProvider.AfterCutoff()).HandleAsync(new CancelOrderCommand(order.Id));

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be("CancellationClosedForToday");
        order.Status.Should().Be(OrderStatus.Placed);
    }

    [Fact]
    public async Task Given_CookingOrder_When_CancelOrderBefore10_Then_FailsWithInvalidOrderStatusTransitionAndDoesNotRestock()
    {
        // Arrange
        var menuItem = MenuItem.Create(
            Guid.NewGuid(),
            new Price(10.00m, Currency.USD),
            "Cheeseburger",
            ingredients: [Ingredient.Bun, Ingredient.BeefPatty, Ingredient.Cheese]
        ).Value;
        _menuItemRepo.Items.Add(menuItem);

        _stockRepo.SetStock(Ingredient.Bun, 5);
        _stockRepo.SetStock(Ingredient.BeefPatty, 5);
        _stockRepo.SetStock(Ingredient.Cheese, 5);

        var start = DateTime.UtcNow.AddHours(1);
        var window = PickupWindow.Create(start, start.AddMinutes(15)).Value;
        var line = OrderLine.Create(Guid.NewGuid(), menuItem.Id, 1, menuItem.Price).Value;
        var order = Order.Create(Guid.NewGuid(), Guid.NewGuid(), window, [line]).Value;
        order.MarkCooking(); // Kitchen began cooking!
        _orderRepo.Orders.Add(order);

        // Act
        var result = await CreateHandler().HandleAsync(new CancelOrderCommand(order.Id));

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be("InvalidOrderStatusTransition");
        result.Error.Message.Should().Contain("Cooking");
        order.Status.Should().Be(OrderStatus.Cooking);

        // Stocks unchanged
        _stockRepo.GetStock(Ingredient.Bun).Should().Be(5);
        _stockRepo.GetStock(Ingredient.BeefPatty).Should().Be(5);
        _stockRepo.GetStock(Ingredient.Cheese).Should().Be(5);
    }

    [Fact]
    public async Task Given_NonExistentOrder_When_CancelOrderBefore10_Then_FailsWithOrderNotFound()
    {
        // Arrange
        var command = new CancelOrderCommand(Guid.NewGuid());

        // Act
        var result = await CreateHandler().HandleAsync(command);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be("OrderNotFound");
    }
}
