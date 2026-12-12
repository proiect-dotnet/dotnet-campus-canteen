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
/// Unit tests for the outbox retention sweep (<c>SweepAsync</c>, internally visible), driven
/// over a real in-memory SQLite <see cref="CampusCanteenDbContext"/> with a fake clock. The
/// sweep deletes only processed rows older than <c>now - RetentionHours</c>; unprocessed rows
/// and recently processed rows are kept. Exercising it through a real context confirms the
/// translatable <c>ProcessedAt != null</c> filter runs in SQL and the DateTimeOffset cutoff
/// comparison runs client-side (it would otherwise throw on SQLite).
/// </summary>
public sealed class OutboxRetentionBackgroundServiceTests : IDisposable
{
  private readonly SqliteConnection _connection;
  private readonly CampusCanteenDbContext _db;
  private readonly FakeTimeProvider _clock;

  public OutboxRetentionBackgroundServiceTests()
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

  private OutboxRetentionBackgroundService CreateSweep(OutboxOptions options)
  {
    // SweepAsync takes the context directly, so an empty provider satisfies the
    // IServiceScopeFactory constructor dependency without being used.
    var scopeFactory = new ServiceCollection().BuildServiceProvider().GetRequiredService<IServiceScopeFactory>();
    return new OutboxRetentionBackgroundService(
      scopeFactory,
      _clock,
      Options.Create(options),
      NullLogger<OutboxRetentionBackgroundService>.Instance);
  }

  private OutboxMessage AddRow(DateTimeOffset? processedAt)
  {
    var row = new OutboxMessage
    {
      Id = Guid.NewGuid(),
      Type = "OrderStatusChanged",
      Payload = "{\"orderId\":\"x\"}",
      OccurredAt = _clock.GetUtcNow(),
      ProcessedAt = processedAt,
    };
    _db.OutboxMessages.Add(row);
    _db.SaveChanges();
    return row;
  }

  private static OutboxOptions DefaultOptions() => new()
  {
    RetentionEnabled = true,
    RetentionHours = 72,
    RetentionBatchSize = 500,
  };

  [Fact]
  public async Task Given_OldProcessedRow_When_Swept_Then_RowIsDeleted()
  {
    var row = AddRow(processedAt: _clock.GetUtcNow().AddHours(-73));
    var sweep = CreateSweep(DefaultOptions());

    var pruned = await sweep.SweepAsync(_db, CancellationToken.None);

    pruned.Should().Be(1);
    (await _db.OutboxMessages.AsNoTracking().AnyAsync(m => m.Id == row.Id)).Should().BeFalse();
  }

  [Fact]
  public async Task Given_RecentlyProcessedRow_When_Swept_Then_RowIsKept()
  {
    var row = AddRow(processedAt: _clock.GetUtcNow().AddHours(-1));
    var sweep = CreateSweep(DefaultOptions());

    var pruned = await sweep.SweepAsync(_db, CancellationToken.None);

    pruned.Should().Be(0);
    (await _db.OutboxMessages.AsNoTracking().AnyAsync(m => m.Id == row.Id)).Should().BeTrue();
  }

  [Fact]
  public async Task Given_UnprocessedRow_When_Swept_Then_RowIsKept()
  {
    // Even an ancient unprocessed row (OccurredAt long past, ProcessedAt null) must survive.
    var row = AddRow(processedAt: null);
    var sweep = CreateSweep(DefaultOptions());

    var pruned = await sweep.SweepAsync(_db, CancellationToken.None);

    pruned.Should().Be(0);
    (await _db.OutboxMessages.AsNoTracking().AnyAsync(m => m.Id == row.Id)).Should().BeTrue();
  }

  [Fact]
  public async Task Given_RowExactlyAtCutoff_When_Swept_Then_RowIsKept()
  {
    // Cutoff is strict (<): a row processed exactly RetentionHours ago is not yet expired.
    var row = AddRow(processedAt: _clock.GetUtcNow().AddHours(-72));
    var sweep = CreateSweep(DefaultOptions());

    var pruned = await sweep.SweepAsync(_db, CancellationToken.None);

    pruned.Should().Be(0);
    (await _db.OutboxMessages.AsNoTracking().AnyAsync(m => m.Id == row.Id)).Should().BeTrue();
  }

  [Fact]
  public async Task Given_MixedRows_When_Swept_Then_OnlyOldProcessedRowsDeleted()
  {
    var oldProcessed1 = AddRow(processedAt: _clock.GetUtcNow().AddHours(-100));
    var oldProcessed2 = AddRow(processedAt: _clock.GetUtcNow().AddHours(-80));
    var recentProcessed = AddRow(processedAt: _clock.GetUtcNow().AddHours(-10));
    var unprocessed = AddRow(processedAt: null);
    var sweep = CreateSweep(DefaultOptions());

    var pruned = await sweep.SweepAsync(_db, CancellationToken.None);

    pruned.Should().Be(2);
    var survivors = await _db.OutboxMessages.AsNoTracking().Select(m => m.Id).ToListAsync();
    survivors.Should().BeEquivalentTo(new[] { recentProcessed.Id, unprocessed.Id });
    survivors.Should().NotContain(oldProcessed1.Id);
    survivors.Should().NotContain(oldProcessed2.Id);
  }

  [Fact]
  public async Task Given_MoreExpiredRowsThanBatch_When_Swept_Then_DeletesAtMostOneBatchPerPass()
  {
    for (var i = 0; i < 5; i++)
    {
      AddRow(processedAt: _clock.GetUtcNow().AddHours(-100));
    }

    var options = DefaultOptions();
    options.RetentionBatchSize = 2;
    var sweep = CreateSweep(options);

    var firstPass = await sweep.SweepAsync(_db, CancellationToken.None);
    firstPass.Should().Be(2);
    (await _db.OutboxMessages.AsNoTracking().CountAsync()).Should().Be(3);

    // Subsequent passes drain the rest.
    await sweep.SweepAsync(_db, CancellationToken.None);
    var remaining = await sweep.SweepAsync(_db, CancellationToken.None);
    remaining.Should().Be(1);
    (await _db.OutboxMessages.AsNoTracking().CountAsync()).Should().Be(0);
  }

  [Fact]
  public async Task Given_NoRows_When_Swept_Then_ReturnsZero()
  {
    var sweep = CreateSweep(DefaultOptions());

    var pruned = await sweep.SweepAsync(_db, CancellationToken.None);

    pruned.Should().Be(0);
  }
}
