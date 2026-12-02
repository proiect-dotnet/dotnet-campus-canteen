namespace dotnet_campus_canteen.Features.Orders.Notifications;

/// <summary>
/// Port for pushing order status transitions to interested clients (the owning
/// student) in real time. Implementations must never throw back into a command
/// handler: a failed notification must not fail an already-persisted transition.
/// The default no-op implementation (<see cref="NoOpOrderStatusNotifier"/>) is used
/// until the SignalR implementation is wired in.
/// </summary>
public interface IOrderStatusNotifier
{
  Task NotifyStatusChangedAsync(OrderStatusChangedNotification notification, CancellationToken cancellationToken = default);
}
