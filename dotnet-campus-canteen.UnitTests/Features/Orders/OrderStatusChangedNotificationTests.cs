using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Features.Orders.Notifications;
using FluentAssertions;
using static dotnet_campus_canteen.Tests.Features.Orders.ReadyTimeTestData;

namespace dotnet_campus_canteen.Tests.Features.Orders;

public sealed class OrderStatusChangedNotificationTests
{
    private static readonly DateTimeOffset OccurredAt = new(2026, 11, 3, 12, 5, 0, TimeSpan.Zero);

    [Fact]
    public void Given_ConfirmedOrder_When_BuildingNotification_Then_CopiesIdentityStatusAndEstimate()
    {
        // Arrange: ACookingOrder is confirmed at Noon with a 10..14 minute estimate.
        var order = ACookingOrder(readyFromMinutes: 10);

        // Act
        var notification = OrderStatusChangedNotification.From(order, OccurredAt);

        // Assert
        notification.OrderId.Should().Be(order.Id);
        notification.StudentId.Should().Be(order.StudentId);
        notification.Status.Should().Be(OrderStatus.Cooking);
        notification.EstimatedReadyFrom.Should().Be(Noon.AddMinutes(10));
        notification.EstimatedReadyTo.Should().Be(Noon.AddMinutes(14));
        notification.OccurredAt.Should().Be(OccurredAt);
    }

    [Fact]
    public void Given_PlacedOrderWithoutEstimate_When_BuildingNotification_Then_EstimateIsNull()
    {
        // Arrange: a freshly placed order has no ready-time estimate yet.
        var order = APlacedOrder();

        // Act
        var notification = OrderStatusChangedNotification.From(order, OccurredAt);

        // Assert
        notification.Status.Should().Be(OrderStatus.Placed);
        notification.EstimatedReadyFrom.Should().BeNull();
        notification.EstimatedReadyTo.Should().BeNull();
    }

    [Fact]
    public void Given_NullOrder_When_BuildingNotification_Then_Throws()
    {
        // Act
        var act = () => OrderStatusChangedNotification.From(null!, OccurredAt);

        // Assert
        act.Should().Throw<ArgumentNullException>();
    }
}
