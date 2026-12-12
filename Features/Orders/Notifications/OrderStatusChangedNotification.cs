using dotnet_campus_canteen.Domain.Orders;

namespace dotnet_campus_canteen.Features.Orders.Notifications;

/// <summary>
/// Immutable payload describing a single order status transition, pushed to the
/// owning student in real time by <c>OrderEventConsumerBackgroundService</c> after the
/// event is relayed through RabbitMQ. It carries only what a client needs to react to the
/// change; it is not a persistence model and not the domain event (see
/// <c>Domain/Orders/Events/OrderStatusChanged</c>).
/// </summary>
public record OrderStatusChangedNotification(
  Guid OrderId,
  Guid StudentId,
  OrderStatus Status,
  DateTimeOffset? EstimatedReadyFrom,
  DateTimeOffset? EstimatedReadyTo,
  DateTimeOffset OccurredAt)
{
  /// <summary>
  /// Builds a notification from an order's current state. Call this after the
  /// transition has been applied and persisted so the payload reflects the stored state.
  /// </summary>
  /// <param name="order">The order whose status has just changed.</param>
  /// <param name="occurredAt">When the transition was observed.</param>
  public static OrderStatusChangedNotification From(Order order, DateTimeOffset occurredAt)
  {
    ArgumentNullException.ThrowIfNull(order);

    return new OrderStatusChangedNotification(
      order.Id,
      order.StudentId,
      order.Status,
      order.EstimatedReadyFrom,
      order.EstimatedReadyTo,
      occurredAt);
  }
}
