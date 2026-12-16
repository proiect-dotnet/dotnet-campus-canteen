using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Domain.ReadyTimes;
using dotnet_campus_canteen.Features.Orders.ConfirmOrder;
using dotnet_campus_canteen.Tests.TestDoubles;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using static dotnet_campus_canteen.Tests.Features.Orders.ReadyTimeTestData;

namespace dotnet_campus_canteen.Tests.Features.Orders;

public sealed class ConfirmOrderHandlerTests
{
    private readonly FakeOrderRepository _orderRepo = new();
    private readonly FakeMenuItemRepository _menuItemRepo = new();
    private readonly FakeReadyTimeEstimator _estimator = new();
    private readonly ConfirmOrderHandler _handler;

    public ConfirmOrderHandlerTests()
    {
        _menuItemRepo.Items.Add(Burger);
        var clock = new FakeTimeProvider(Noon);
        _handler = new ConfirmOrderHandler(_orderRepo, _menuItemRepo, _estimator, clock, NullLogger<ConfirmOrderHandler>.Instance,
            clock: TestCanteenClock.Over(clock));
    }

    [Fact]
    public async Task Given_PlacedOrderAndOneOrderCooking_When_Confirming_Then_ReturnsCookingWithIntervalFromEstimator()
    {
        // Arrange
        var order = APlacedOrder(quantity: 2);
        _orderRepo.Orders.Add(order);
        _orderRepo.Orders.Add(ACookingOrder());
        _estimator.Result = new ReadyTimeEstimate(8, 12);

        // Act
        var result = await _handler.HandleAsync(new ConfirmOrderCommand(order.Id));

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Status.Should().Be(OrderStatus.Cooking);
        result.Value.ConfirmedAt.Should().Be(Noon);
        result.Value.EstimatedReadyFrom.Should().Be(Noon.AddMinutes(8));
        result.Value.EstimatedReadyTo.Should().Be(Noon.AddMinutes(12));
        _estimator.LastInput.Should().Be(new ReadyTimeInput(ItemCount: 2, IngredientCount: 6, OrdersInQueue: 1, HourOfDay: 12));
        order.Status.Should().Be(OrderStatus.Cooking);
    }

    [Fact]
    public async Task Given_UnknownOrderId_When_Confirming_Then_ReturnsOrderNotFound()
    {
        // Arrange
        var command = new ConfirmOrderCommand(Guid.Parse("00000000-0000-0000-0000-000000000099"));

        // Act
        var result = await _handler.HandleAsync(command);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be("OrderNotFound");
    }

    [Fact]
    public async Task Given_CancelledOrder_When_Confirming_Then_ReturnsInvalidTransitionAndStaysCancelled()
    {
        // Arrange
        var order = APlacedOrder();
        order.Cancel();
        _orderRepo.Orders.Add(order);

        // Act
        var result = await _handler.HandleAsync(new ConfirmOrderCommand(order.Id));

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be("InvalidOrderStatusTransition");
        order.Status.Should().Be(OrderStatus.Cancelled);
        order.EstimatedReadyFrom.Should().BeNull();
    }
}
