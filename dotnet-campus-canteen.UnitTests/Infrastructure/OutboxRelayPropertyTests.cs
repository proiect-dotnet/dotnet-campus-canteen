using dotnet_campus_canteen.Infrastructure;
using dotnet_campus_canteen.Infrastructure.Messaging;
using dotnet_campus_canteen.Tests.TestDoubles;
using FsCheck;
using FsCheck.Xunit;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace dotnet_campus_canteen.Tests.Infrastructure;

/// <summary>
/// Property-based invariants for the relay's per-row state machine over a random sequence of
/// publish outcomes against a single outbox row. Deterministic: the clock advances by a
/// fixed step between ticks so a failed row is always due on the next tick, and the fake
/// publisher replays the generated outcome sequence.
/// </summary>
public class OutboxRelayPropertyTests
{
  private const int MaxAttempts = 8;
  private const int BaseBackoffSeconds = 2;
  private const int MaxBackoffSeconds = 60;

  [Property(MaxTest = 80)]
  public bool Relay_state_machine_respects_invariants(bool[] rawOutcomes)
  {
    // Normalize into a bounded, non-empty sequence so each run exercises at least one tick.
    var outcomes = (rawOutcomes is { Length: > 0 } ? rawOutcomes : [false])
      .Take(20)
      .ToArray();

    using var connection = new SqliteConnection("DataSource=:memory:");
    connection.Open();
    var dbOptions = new DbContextOptionsBuilder<CampusCanteenDbContext>()
      .UseSqlite(connection)
      .Options;
    using var db = new CampusCanteenDbContext(dbOptions);
    db.Database.EnsureCreated();

    var start = new DateTimeOffset(2026, 12, 9, 12, 0, 0, TimeSpan.Zero);
    var clock = new FakeTimeProvider(start);

    var row = new OutboxMessage
    {
      Id = Guid.NewGuid(),
      Type = "OrderStatusChanged",
      Payload = "{}",
      OccurredAt = start,
    };
    db.OutboxMessages.Add(row);
    db.SaveChanges();

    var options = new OutboxOptions
    {
      RelayEnabled = true,
      BatchSize = 10,
      MaxAttempts = MaxAttempts,
      BaseBackoffSeconds = BaseBackoffSeconds,
      MaxBackoffSeconds = MaxBackoffSeconds,
    };
    var relay = CreateRelay(clock, options);

    var publisher = new FakeEventBusPublisher(outcomes);

    var prevAttempts = 0;
    var prevNextAttempt = (DateTimeOffset?)null;
    var prevPublishCount = 0;
    var wasProcessed = false;

    foreach (var _ in outcomes)
    {
      // Once processed, a tick must never publish the row again.
      var before = Reload(db, row.Id);
      relay.ProcessBatchAsync(db, publisher, CancellationToken.None).GetAwaiter().GetResult();
      var after = Reload(db, row.Id);

      if (wasProcessed && publisher.PublishCount != prevPublishCount)
      {
        return false; // republished after being processed
      }

      // Attempts is monotonic non-decreasing.
      if (after.Attempts < prevAttempts)
      {
        return false;
      }

      // If this tick failed (attempts grew) and the row is not yet processed, NextAttemptAt
      // must strictly increase versus the previous failure — until the backoff cap, where it
      // may stay equal (constant cap offset applied from a later 'now').
      if (!after.ProcessedAt.HasValue && after.Attempts > before.Attempts && prevNextAttempt.HasValue
          && after.NextAttemptAt.HasValue)
      {
        var prevOffsetAtCap = prevAttempts >= 1 && Backoff(prevAttempts) >= MaxBackoffSeconds;
        if (!prevOffsetAtCap && after.NextAttemptAt.Value <= prevNextAttempt.Value)
        {
          return false;
        }
      }

      if (after.ProcessedAt.HasValue)
      {
        wasProcessed = true;
      }

      prevAttempts = after.Attempts;
      prevNextAttempt = after.NextAttemptAt;
      prevPublishCount = publisher.PublishCount;

      // Advance time well past any backoff so the row is due on the next tick (determinism).
      clock.Advance(TimeSpan.FromSeconds(MaxBackoffSeconds + 1));
    }

    return true;
  }

  private static int Backoff(int attempts) =>
    (int)Math.Min(BaseBackoffSeconds * Math.Pow(2, attempts - 1), MaxBackoffSeconds);

  private static OutboxMessage Reload(CampusCanteenDbContext db, Guid id) =>
    db.OutboxMessages.AsNoTracking().Single(m => m.Id == id);

  private static OutboxRelayBackgroundService CreateRelay(TimeProvider clock, OutboxOptions options)
  {
    var scopeFactory = new ServiceCollection().BuildServiceProvider().GetRequiredService<IServiceScopeFactory>();
    return new OutboxRelayBackgroundService(
      scopeFactory,
      clock,
      Options.Create(options),
      Options.Create(new RabbitMqOptions { Enabled = true }),
      NullLogger<OutboxRelayBackgroundService>.Instance);
  }
}
