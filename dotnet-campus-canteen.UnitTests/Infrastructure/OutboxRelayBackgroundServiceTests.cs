using dotnet_campus_canteen.Infrastructure;
using dotnet_campus_canteen.Infrastructure.Messaging;
using dotnet_campus_canteen.Tests.TestDoubles;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace dotnet_campus_canteen.Tests.Infrastructure;

/// <summary>
/// Unit tests for the outbox relay's batch logic (<c>ProcessBatchAsync</c>, internally
/// visible), driven over a real in-memory SQLite <see cref="CampusCanteenDbContext"/> with a
/// fake publisher and fake clock. No broker is involved: these cover the state machine
/// (processed on success, backoff + attempt increment on failure, dead-letter at MaxAttempts,
/// skipping rows whose NextAttemptAt is in the future).
/// </summary>
public sealed class OutboxRelayBackgroundServiceTests : IDisposable
{
  private readonly SqliteConnection _connection;
  private readonly CampusCanteenDbContext _db;
  private readonly FakeTimeProvider _clock;

  public OutboxRelayBackgroundServiceTests()
  {
    _connection = new SqliteConnection("DataSource=:memory:");
    _connection.Open();

    var options = new DbContextOptionsBuilder<CampusCanteenDbContext>()
      .UseSqlite(_connection)
      .Options;

    _db = new CampusCanteenDbContext(options);
    _db.Database.EnsureCreated();

    _clock = new FakeTimeProvider(new DateTimeOffset(2026, 12, 9, 12, 0, 0, TimeSpan.Zero));
  }

  public void Dispose()
  {
    _db.Dispose();
    _connection.Dispose();
  }

  private OutboxRelayBackgroundService CreateRelay(OutboxOptions options)
  {
    // ProcessBatchAsync takes the context + publisher directly, so an empty provider
    // satisfies the IServiceScopeFactory constructor dependency without being used.
    var scopeFactory = new ServiceCollection().BuildServiceProvider().GetRequiredService<IServiceScopeFactory>();
    return new OutboxRelayBackgroundService(
      scopeFactory,
      _clock,
      Options.Create(options),
      Options.Create(new RabbitMqOptions { Enabled = true }),
      NullLogger<OutboxRelayBackgroundService>.Instance);
  }

  private OutboxMessage AddRow(DateTimeOffset? occurredAt = null)
  {
    var row = new OutboxMessage
    {
      Id = Guid.NewGuid(),
      Type = "OrderStatusChanged",
      Payload = "{\"orderId\":\"x\"}",
      OccurredAt = occurredAt ?? _clock.GetUtcNow(),
    };
    _db.OutboxMessages.Add(row);
    _db.SaveChanges();
    return row;
  }

  private static OutboxOptions DefaultOptions() => new()
  {
    RelayEnabled = true,
    BatchSize = 50,
    MaxAttempts = 3,
    BaseBackoffSeconds = 2,
    MaxBackoffSeconds = 300,
  };

  [Fact]
  public async Task Given_DueRow_When_PublishSucceeds_Then_RowIsMarkedProcessed()
  {
    var row = AddRow();
    var publisher = new FakeEventBusPublisher { DefaultSucceeds = true };
    var relay = CreateRelay(DefaultOptions());

    await relay.ProcessBatchAsync(_db, publisher, CancellationToken.None);

    var stored = await _db.OutboxMessages.AsNoTracking().SingleAsync(m => m.Id == row.Id);
    stored.ProcessedAt.Should().Be(_clock.GetUtcNow());
    stored.Attempts.Should().Be(0);
    stored.NextAttemptAt.Should().BeNull();
    stored.LastError.Should().BeNull();
    publisher.Published.Should().ContainSingle();
    publisher.Published[0].Should().Be(("OrderStatusChanged", row.Payload));
  }

  [Fact]
  public async Task Given_DueRow_When_PublishFails_Then_AttemptsIncrementAndBackoffSetButNotProcessed()
  {
    var row = AddRow();
    var publisher = new FakeEventBusPublisher { DefaultSucceeds = false };
    var relay = CreateRelay(DefaultOptions());

    await relay.ProcessBatchAsync(_db, publisher, CancellationToken.None);

    var stored = await _db.OutboxMessages.AsNoTracking().SingleAsync(m => m.Id == row.Id);
    stored.ProcessedAt.Should().BeNull();
    stored.Attempts.Should().Be(1);
    stored.LastError.Should().Be("publish failed");
    // First failure: Base * 2^0 = 2 seconds.
    stored.NextAttemptAt.Should().Be(_clock.GetUtcNow().AddSeconds(2));
  }

  [Fact]
  public async Task Given_RepeatedFailures_When_BackoffApplied_Then_NextAttemptGrowsExponentiallyUntilCap()
  {
    var options = DefaultOptions();
    options.MaxAttempts = 10;
    options.BaseBackoffSeconds = 2;
    options.MaxBackoffSeconds = 20;
    var row = AddRow();
    var publisher = new FakeEventBusPublisher { DefaultSucceeds = false };
    var relay = CreateRelay(options);

    var expected = new[] { 2, 4, 8, 16, 20, 20 };
    foreach (var expectedSeconds in expected)
    {
      // Advance past the gate each iteration so the row is due again.
      await relay.ProcessBatchAsync(_db, publisher, CancellationToken.None);
      var stored = await _db.OutboxMessages.AsNoTracking().SingleAsync(m => m.Id == row.Id);
      stored.NextAttemptAt.Should().Be(_clock.GetUtcNow().AddSeconds(expectedSeconds));
      _clock.Advance(TimeSpan.FromSeconds(expectedSeconds + 1));
    }
  }

  [Fact]
  public async Task Given_FutureNextAttempt_When_ProcessBatch_Then_RowIsSkipped()
  {
    var row = AddRow();
    row.NextAttemptAt = _clock.GetUtcNow().AddMinutes(5);
    _db.OutboxMessages.Update(row);
    await _db.SaveChangesAsync();

    var publisher = new FakeEventBusPublisher { DefaultSucceeds = true };
    var relay = CreateRelay(DefaultOptions());

    await relay.ProcessBatchAsync(_db, publisher, CancellationToken.None);

    publisher.PublishCount.Should().Be(0);
    var stored = await _db.OutboxMessages.AsNoTracking().SingleAsync(m => m.Id == row.Id);
    stored.ProcessedAt.Should().BeNull();
  }

  [Fact]
  public async Task Given_RowAtMaxAttempts_When_PublishFailsAgain_Then_RowIsDeadLettered()
  {
    var options = DefaultOptions();
    options.MaxAttempts = 3;
    var row = AddRow();
    var publisher = new FakeEventBusPublisher { DefaultSucceeds = false };
    var relay = CreateRelay(options);

    // Attempt 1 and 2: retried with backoff, not processed.
    await relay.ProcessBatchAsync(_db, publisher, CancellationToken.None);
    _clock.Advance(TimeSpan.FromMinutes(10));
    await relay.ProcessBatchAsync(_db, publisher, CancellationToken.None);

    var afterTwo = await _db.OutboxMessages.AsNoTracking().SingleAsync(m => m.Id == row.Id);
    afterTwo.Attempts.Should().Be(2);
    afterTwo.ProcessedAt.Should().BeNull();

    // Attempt 3 reaches MaxAttempts: dead-lettered (ProcessedAt set, not retried again).
    _clock.Advance(TimeSpan.FromMinutes(10));
    await relay.ProcessBatchAsync(_db, publisher, CancellationToken.None);

    var deadLettered = await _db.OutboxMessages.AsNoTracking().SingleAsync(m => m.Id == row.Id);
    deadLettered.Attempts.Should().Be(3);
    deadLettered.ProcessedAt.Should().Be(_clock.GetUtcNow());
    deadLettered.LastError.Should().Be("publish failed");

    // Subsequent ticks must not touch the dead-lettered row.
    var callsBefore = publisher.PublishCount;
    await relay.ProcessBatchAsync(_db, publisher, CancellationToken.None);
    publisher.PublishCount.Should().Be(callsBefore);
  }

  [Fact]
  public async Task Given_OneFailingRowAmongMany_When_ProcessBatch_Then_OthersStillProcessed()
  {
    var earlier = _clock.GetUtcNow().AddMinutes(-2);
    var bad = AddRow(occurredAt: earlier);
    var good1 = AddRow(occurredAt: earlier.AddMinutes(1));
    var good2 = AddRow(occurredAt: earlier.AddMinutes(1).AddSeconds(30));

    // Ordered by OccurredAt: bad (fail), good1 (ok), good2 (ok).
    var publisher = new FakeEventBusPublisher([false, true, true]);
    var relay = CreateRelay(DefaultOptions());

    await relay.ProcessBatchAsync(_db, publisher, CancellationToken.None);

    (await _db.OutboxMessages.AsNoTracking().SingleAsync(m => m.Id == bad.Id)).ProcessedAt.Should().BeNull();
    (await _db.OutboxMessages.AsNoTracking().SingleAsync(m => m.Id == good1.Id)).ProcessedAt.Should().NotBeNull();
    (await _db.OutboxMessages.AsNoTracking().SingleAsync(m => m.Id == good2.Id)).ProcessedAt.Should().NotBeNull();
  }

  [Fact]
  public async Task Given_BatchSizeLimit_When_ProcessBatch_Then_OnlyBatchSizeRowsProcessed()
  {
    for (var i = 0; i < 5; i++)
    {
      AddRow(occurredAt: _clock.GetUtcNow().AddSeconds(i));
    }

    var options = DefaultOptions();
    options.BatchSize = 3;
    var publisher = new FakeEventBusPublisher { DefaultSucceeds = true };
    var relay = CreateRelay(options);

    var processed = await relay.ProcessBatchAsync(_db, publisher, CancellationToken.None);

    processed.Should().Be(3);
    (await _db.OutboxMessages.AsNoTracking().CountAsync(m => m.ProcessedAt != null)).Should().Be(3);
  }
}
