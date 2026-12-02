namespace dotnet_campus_canteen.Infrastructure.Notifications;

/// <summary>
/// Configuration for real-time order notifications (SignalR). When disabled, the
/// no-op notifier stays registered and the hub pushes nothing, so the pull endpoints
/// remain the only way to read status.
/// </summary>
public class NotificationOptions
{
  public const string SectionName = "Notifications";

  /// <summary>Whether to push order status transitions over the SignalR hub. Default: true.</summary>
  public bool Enabled { get; set; } = true;
}
