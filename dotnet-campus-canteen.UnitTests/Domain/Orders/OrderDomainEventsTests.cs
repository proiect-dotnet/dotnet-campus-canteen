using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Domain.Orders.Events;
using dotnet_campus_canteen.Domain.ReadyTimes;
using FluentAssertions;

namespace dotnet_campus_canteen.Tests.Domain.Orders;

public sealed class OrderDomainEventsTests
{
    private static readonly DateTimeOffset ConfirmedAt = new(2026, 11, 3, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid OrderId = Guid.Parse("00000000-0000-0000-0000-000000000001");
    private static readonly Guid StudentId = Guid.Parse("00000000-0000-0000-0000-000000000002");

    private static Order APlacedOrder()
    {
        var line = OrderLine.Create(Guid.Parse("00000000-0000-0000-0000-000000000011"), Guid.Parse("00000000-0000-0000-0000-000000000021"), 1, new Price(5m, Currency.EUR)).Value;
        var window = PickupWindow.Create(new DateTime(2026, 11, 3, 13, 0, 0), new DateTime(2026, 11, 3, 13, 15, 0)).Value;
        return Order.Create(OrderId, StudentId, window, [line]).Value;
    }

    private static Order AConfirmedOrder()
    {
        var order = APlacedOrder();
        order.Confirm(ConfirmedAt, new ReadyTimeEstimate(10, 14));
        return order;
    }

    private static Order AnAlmostReadyOrder()
    {
        var order = AConfirmedOrder();
        order.MarkAlmostReady();
        return order;
    }

    private static Order AReadyOrder()
    {
        var order = AConfirmedOrder();
        order.MarkReady();
        return order;
    }

    private static OrderStatusChanged SingleEvent(Order order)
    {
        order.DomainEvents.Should().ContainSingle();
        return order.DomainEvents.OfType<OrderStatusChanged>().Single();
    }

    [Fact]
    public void Given_FreshlyCreatedOrder_When_NoTransition_Then_NoDomainEvents()
    {
        var order = APlacedOrder();

        order.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public void Given_PlacedOrder_When_MarkCooking_Then_RaisesOneCookingEvent()
    {
        var order = APlacedOrder();

        order.MarkCooking().IsSuccess.Should().BeTrue();

        var e = SingleEvent(order);
        e.OrderId.Should().Be(OrderId);
        e.StudentId.Should().Be(StudentId);
        e.Status.Should().Be(OrderStatus.Cooking);
        e.OccurredAt.Should().BeNull();
    }

    [Fact]
    public void Given_PlacedOrder_When_Confirm_Then_RaisesOneCookingEventStampedWithConfirmedAt()
    {
        var order = APlacedOrder();

        order.Confirm(ConfirmedAt, new ReadyTimeEstimate(10, 14)).IsSuccess.Should().BeTrue();

        var e = SingleEvent(order);
        e.Status.Should().Be(OrderStatus.Cooking);
        e.EstimatedReadyFrom.Should().Be(ConfirmedAt.AddMinutes(10));
        e.EstimatedReadyTo.Should().Be(ConfirmedAt.AddMinutes(14));
        e.OccurredAt.Should().Be(ConfirmedAt);
    }

    [Fact]
    public void Given_CookingOrder_When_MarkAlmostReady_Then_RaisesOneAlmostReadyEvent()
    {
        var order = AConfirmedOrder();
        order.ClearDomainEvents();

        order.MarkAlmostReady().IsSuccess.Should().BeTrue();

        var e = SingleEvent(order);
        e.Status.Should().Be(OrderStatus.AlmostReady);
        e.OccurredAt.Should().BeNull();
    }

    [Fact]
    public void Given_CookingOrder_When_MarkReady_Then_RaisesOneReadyEvent()
    {
        var order = AConfirmedOrder();
        order.ClearDomainEvents();

        order.MarkReady().IsSuccess.Should().BeTrue();

        var e = SingleEvent(order);
        e.Status.Should().Be(OrderStatus.Ready);
        e.OccurredAt.Should().BeNull();
    }

    [Fact]
    public void Given_PlacedOrder_When_Cancel_Then_RaisesOneCancelledEvent()
    {
        var order = APlacedOrder();

        order.Cancel().IsSuccess.Should().BeTrue();

        var e = SingleEvent(order);
        e.Status.Should().Be(OrderStatus.Cancelled);
        e.OccurredAt.Should().BeNull();
    }

    [Fact]
    public void Given_PlacedOrder_When_MarkPickedUp_Then_RaisesOnePickedUpEvent()
    {
        var order = APlacedOrder();

        order.MarkPickedUp().IsSuccess.Should().BeTrue();

        var e = SingleEvent(order);
        e.Status.Should().Be(OrderStatus.PickedUp);
        e.OccurredAt.Should().BeNull();
    }

    [Fact]
    public void Given_ReadyOrder_When_MarkNoShow_Then_RaisesOneNoShowEvent()
    {
        var order = AReadyOrder();
        order.ClearDomainEvents();

        order.MarkNoShow().IsSuccess.Should().BeTrue();

        var e = SingleEvent(order);
        e.Status.Should().Be(OrderStatus.NoShow);
        e.OccurredAt.Should().BeNull();
    }

    [Fact]
    public void Given_ExpiredOrder_When_MarkAsNoShow_Then_RaisesExactlyOneNoShowEvent()
    {
        var order = APlacedOrder();
        var clock = new dotnet_campus_canteen.Tests.TestDoubles.FakeTimeProvider(
            new DateTimeOffset(2026, 11, 3, 13, 20, 0, TimeSpan.Zero));

        order.MarkAsNoShow(clock).IsSuccess.Should().BeTrue();

        // MarkAsNoShow delegates to MarkNoShow and must not double-raise.
        var e = SingleEvent(order);
        e.Status.Should().Be(OrderStatus.NoShow);
    }

    [Fact]
    public void Given_PlacedOrder_When_MarkAlmostReadyFails_Then_RaisesNothing()
    {
        var order = APlacedOrder();

        order.MarkAlmostReady().IsFailure.Should().BeTrue();

        order.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public void Given_CookingOrder_When_ConfirmAgainFails_Then_RaisesNothingNew()
    {
        var order = AConfirmedOrder();
        order.ClearDomainEvents();

        order.Confirm(ConfirmedAt.AddMinutes(5), new ReadyTimeEstimate(1, 2)).IsFailure.Should().BeTrue();

        order.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public void Given_CancelledOrder_When_CancelAgainFails_Then_RaisesNothingNew()
    {
        var order = APlacedOrder();
        order.Cancel().IsSuccess.Should().BeTrue();
        order.ClearDomainEvents();

        order.Cancel().IsFailure.Should().BeTrue();

        order.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public void Given_OrderWithEvents_When_ClearDomainEvents_Then_ListIsEmpty()
    {
        var order = APlacedOrder();
        order.MarkCooking().IsSuccess.Should().BeTrue();
        order.DomainEvents.Should().ContainSingle();

        order.ClearDomainEvents();

        order.DomainEvents.Should().BeEmpty();
    }
}
