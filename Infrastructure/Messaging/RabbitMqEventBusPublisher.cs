using System.Text;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;

namespace dotnet_campus_canteen.Infrastructure.Messaging;

/// <summary>
/// Publishes outbox payloads to the durable topic exchange with the row's <c>Type</c> as
/// the routing key. Messages are persistent (survive a broker restart) and sent on a
/// channel with publisher confirms enabled: <see cref="IChannel.BasicPublishAsync"/> awaits
/// the broker ack, so a publish the broker never confirms throws and the relay retries the
/// row. One confirm-enabled channel is cached and reused across publishes, guarded by a
/// semaphore (an <see cref="IChannel"/> is not safe for concurrent use); it is lazily
/// re-created if it closes (e.g. after a connection recovery). Registered as a singleton.
/// </summary>
public sealed class RabbitMqEventBusPublisher : IEventBusPublisher, IAsyncDisposable
{
  private readonly RabbitMqConnectionProvider _connectionProvider;
  private readonly RabbitMqOptions _options;
  private readonly ILogger<RabbitMqEventBusPublisher> _logger;
  private readonly SemaphoreSlim _gate = new(1, 1);
  private IChannel? _channel;

  public RabbitMqEventBusPublisher(
    RabbitMqConnectionProvider connectionProvider,
    IOptions<RabbitMqOptions> options,
    ILogger<RabbitMqEventBusPublisher> logger)
  {
    _connectionProvider = connectionProvider;
    _options = options.Value;
    _logger = logger;
  }

  public async Task PublishAsync(string type, string payload, CancellationToken cancellationToken)
  {
    ArgumentException.ThrowIfNullOrWhiteSpace(type);
    ArgumentNullException.ThrowIfNull(payload);

    var body = Encoding.UTF8.GetBytes(payload);
    var properties = new BasicProperties
    {
      Persistent = true,
      ContentType = "application/json",
      Type = type,
    };

    await _gate.WaitAsync(cancellationToken);
    try
    {
      var channel = await GetChannelAsync(cancellationToken);
      // mandatory=false: an unroutable message is dropped rather than returned. With
      // publisher confirms on, the awaited ack still guarantees the broker accepted it.
      await channel.BasicPublishAsync(
        exchange: _options.Exchange,
        routingKey: type,
        mandatory: false,
        basicProperties: properties,
        body: body,
        cancellationToken: cancellationToken);
    }
    finally
    {
      _gate.Release();
    }
  }

  private async Task<IChannel> GetChannelAsync(CancellationToken cancellationToken)
  {
    if (_channel is { IsOpen: true })
    {
      return _channel;
    }

    if (_channel is not null)
    {
      await _channel.DisposeAsync();
      _channel = null;
    }

    _channel = await _connectionProvider.CreateChannelAsync(publisherConfirms: true, cancellationToken);
    return _channel;
  }

  public async ValueTask DisposeAsync()
  {
    if (_channel is not null)
    {
      await _channel.DisposeAsync();
      _channel = null;
    }

    _gate.Dispose();
  }
}
