using System.Text;
using System.Text.Json;
using dotnet_campus_canteen.Domain.Orders.Events;
using dotnet_campus_canteen.Features.Orders.Notifications;
using dotnet_campus_canteen.Infrastructure.Notifications;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace dotnet_campus_canteen.Infrastructure.Messaging;

/// <summary>
/// Consumes <c>OrderStatusChanged</c> events from the broker and pushes them to the owning
/// student over SignalR, decoupling the SignalR fan-out from the request thread and from the
/// relay. Binds a durable queue to the topic exchange with the specific routing key
/// <c>OrderStatusChanged</c> (not <c>#</c>), so only the events this consumer handles are
/// delivered. It deserializes the domain event, re-maps it to the transport DTO
/// <see cref="OrderStatusChangedNotification"/> (the shape clients already expect), and
/// pushes to the student group via <see cref="IHubContext{OrderStatusHub}"/> — mirroring
/// <c>SignalROrderStatusNotifier</c> exactly so delivery reaches the same client. Messages
/// are consumed with manual ack (<c>autoAck: false</c>): ack on success, nack without
/// requeue on failure to avoid poison-message loops (the outbox already guarantees
/// durability and a duplicate push is harmless/idempotent). Disabled unless both
/// <c>Outbox:ConsumerEnabled</c> and <c>RabbitMq:Enabled</c> are true.
/// </summary>
public sealed class OrderEventConsumerBackgroundService : BackgroundService
{
  private const ushort PrefetchCount = 20;
  private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web);

  private readonly RabbitMqConnectionProvider _connectionProvider;
  private readonly IServiceScopeFactory _scopeFactory;
  private readonly RabbitMqOptions _rabbitOptions;
  private readonly OutboxOptions _outboxOptions;
  private readonly ILogger<OrderEventConsumerBackgroundService> _logger;
  private IChannel? _channel;

  public OrderEventConsumerBackgroundService(
    RabbitMqConnectionProvider connectionProvider,
    IServiceScopeFactory scopeFactory,
    IOptions<RabbitMqOptions> rabbitOptions,
    IOptions<OutboxOptions> outboxOptions,
    ILogger<OrderEventConsumerBackgroundService> logger)
  {
    _connectionProvider = connectionProvider;
    _scopeFactory = scopeFactory;
    _rabbitOptions = rabbitOptions.Value;
    _outboxOptions = outboxOptions.Value;
    _logger = logger;
  }

  protected override async Task ExecuteAsync(CancellationToken stoppingToken)
  {
    if (!_outboxOptions.ConsumerEnabled || !_rabbitOptions.Enabled)
    {
      _logger.LogInformation("Order event consumer is disabled");
      return;
    }

    try
    {
      _channel = await _connectionProvider.CreateChannelAsync(publisherConfirms: false, stoppingToken);

      await _channel.QueueDeclareAsync(
        queue: _rabbitOptions.Queue,
        durable: true,
        exclusive: false,
        autoDelete: false,
        arguments: null,
        cancellationToken: stoppingToken);

      await _channel.QueueBindAsync(
        queue: _rabbitOptions.Queue,
        exchange: _rabbitOptions.Exchange,
        routingKey: OrderNotificationGroups.OrderStatusChangedMethod,
        arguments: null,
        cancellationToken: stoppingToken);

      await _channel.BasicQosAsync(prefetchSize: 0, prefetchCount: PrefetchCount, global: false, cancellationToken: stoppingToken);

      var consumer = new AsyncEventingBasicConsumer(_channel);
      consumer.ReceivedAsync += OnMessageReceivedAsync;

      await _channel.BasicConsumeAsync(
        queue: _rabbitOptions.Queue,
        autoAck: false,
        consumerTag: string.Empty,
        noLocal: false,
        exclusive: false,
        arguments: null,
        consumer: consumer,
        cancellationToken: stoppingToken);

      _logger.LogInformation("Order event consumer listening on queue {Queue}", _rabbitOptions.Queue);

      // Keep the service alive; message handling runs on the consumer's callback.
      await Task.Delay(Timeout.Infinite, stoppingToken);
    }
    catch (OperationCanceledException)
    {
      // Application is shutting down.
    }
    catch (Exception ex)
    {
      _logger.LogError(ex, "Order event consumer stopped unexpectedly: {Message}", ex.Message);
    }
  }

  private async Task OnMessageReceivedAsync(object sender, BasicDeliverEventArgs args)
  {
    var channel = _channel;
    if (channel is null)
    {
      return;
    }

    try
    {
      var json = Encoding.UTF8.GetString(args.Body.Span);
      var evt = JsonSerializer.Deserialize<OrderStatusChanged>(json, SerializerOptions)
                ?? throw new InvalidOperationException("Message body deserialized to null OrderStatusChanged");

      // Re-map the domain event to the transport DTO clients listen for. The consumer lives
      // in the delivery boundary, so it owns this translation rather than leaking the domain
      // event over the wire. OccurredAt defaults to now if the event never stamped one.
      var notification = new OrderStatusChangedNotification(
        evt.OrderId,
        evt.StudentId,
        evt.Status,
        evt.EstimatedReadyFrom,
        evt.EstimatedReadyTo,
        evt.OccurredAt ?? DateTimeOffset.UtcNow);

      using var scope = _scopeFactory.CreateScope();
      var hubContext = scope.ServiceProvider.GetRequiredService<IHubContext<OrderStatusHub>>();

      var group = OrderNotificationGroups.ForStudent(notification.StudentId.ToString());
      await hubContext.Clients
        .Group(group)
        .SendAsync(OrderNotificationGroups.OrderStatusChangedMethod, notification, args.CancellationToken);

      await channel.BasicAckAsync(args.DeliveryTag, multiple: false, args.CancellationToken);
      OutboxMetrics.Consumed.Add(1);
    }
    catch (Exception ex)
    {
      _logger.LogError(ex, "Failed to handle order event (delivery {DeliveryTag}): {Message}", args.DeliveryTag, ex.Message);
      // Do not requeue: a message we cannot process would loop forever. The outbox is the
      // durable source of truth, so dropping a bad delivery here is safe.
      await channel.BasicNackAsync(args.DeliveryTag, multiple: false, requeue: false, args.CancellationToken);
      OutboxMetrics.Nacked.Add(1);
    }
  }

  public override async Task StopAsync(CancellationToken cancellationToken)
  {
    await base.StopAsync(cancellationToken);
    if (_channel is not null)
    {
      await _channel.DisposeAsync();
      _channel = null;
    }
  }
}
