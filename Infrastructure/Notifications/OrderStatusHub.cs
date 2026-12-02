using dotnet_campus_canteen.Infrastructure.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace dotnet_campus_canteen.Infrastructure.Notifications;

/// <summary>
/// Real-time channel for order status updates. Any authenticated user may connect;
/// on connect we add the connection to that user's own group (<c>student:{sub}</c>)
/// so the notifier can push only their order events to them. Clients listen for the
/// <see cref="OrderNotificationGroups.OrderStatusChangedMethod"/> method; the hub
/// itself exposes no server-callable methods (it is push-only).
/// </summary>
[Authorize(Policy = AuthorizationPolicies.Authenticated)]
public sealed class OrderStatusHub : Hub
{
  private readonly ILogger<OrderStatusHub> _logger;

  public OrderStatusHub(ILogger<OrderStatusHub> logger)
  {
    _logger = logger;
  }

  public override async Task OnConnectedAsync()
  {
    var studentId = OrderNotificationGroups.ResolveStudentId(Context.User!);
    if (string.IsNullOrWhiteSpace(studentId))
    {
      // Authenticated but no subject claim: nothing to target. Let the connection
      // stay open (it simply receives nothing) rather than tearing it down.
      _logger.LogWarning("Order hub connection {ConnectionId} has no subject claim; it will receive no events", Context.ConnectionId);
      await base.OnConnectedAsync();
      return;
    }

    await Groups.AddToGroupAsync(Context.ConnectionId, OrderNotificationGroups.ForStudent(studentId));
    _logger.LogInformation("Order hub connection {ConnectionId} joined group for student {StudentId}", Context.ConnectionId, studentId);
    await base.OnConnectedAsync();
  }
}
