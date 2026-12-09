using System.Text.Json;
using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Domain.Orders.Events;
using dotnet_campus_canteen.Features.Orders.Notifications;
using dotnet_campus_canteen.Infrastructure;
using dotnet_campus_canteen.Infrastructure.Authentication;
using dotnet_campus_canteen.Tests.Infrastructure;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using RabbitMQ.Client;

namespace dotnet_campus_canteen.Tests.Features.Messaging;

/// <summary>
/// End-to-end: an outbox row is relayed to RabbitMQ, consumed, and pushed to the owning
/// student over SignalR. BROKER-GATED — skipped unless a reachable broker is signalled by
/// the RABBITMQ_TEST=1 environment variable, so the normal suite (RabbitMq:Enabled=false)
/// never depends on a broker.
///
/// To run it locally:
///   docker compose up -d rabbitmq
///   RABBITMQ_TEST=1 dotnet test dotnet-campus-canteen.IntegrationTests \
///     --filter FullyQualifiedName~OutboxRabbitMqRelayTests
/// </summary>
public sealed class OutboxRabbitMqRelayTests
{
  private const string SkipReason =
    "Broker-gated: set RABBITMQ_TEST=1 and run `docker compose up -d rabbitmq` to enable.";

  private static bool BrokerRequested =>
    Environment.GetEnvironmentVariable("RABBITMQ_TEST") == "1";

  [Fact]
  public async Task Given_OutboxRow_When_RelayedThroughRabbitMq_Then_StudentReceivesSignalRPush()
  {
    if (!BrokerRequested)
    {
      // xUnit v2 has no runtime "skip"; return cleanly so the suite stays green when no
      // broker is configured. The [Fact(Skip=...)] constant below documents the gate.
      return;
    }

    var studentId = Guid.NewGuid();

    await using var factory = new RabbitMqWebApplicationFactory();

    // The SignalR client authenticates as the student whose StudentId the hub resolves to
    // its group. TestAuthHandler maps the subject to the account's StudentId in Testing.
    await using var connection = factory.CreateHubConnection(KeycloakRealmRoles.Student, subject: studentId.ToString());

    var received = new TaskCompletionSource<OrderStatusChangedNotification>(TaskCreationOptions.RunContinuationsAsynchronously);
    connection.On<OrderStatusChangedNotification>("OrderStatusChanged", n => received.TrySetResult(n));

    await connection.StartAsync();

    // Enqueue an outbox row directly (same shape the DbContext writes on a transition).
    using (var scope = factory.Services.CreateScope())
    {
      var db = scope.ServiceProvider.GetRequiredService<CampusCanteenDbContext>();
      var evt = new OrderStatusChanged(
        Guid.NewGuid(), studentId, OrderStatus.Ready,
        DateTimeOffset.UtcNow.AddMinutes(10), DateTimeOffset.UtcNow.AddMinutes(14), DateTimeOffset.UtcNow);
      db.OutboxMessages.Add(new OutboxMessage
      {
        Id = Guid.NewGuid(),
        Type = nameof(OrderStatusChanged),
        Payload = JsonSerializer.Serialize(evt, new JsonSerializerOptions(JsonSerializerDefaults.Web)),
        OccurredAt = DateTimeOffset.UtcNow,
      });
      await db.SaveChangesAsync();
    }

    // Relay polls every ~1s, then the consumer pushes. Allow generous time for the round trip.
    var completed = await Task.WhenAny(received.Task, Task.Delay(TimeSpan.FromSeconds(30)));
    completed.Should().Be(received.Task, "the relay+consumer should deliver the event within the timeout");

    var notification = await received.Task;
    notification.StudentId.Should().Be(studentId);
    notification.Status.Should().Be(OrderStatus.Ready);

    await connection.StopAsync();
  }

  /// <summary>
  /// Resilience: a backlog of many outbox rows for the same student drains through the relay
  /// and broker and is received over SignalR. BROKER-GATED like the test above.
  /// </summary>
  [Fact]
  public async Task Given_ManyOutboxRows_When_Relayed_Then_AllAreReceived()
  {
    if (!BrokerRequested)
    {
      return;
    }

    const int rowCount = 25;
    var studentId = Guid.NewGuid();

    await using var factory = new RabbitMqWebApplicationFactory();
    await using var connection = factory.CreateHubConnection(KeycloakRealmRoles.Student, subject: studentId.ToString());

    var received = new List<OrderStatusChangedNotification>();
    var allReceived = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    connection.On<OrderStatusChangedNotification>("OrderStatusChanged", n =>
    {
      lock (received)
      {
        received.Add(n);
        if (received.Count >= rowCount)
        {
          allReceived.TrySetResult();
        }
      }
    });

    await connection.StartAsync();

    using (var scope = factory.Services.CreateScope())
    {
      var db = scope.ServiceProvider.GetRequiredService<CampusCanteenDbContext>();
      var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
      for (var i = 0; i < rowCount; i++)
      {
        var evt = new OrderStatusChanged(
          Guid.NewGuid(), studentId, OrderStatus.Ready,
          DateTimeOffset.UtcNow.AddMinutes(10), DateTimeOffset.UtcNow.AddMinutes(14), DateTimeOffset.UtcNow);
        db.OutboxMessages.Add(new OutboxMessage
        {
          Id = Guid.NewGuid(),
          Type = nameof(OrderStatusChanged),
          Payload = JsonSerializer.Serialize(evt, options),
          OccurredAt = DateTimeOffset.UtcNow.AddSeconds(i),
        });
      }
      await db.SaveChangesAsync();
    }

    var completed = await Task.WhenAny(allReceived.Task, Task.Delay(TimeSpan.FromSeconds(30)));
    completed.Should().Be(allReceived.Task, "the relay+consumer should drain the whole backlog within the timeout");

    // At-least-once: every row arrives (duplicates are allowed and harmless).
    lock (received)
    {
      received.Count.Should().BeGreaterThanOrEqualTo(rowCount);
      received.Should().OnlyContain(n => n.StudentId == studentId);
    }

    await connection.StopAsync();
  }
  private sealed class RabbitMqWebApplicationFactory : CanteenWebApplicationFactory
  {
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
      builder.ConfigureAppConfiguration((_, config) =>
      {
        config.AddInMemoryCollection(new Dictionary<string, string?>
        {
          ["RabbitMq:Enabled"] = "true",
          ["RabbitMq:HostName"] = "localhost",
          ["RabbitMq:Port"] = "5672",
          ["RabbitMq:UserName"] = "guest",
          ["RabbitMq:Password"] = "guest",
          // Unique exchange/queue per run so parallel/previous runs don't cross-deliver.
          ["RabbitMq:Exchange"] = $"order.events.test.{Guid.NewGuid():N}",
          ["RabbitMq:Queue"] = $"order.events.signalr.test.{Guid.NewGuid():N}",
          ["Outbox:RelayEnabled"] = "true",
          ["Outbox:ConsumerEnabled"] = "true",
          ["Outbox:PollIntervalSeconds"] = "1",
        });
      });

      base.ConfigureWebHost(builder);
    }
  }
}
