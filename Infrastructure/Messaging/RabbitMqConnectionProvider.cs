using dotnet_campus_canteen.Infrastructure.Notifications;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;

namespace dotnet_campus_canteen.Infrastructure.Messaging;

/// <summary>
/// Owns the single application-wide RabbitMQ connection. The connection is opened lazily
/// (on first use) and guarded by a <see cref="SemaphoreSlim"/> so concurrent callers (the
/// relay and the consumer) share one connection. Automatic recovery is enabled, so a
/// dropped connection and its topology are re-established by the client. The durable topic
/// exchange is declared once, right after the connection opens. Registered as a singleton;
/// <see cref="DisposeAsync"/> closes the connection on shutdown.
/// </summary>
public sealed class RabbitMqConnectionProvider : IAsyncDisposable
{
  private readonly RabbitMqOptions _options;
  private readonly ILogger<RabbitMqConnectionProvider> _logger;
  private readonly SemaphoreSlim _gate = new(1, 1);
  private IConnection? _connection;

  public RabbitMqConnectionProvider(IOptions<RabbitMqOptions> options, ILogger<RabbitMqConnectionProvider> logger)
  {
    _options = options.Value;
    _logger = logger;
  }

  /// <summary>
  /// Opens a fresh channel on the shared connection. Callers own the returned channel and
  /// must dispose it. Publisher confirms are configurable per channel via
  /// <paramref name="publisherConfirms"/> (the relay enables them; the consumer does not).
  /// </summary>
  public async Task<IChannel> CreateChannelAsync(bool publisherConfirms, CancellationToken cancellationToken)
  {
    var connection = await GetConnectionAsync(cancellationToken);
    var channelOptions = new CreateChannelOptions(
      publisherConfirmationsEnabled: publisherConfirms,
      publisherConfirmationTrackingEnabled: publisherConfirms);
    return await connection.CreateChannelAsync(channelOptions, cancellationToken);
  }

  private async Task<IConnection> GetConnectionAsync(CancellationToken cancellationToken)
  {
    var existing = _connection;
    if (existing is { IsOpen: true })
    {
      return existing;
    }

    await _gate.WaitAsync(cancellationToken);
    try
    {
      if (_connection is { IsOpen: true })
      {
        return _connection;
      }

      // Dispose a dead connection before replacing it so we don't leak sockets on recovery.
      if (_connection is not null)
      {
        await _connection.DisposeAsync();
        _connection = null;
      }

      var factory = new ConnectionFactory
      {
        HostName = _options.HostName,
        Port = _options.Port,
        UserName = _options.UserName,
        Password = _options.Password,
        VirtualHost = _options.VirtualHost,
        AutomaticRecoveryEnabled = true,
      };

      _logger.LogInformation(
        "Opening RabbitMQ connection to {HostName}:{Port} vhost {VirtualHost}",
        _options.HostName, _options.Port, _options.VirtualHost);

      var connection = await factory.CreateConnectionAsync(cancellationToken);

      // Declare the full topology once, on a short-lived channel, before the connection is
      // handed out for publishing or consuming. Declaration is idempotent. Declaring the
      // durable queue and its binding HERE (not only in the consumer) is what makes delivery
      // race-free: the queue exists and is bound to the exchange before the relay's first
      // publish, so a message published while the consumer is still starting up is routed to
      // the durable queue and waits there, instead of being silently dropped by the topic
      // exchange (which discards messages that match no bound queue).
      await using (var channel = await connection.CreateChannelAsync(cancellationToken: cancellationToken))
      {
        await channel.ExchangeDeclareAsync(
          exchange: _options.Exchange,
          type: ExchangeType.Topic,
          durable: true,
          autoDelete: false,
          arguments: null,
          cancellationToken: cancellationToken);

        await channel.QueueDeclareAsync(
          queue: _options.Queue,
          durable: true,
          exclusive: false,
          autoDelete: false,
          arguments: null,
          cancellationToken: cancellationToken);

        await channel.QueueBindAsync(
          queue: _options.Queue,
          exchange: _options.Exchange,
          routingKey: OrderNotificationGroups.OrderStatusChangedMethod,
          arguments: null,
          cancellationToken: cancellationToken);
      }

      _connection = connection;
      return connection;
    }
    finally
    {
      _gate.Release();
    }
  }

  public async ValueTask DisposeAsync()
  {
    if (_connection is not null)
    {
      await _connection.DisposeAsync();
      _connection = null;
    }

    _gate.Dispose();
  }
}
