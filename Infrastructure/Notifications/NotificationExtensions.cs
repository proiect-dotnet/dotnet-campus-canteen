using dotnet_campus_canteen.Features.Orders.Notifications;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace dotnet_campus_canteen.Infrastructure.Notifications;

public static class NotificationExtensions
{
  /// <summary>
  /// Wires real-time order notifications. SignalR itself is always registered (the hub
  /// is mapped unconditionally), but the active <see cref="IOrderStatusNotifier"/> is
  /// only swapped from the no-op to the SignalR implementation when
  /// <c>Notifications:Enabled</c> is true (the default). When disabled, the no-op
  /// registered by <c>AddFeatureHandlers</c> stays in place and nothing is pushed.
  /// </summary>
  public static IServiceCollection AddOrderNotifications(this IServiceCollection services, IConfiguration configuration)
  {
    services.Configure<NotificationOptions>(configuration.GetSection(NotificationOptions.SectionName));

    var options = configuration.GetSection(NotificationOptions.SectionName).Get<NotificationOptions>()
                  ?? new NotificationOptions();

    services.AddSignalR();

    if (options.Enabled)
    {
      // Override the no-op default from AddFeatureHandlers with the real notifier.
      services.Replace(ServiceDescriptor.Singleton<IOrderStatusNotifier, SignalROrderStatusNotifier>());
    }

    return services;
  }
}
