namespace dotnet_campus_canteen.Infrastructure.Messaging;

/// <summary>
/// Binds the <c>RabbitMq</c> configuration section. The broker is optional: when
/// <see cref="Enabled"/> is false the app registers a no-op publisher and never opens a
/// connection, so the API runs (and the integration suite passes) without a broker.
/// </summary>
public class RabbitMqOptions
{
  public const string SectionName = "RabbitMq";

  public bool Enabled { get; set; }

  public string HostName { get; set; } = "localhost";

  public int Port { get; set; } = 5672;

  public string UserName { get; set; } = "guest";

  public string Password { get; set; } = "guest";

  public string VirtualHost { get; set; } = "/";

  /// <summary>The durable topic exchange order events are published to.</summary>
  public string Exchange { get; set; } = "order.events";

  /// <summary>The durable queue the SignalR consumer binds and reads from.</summary>
  public string Queue { get; set; } = "order.events.signalr";
}
