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
/// Property-based invariant for the retention sweep over a random set of rows with random
/// ages / processed state. Exercised through a real <see cref="CampusCanteenDbContext"/> over
/// in-memory SQLite so the client-side DateTimeOffset cutoff really runs against the provider.
///
/// Invariant after one sweep (with a batch large enough to cover every row):
///   - every surviving row is unprocessed OR newer than the cutoff;
///   - every deleted row was processed AND older than the cutoff.
/// </summary>
public class OutboxRetentionPropertyTests
{
  private const int RetentionHours = 72;

  [Property(MaxTest = 60)]
  public bool Sweep_deletes_exactly_the_expired_processed_rows(int[] rawAges)
  {
    var start = new DateTimeOffset(2026, 12, 9, 12, 0, 0, TimeSpan.Zero);
    var clock = new FakeTimeProvider(start);
    var cutoff = start.AddHours(-RetentionHours);

    using var connection = new SqliteConnection("DataSource=:memory:");
    connection.Open();
    var dbOptions = new DbContextOptionsBuilder<CampusCanteenDbContext>()
      .UseSqlite(connection)
      .Options;
    using var db = new CampusCanteenDbContext(dbOptions);
    db.Database.EnsureCreated();

    // Build rows from the random ages. Even indices are processed (ProcessedAt = now - ageHours),
    // odd indices are unprocessed (ProcessedAt null). The age magnitude spans both sides of the
    // 72h cutoff so both branches of the invariant are exercised.
    var ages = (rawAges is { Length: > 0 } ? rawAges : [0]).Take(40).ToArray();
    var expectedDeleted = new HashSet<Guid>();

    for (var i = 0; i < ages.Length; i++)
    {
      var ageHours = Math.Abs(ages[i]) % 200; // 0..199 hours old
      var processed = i % 2 == 0;
      var processedAt = processed ? start.AddHours(-ageHours) : (DateTimeOffset?)null;

      var id = Guid.NewGuid();
      db.OutboxMessages.Add(new OutboxMessage
      {
        Id = id,
        Type = "OrderStatusChanged",
        Payload = "{}",
        OccurredAt = start.AddHours(-ageHours),
        ProcessedAt = processedAt,
      });

      if (processed && processedAt < cutoff)
      {
        expectedDeleted.Add(id);
      }
    }
    db.SaveChanges();

    var options = new OutboxOptions
    {
      RetentionEnabled = true,
      RetentionHours = RetentionHours,
      RetentionBatchSize = 1000, // large enough to cover every row in one pass
    };
    var sweep = CreateSweep(clock, options);

    sweep.SweepAsync(db, CancellationToken.None).GetAwaiter().GetResult();

    var survivors = db.OutboxMessages.AsNoTracking().ToList();

    // Every surviving row is unprocessed OR newer than (>=) the cutoff.
    var survivorsValid = survivors.All(m => m.ProcessedAt is null || m.ProcessedAt >= cutoff);

    // Every row that should have been deleted is gone, and nothing else was deleted.
    var survivorIds = survivors.Select(m => m.Id).ToHashSet();
    var deletedCorrectly = expectedDeleted.All(id => !survivorIds.Contains(id));
    var noneDeletedUnexpectedly = survivors.All(m => !expectedDeleted.Contains(m.Id));

    return survivorsValid && deletedCorrectly && noneDeletedUnexpectedly;
  }

  private static OutboxRetentionBackgroundService CreateSweep(TimeProvider clock, OutboxOptions options)
  {
    var scopeFactory = new ServiceCollection().BuildServiceProvider().GetRequiredService<IServiceScopeFactory>();
    return new OutboxRetentionBackgroundService(
      scopeFactory,
      clock,
      Options.Create(options),
      NullLogger<OutboxRetentionBackgroundService>.Instance);
  }
}
