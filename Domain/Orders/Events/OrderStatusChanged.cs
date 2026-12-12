using dotnet_campus_canteen.Domain.Common;

namespace dotnet_campus_canteen.Domain.Orders.Events;

/// <summary>
/// Domain event raised by <see cref="Order"/> on every successful status transition.
/// This is the domain-layer event (source of truth for "what happened"); it is distinct
/// from the transport-layer <c>OrderStatusChangedNotification</c> in Features/Orders.
/// <see cref="OccurredAt"/> is null unless the transition already knows its time
/// (e.g. confirm), in which case the outbox stamps it at drain time.
/// </summary>
public record OrderStatusChanged(
  Guid OrderId,
  Guid StudentId,
  OrderStatus Status,
  DateTimeOffset? EstimatedReadyFrom,
  DateTimeOffset? EstimatedReadyTo,
  DateTimeOffset? OccurredAt) : IDomainEvent;
