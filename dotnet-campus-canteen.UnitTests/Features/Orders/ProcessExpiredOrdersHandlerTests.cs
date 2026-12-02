using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Features.Orders.ProcessExpiredOrders;
using dotnet_campus_canteen.Tests.TestDoubles;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;

namespace dotnet_campus_canteen.Tests.Features.Orders;

public sealed class ProcessExpiredOrdersHandlerTests
{
    private readonly FakeOrderRepository _repo = new();
    private readonly FakeOrderStatusNotifier _notifier = new();

    private ProcessExpiredOrdersHandler CreateHandler(FakeTimeProvider clock) =>
        new(_repo, clock, NullLogger<ProcessExpiredOrdersHandler>.Instance, _notifier);

    private static Order CreateOrderWithWindow(DateTime start, DateTime end)
    {
        var line = OrderLine.Create(Guid.NewGuid(), Guid.NewGuid(), 1, new Price(5m, Currency.EUR)).Value;
        var window = PickupWindow.Create(start, end).Value;
        return Order.Create(Guid.NewGuid(), Guid.NewGuid(), window, [line]).Value;
    }

    [Fact]
    public async Task Given_ExpiredOrders_When_ProcessingExpired_Then_MarksOnlyExpiredOrdersAsNoShow()
    {
        // Arrange: one expired order, one future order
        var baseTime = new DateTime(2026, 11, 3, 12, 0, 0);
        var expiredOrder = CreateOrderWithWindow(baseTime, baseTime.AddMinutes(15));
        var futureOrder = CreateOrderWithWindow(baseTime.AddHours(2), baseTime.AddHours(2).AddMinutes(15));

        _repo.Orders.Add(expiredOrder);
        _repo.Orders.Add(futureOrder);

        var clock = new FakeTimeProvider(new DateTimeOffset(baseTime.AddMinutes(20), TimeSpan.Zero));
        var handler = CreateHandler(clock);

        // Act
        var result = await handler.HandleAsync(new ProcessExpiredOrdersCommand());

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.MarkedOrderIds.Should().ContainSingle().Which.Should().Be(expiredOrder.Id);
        expiredOrder.Status.Should().Be(OrderStatus.NoShow);
        futureOrder.Status.Should().Be(OrderStatus.Placed);

        // Only the expired order triggers a notification.
        _notifier.Notifications.Should().ContainSingle();
        _notifier.Notifications[0].OrderId.Should().Be(expiredOrder.Id);
        _notifier.Notifications[0].Status.Should().Be(OrderStatus.NoShow);
    }

    [Fact]
    public async Task Given_NoExpiredOrders_When_ProcessingExpired_Then_MarksNothing()
    {
        // Arrange: only future orders
        var baseTime = new DateTime(2026, 11, 3, 12, 0, 0);
        var futureOrder = CreateOrderWithWindow(baseTime.AddHours(1), baseTime.AddHours(1).AddMinutes(15));
        _repo.Orders.Add(futureOrder);

        var clock = new FakeTimeProvider(new DateTimeOffset(baseTime, TimeSpan.Zero));
        var handler = CreateHandler(clock);

        // Act
        var result = await handler.HandleAsync(new ProcessExpiredOrdersCommand());

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.MarkedOrderIds.Should().BeEmpty();
        futureOrder.Status.Should().Be(OrderStatus.Placed);
        _notifier.Notifications.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_CancelledOrPickedUpOrders_When_ProcessingExpired_Then_DoesNotMarkThem()
    {
        // Arrange
        var baseTime = new DateTime(2026, 11, 3, 12, 0, 0);
        var cancelledOrder = CreateOrderWithWindow(baseTime, baseTime.AddMinutes(15));
        cancelledOrder.Cancel();

        var pickedUpOrder = CreateOrderWithWindow(baseTime, baseTime.AddMinutes(15));
        pickedUpOrder.MarkPickedUp();

        _repo.Orders.Add(cancelledOrder);
        _repo.Orders.Add(pickedUpOrder);

        var clock = new FakeTimeProvider(new DateTimeOffset(baseTime.AddMinutes(30), TimeSpan.Zero));
        var handler = CreateHandler(clock);

        // Act
        var result = await handler.HandleAsync(new ProcessExpiredOrdersCommand());

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.MarkedOrderIds.Should().BeEmpty();
        cancelledOrder.Status.Should().Be(OrderStatus.Cancelled);
        pickedUpOrder.Status.Should().Be(OrderStatus.PickedUp);
        _notifier.Notifications.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_MultipleExpiredOrders_When_ProcessingExpired_Then_NotifiesOncePerMarkedOrder()
    {
        // Arrange: two expired orders.
        var baseTime = new DateTime(2026, 11, 3, 12, 0, 0);
        var expired1 = CreateOrderWithWindow(baseTime, baseTime.AddMinutes(15));
        var expired2 = CreateOrderWithWindow(baseTime, baseTime.AddMinutes(15));
        _repo.Orders.Add(expired1);
        _repo.Orders.Add(expired2);

        var clock = new FakeTimeProvider(new DateTimeOffset(baseTime.AddMinutes(20), TimeSpan.Zero));

        // Act
        var result = await CreateHandler(clock).HandleAsync(new ProcessExpiredOrdersCommand());

        // Assert
        result.Value.MarkedOrderIds.Should().BeEquivalentTo([expired1.Id, expired2.Id]);
        _notifier.Notifications.Should().HaveCount(2);
        _notifier.Notifications.Select(n => n.OrderId).Should().BeEquivalentTo([expired1.Id, expired2.Id]);
        _notifier.Notifications.Should().OnlyContain(n => n.Status == OrderStatus.NoShow);
    }

    [Fact]
    public async Task Given_UpdateFails_When_ProcessingExpired_Then_DoesNotNotify()
    {
        // Arrange
        var baseTime = new DateTime(2026, 11, 3, 12, 0, 0);
        var expired = CreateOrderWithWindow(baseTime, baseTime.AddMinutes(15));
        _repo.Orders.Add(expired);
        _repo.UpdateResult = Result.Failure(new Error("DbError", "update failed"));

        var clock = new FakeTimeProvider(new DateTimeOffset(baseTime.AddMinutes(20), TimeSpan.Zero));

        // Act
        var result = await CreateHandler(clock).HandleAsync(new ProcessExpiredOrdersCommand());

        // Assert
        result.Value.MarkedOrderIds.Should().BeEmpty();
        _notifier.Notifications.Should().BeEmpty();
    }
}
