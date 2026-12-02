using dotnet_campus_canteen.Domain.Orders;

namespace dotnet_campus_canteen.Features.Orders.Notifications;

/// <summary>
/// Helper for the one notification pattern every status-transition handler shares:
/// after a transition has been persisted, push it to the owning student. A failed
/// notification must never fail an already-committed transition, so any exception is
/// logged and swallowed. Call this only after <c>UpdateAsync</c> has succeeded.
/// </summary>
public static class OrderStatusNotifierExtensions
{
  public static async Task NotifyStatusChangedSafelyAsync(
    this IOrderStatusNotifier notifier,
    Order order,
    TimeProvider timeProvider,
    ILogger logger,
    CancellationToken cancellationToken = default)
  {
    ArgumentNullException.ThrowIfNull(notifier);
    ArgumentNullException.ThrowIfNull(order);
    ArgumentNullException.ThrowIfNull(timeProvider);
    ArgumentNullException.ThrowIfNull(logger);

    try
    {
      var notification = OrderStatusChangedNotification.From(order, timeProvider.GetUtcNow());
      await notifier.NotifyStatusChangedAsync(notification, cancellationToken);
    }
    catch (Exception ex)
    {
      // The transition is already persisted; a notification failure is non-fatal.
      logger.LogWarning(ex, "Failed to notify status change for Order {Id} (status {Status}): {Message}",
        order.Id, order.Status, ex.Message);
    }
  }
}
