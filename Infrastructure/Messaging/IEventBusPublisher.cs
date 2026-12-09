namespace dotnet_campus_canteen.Infrastructure.Messaging;

/// <summary>
/// Transport-agnostic port the outbox relay publishes through. Implementations deliver a
/// serialized event to the message bus. The relay passes the outbox row's
/// <c>Type</c> (used as the routing key / message type) and <c>Payload</c> (the JSON
/// string) verbatim, so this port knows nothing about the domain event shape or the broker.
/// </summary>
public interface IEventBusPublisher
{
  /// <summary>
  /// Publishes <paramref name="payload"/> under the given <paramref name="type"/>.
  /// Throws if the broker does not confirm the publish, so the relay can retry the row.
  /// </summary>
  /// <param name="type">The event type name, used as the routing key.</param>
  /// <param name="payload">The serialized event body (JSON).</param>
  /// <param name="cancellationToken">Cancellation token.</param>
  Task PublishAsync(string type, string payload, CancellationToken cancellationToken);
}
