using dotnet_campus_canteen.Features.Orders.Notifications;
using Microsoft.AspNetCore.SignalR;

namespace dotnet_campus_canteen.Infrastructure.Notifications;

/// <summary>
/// Pushes order status transitions to the owning student over the SignalR hub,
/// targeting the student's own group so one student never sees another's events.
/// Implements the <see cref="IOrderStatusNotifier"/> port; handlers depend only on
/// the port, not on SignalR.
/// </summary>
public sealed class SignalROrderStatusNotifier : IOrderStatusNotifier
{
  private readonly IHubContext<OrderStatusHub> _hubContext;

  public SignalROrderStatusNotifier(IHubContext<OrderStatusHub> hubContext)
  {
    _hubContext = hubContext;
  }

  public Task NotifyStatusChangedAsync(OrderStatusChangedNotification notification, CancellationToken cancellationToken = default)
  {
    ArgumentNullException.ThrowIfNull(notification);

    var group = OrderNotificationGroups.ForStudent(notification.StudentId.ToString());
    return _hubContext.Clients
      .Group(group)
      .SendAsync(OrderNotificationGroups.OrderStatusChangedMethod, notification, cancellationToken);
  }
}
