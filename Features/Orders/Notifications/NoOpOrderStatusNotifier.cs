namespace dotnet_campus_canteen.Features.Orders.Notifications;

/// <summary>
/// Default <see cref="IOrderStatusNotifier"/> that does nothing. Keeps real-time
/// notifications an opt-in concern: handlers can depend on the port unconditionally,
/// and environments without a transport (tests, or <c>Notifications:Enabled = false</c>)
/// get a harmless sink.
/// </summary>
public sealed class NoOpOrderStatusNotifier : IOrderStatusNotifier
{
  public Task NotifyStatusChangedAsync(OrderStatusChangedNotification notification, CancellationToken cancellationToken = default)
    => Task.CompletedTask;
}
