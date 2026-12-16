using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Domain.Orders.Events;
using dotnet_campus_canteen.Domain.ReadyTimes;
using FluentAssertions;

namespace dotnet_campus_canteen.Tests.Domain.Orders;

/// <summary>
/// Pins the payment gate added in Wave 1 Task 1.1: a card order starts in
/// <see cref="OrderStatus.AwaitingPayment"/> and only becomes <see cref="OrderStatus.Placed"/>
/// once payment is confirmed, while a cash order (and the backward-compatible default) is
/// placed directly. Also pins that the kitchen cannot act on an unpaid order.
/// </summary>
public sealed class OrderPaymentTests
{
    private static readonly DateTimeOffset ConfirmedAt = new(2026, 11, 3, 12, 0, 0, TimeSpan.Zero);

    private static Order AnOrder(PaymentMethod? method = null)
    {
        var line = OrderLine.Create(Guid.NewGuid(), Guid.NewGuid(), 1, new Price(5m, Currency.RON)).Value;
        var window = PickupWindow.Create(new DateTime(2026, 11, 3, 13, 0, 0), new DateTime(2026, 11, 3, 13, 15, 0)).Value;
        return method is null
            ? Order.Create(Guid.NewGuid(), Guid.NewGuid(), window, [line]).Value
            : Order.Create(Guid.NewGuid(), Guid.NewGuid(), window, [line], method.Value).Value;
    }

    [Fact]
    public void Given_CardPaymentMethod_When_CreatingOrder_Then_StatusIsAwaitingPayment()
    {
        var order = AnOrder(PaymentMethod.Card);

        order.Status.Should().Be(OrderStatus.AwaitingPayment);
        order.PaymentMethod.Should().Be(PaymentMethod.Card);
    }

    [Fact]
    public void Given_CashPaymentMethod_When_CreatingOrder_Then_StatusIsPlaced()
    {
        var order = AnOrder(PaymentMethod.Cash);

        order.Status.Should().Be(OrderStatus.Placed);
        order.PaymentMethod.Should().Be(PaymentMethod.Cash);
    }

    [Fact]
    public void Given_NoPaymentMethod_When_CreatingOrder_Then_DefaultsToCashAndPlaced()
    {
        // Backward compatibility: callers that predate the payment gate keep getting a
        // placed, cash order.
        var order = AnOrder();

        order.Status.Should().Be(OrderStatus.Placed);
        order.PaymentMethod.Should().Be(PaymentMethod.Cash);
    }

    [Fact]
    public void Given_UndefinedPaymentMethod_When_CreatingOrder_Then_ReturnsInvalidOrder()
    {
        var line = OrderLine.Create(Guid.NewGuid(), Guid.NewGuid(), 1, new Price(5m, Currency.RON)).Value;
        var window = PickupWindow.Create(new DateTime(2026, 11, 3, 13, 0, 0), new DateTime(2026, 11, 3, 13, 15, 0)).Value;

        var result = Order.Create(Guid.NewGuid(), Guid.NewGuid(), window, [line], (PaymentMethod)99);

        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be("InvalidOrder");
    }

    [Fact]
    public void Given_AwaitingPaymentOrder_When_ConfirmingPayment_Then_StatusIsPlacedAndEventRaised()
    {
        var order = AnOrder(PaymentMethod.Card);

        var result = order.ConfirmPayment();

        result.IsSuccess.Should().BeTrue();
        order.Status.Should().Be(OrderStatus.Placed);
        order.DomainEvents.OfType<OrderStatusChanged>()
            .Should().ContainSingle(e => e.Status == OrderStatus.Placed);
    }

    [Fact]
    public void Given_PlacedOrder_When_ConfirmingPayment_Then_ReturnsInvalidTransition()
    {
        var order = AnOrder(PaymentMethod.Cash);

        var result = order.ConfirmPayment();

        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be("InvalidOrderStatusTransition");
        order.Status.Should().Be(OrderStatus.Placed);
    }

    [Fact]
    public void Given_CookingOrder_When_ConfirmingPayment_Then_ReturnsInvalidTransition()
    {
        var order = AnOrder(PaymentMethod.Cash);
        order.Confirm(ConfirmedAt, new ReadyTimeEstimate(10, 14));

        var result = order.ConfirmPayment();

        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be("InvalidOrderStatusTransition");
        order.Status.Should().Be(OrderStatus.Cooking);
    }

    [Fact]
    public void Given_AwaitingPaymentOrder_When_Cancelling_Then_StatusIsCancelled()
    {
        var order = AnOrder(PaymentMethod.Card);

        var result = order.Cancel();

        result.IsSuccess.Should().BeTrue();
        order.Status.Should().Be(OrderStatus.Cancelled);
    }

    [Fact]
    public void Given_PlacedOrder_When_Cancelling_Then_StillSucceeds()
    {
        var order = AnOrder(PaymentMethod.Cash);

        var result = order.Cancel();

        result.IsSuccess.Should().BeTrue();
        order.Status.Should().Be(OrderStatus.Cancelled);
    }

    [Fact]
    public void Given_CookingOrder_When_Cancelling_Then_ReturnsInvalidTransition()
    {
        var order = AnOrder(PaymentMethod.Cash);
        order.Confirm(ConfirmedAt, new ReadyTimeEstimate(10, 14));

        var result = order.Cancel();

        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be("InvalidOrderStatusTransition");
        order.Status.Should().Be(OrderStatus.Cooking);
    }

    [Fact]
    public void Given_ReadyOrder_When_Cancelling_Then_ReturnsInvalidTransition()
    {
        var order = AnOrder(PaymentMethod.Cash);
        order.Confirm(ConfirmedAt, new ReadyTimeEstimate(10, 14));
        order.MarkReady();

        var result = order.Cancel();

        result.IsFailure.Should().BeTrue();
        order.Status.Should().Be(OrderStatus.Ready);
    }

    [Fact]
    public void Given_AwaitingPaymentOrder_When_KitchenConfirming_Then_ReturnsInvalidTransition()
    {
        var order = AnOrder(PaymentMethod.Card);

        var result = order.Confirm(ConfirmedAt, new ReadyTimeEstimate(10, 14));

        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be("InvalidOrderStatusTransition");
        order.Status.Should().Be(OrderStatus.AwaitingPayment);
    }

    [Fact]
    public void Given_AwaitingPaymentOrder_When_MarkingCooking_Then_ReturnsInvalidTransition()
    {
        var order = AnOrder(PaymentMethod.Card);

        var result = order.MarkCooking();

        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be("InvalidOrderStatusTransition");
        order.Status.Should().Be(OrderStatus.AwaitingPayment);
    }

    [Fact]
    public void Given_AwaitingPaymentOrder_When_MarkingReady_Then_ReturnsInvalidTransition()
    {
        var order = AnOrder(PaymentMethod.Card);

        var result = order.MarkReady();

        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be("InvalidOrderStatusTransition");
        order.Status.Should().Be(OrderStatus.AwaitingPayment);
    }

    [Fact]
    public void Given_AwaitingPaymentOrder_When_MarkingPickedUp_Then_ReturnsInvalidTransition()
    {
        var order = AnOrder(PaymentMethod.Card);

        var result = order.MarkPickedUp();

        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be("InvalidOrderStatusTransition");
        order.Status.Should().Be(OrderStatus.AwaitingPayment);
    }
}
