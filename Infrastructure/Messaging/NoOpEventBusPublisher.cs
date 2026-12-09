namespace dotnet_campus_canteen.Infrastructure.Messaging;

/// <summary>
/// Publisher used when <c>RabbitMq:Enabled</c> is false: it accepts the publish and does
/// nothing, so the relay (if enabled) marks rows processed without a broker. This keeps the
/// app and the integration suite runnable without RabbitMQ.
/// </summary>
public sealed class NoOpEventBusPublisher : IEventBusPublisher
{
  public Task PublishAsync(string type, string payload, CancellationToken cancellationToken) => Task.CompletedTask;
}
