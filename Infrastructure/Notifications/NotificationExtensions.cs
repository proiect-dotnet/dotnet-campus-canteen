namespace dotnet_campus_canteen.Infrastructure.Notifications;

public static class NotificationExtensions
{
  /// <summary>
  /// Registers SignalR so the order hub can be mapped and the order-event consumer can push
  /// to it. Real-time delivery now flows through the transactional outbox: a status
  /// transition writes an outbox row in the same transaction, the relay publishes it to
  /// RabbitMQ, and <c>OrderEventConsumerBackgroundService</c> pushes it to the owning
  /// student over this hub. There is no longer an inline <c>IOrderStatusNotifier</c> on the
  /// request path (removed in the Wave 5 cutover); SignalR itself is always registered
  /// because the hub is mapped unconditionally.
  /// </summary>
  public static IServiceCollection AddOrderNotifications(this IServiceCollection services, IConfiguration configuration)
  {
    services.Configure<NotificationOptions>(configuration.GetSection(NotificationOptions.SectionName));
    services.AddSignalR();
    return services;
  }
}
