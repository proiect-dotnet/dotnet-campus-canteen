namespace dotnet_campus_canteen.Infrastructure.Messaging;

public static class MessagingExtensions
{
  /// <summary>
  /// Registers the messaging options, the RabbitMQ connection provider, and the event-bus
  /// publisher. The publisher is registered unconditionally; whether the broker is actually
  /// used is decided at runtime from <see cref="RabbitMqOptions"/> via <c>IOptions</c> (the
  /// relay and consumer self-disable when <c>RabbitMq:Enabled</c> is false). Deciding the
  /// implementation here from a registration-time config read was fragile: a layered config
  /// (e.g. a test host adding in-memory overrides after the app's sources) is not yet
  /// reflected when this runs, so the wrong implementation could be chosen. Keeping one
  /// runtime source of truth (IOptions) avoids that.
  /// </summary>
  public static IServiceCollection AddMessaging(this IServiceCollection services, IConfiguration configuration)
  {
    services.Configure<RabbitMqOptions>(configuration.GetSection(RabbitMqOptions.SectionName));
    services.Configure<OutboxOptions>(configuration.GetSection(OutboxOptions.SectionName));

    // The connection provider and publisher are registered unconditionally (both lazy — they
    // open no connection until first used). The relay only calls the publisher when the
    // broker is enabled, and the consumer self-disables otherwise, so nothing touches the
    // broker when RabbitMq:Enabled is false.
    services.AddSingleton<RabbitMqConnectionProvider>();
    services.AddSingleton<IEventBusPublisher, RabbitMqEventBusPublisher>();

    return services;
  }
}
