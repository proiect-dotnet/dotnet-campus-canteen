using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace dotnet_campus_canteen.Infrastructure.Messaging;

/// <summary>
/// Periodically deletes processed outbox rows older than <see cref="OutboxOptions.RetentionHours"/>,
/// keeping the durable queue from growing without bound. A row is eligible only when it is
/// processed (<c>ProcessedAt != null</c>, i.e. successfully published or dead-lettered) and
/// its <c>ProcessedAt</c> is before the cutoff (<c>now - RetentionHours</c>). Unprocessed
/// rows and recently processed rows are always kept.
/// Modeled on <c>OutboxRelayBackgroundService</c>/<c>AlmostReadyBackgroundService</c>: scoped
/// resolution per tick, a <see cref="PeriodicTimer"/> driven by the injected
/// <see cref="TimeProvider"/>, and a per-tick try/catch. Disabled when
/// <c>Outbox:RetentionEnabled</c> is false (Testing).
/// </summary>
public sealed class OutboxRetentionBackgroundService : BackgroundService
{
  private readonly IServiceScopeFactory _scopeFactory;
  private readonly TimeProvider _timeProvider;
  private readonly OutboxOptions _options;
  private readonly ILogger<OutboxRetentionBackgroundService> _logger;

  public OutboxRetentionBackgroundService(
    IServiceScopeFactory scopeFactory,
    TimeProvider timeProvider,
    IOptions<OutboxOptions> options,
    ILogger<OutboxRetentionBackgroundService> logger)
  {
    _scopeFactory = scopeFactory;
    _timeProvider = timeProvider;
    _options = options.Value;
    _logger = logger;
  }

  protected override async Task ExecuteAsync(CancellationToken stoppingToken)
  {
    if (!_options.RetentionEnabled)
    {
      _logger.LogInformation("Outbox retention sweep is disabled");
      return;
    }

    var interval = TimeSpan.FromMinutes(Math.Max(1, _options.RetentionSweepIntervalMinutes));
    _logger.LogInformation(
      "Outbox retention sweep runs every {Interval}, pruning processed rows older than {RetentionHours}h",
      interval, _options.RetentionHours);
    using var timer = new PeriodicTimer(interval, _timeProvider);

    try
    {
      while (await timer.WaitForNextTickAsync(stoppingToken))
      {
        try
        {
          using var scope = _scopeFactory.CreateScope();
          var dbContext = scope.ServiceProvider.GetRequiredService<CampusCanteenDbContext>();
          var pruned = await SweepAsync(dbContext, stoppingToken);
          if (pruned > 0)
          {
            _logger.LogInformation("Outbox retention sweep pruned {Count} processed rows", pruned);
          }
        }
        catch (Exception ex)
        {
          _logger.LogError(ex, "Outbox retention sweep failed: {Message}", ex.Message);
        }
      }
    }
    catch (OperationCanceledException)
    {
      // Application is shutting down.
    }
  }

  /// <summary>
  /// Deletes processed outbox rows whose <c>ProcessedAt</c> is before <c>now - RetentionHours</c>.
  /// Extracted and internally visible so unit tests drive it directly with a fake clock over an
  /// in-memory SQLite context. Returns the number of rows deleted.
  ///
  /// SQLite's EF provider cannot translate <see cref="DateTimeOffset"/> comparisons
  /// (<c>&lt;</c>/<c>&gt;=</c>) or ORDER BY to SQL, so — like the relay — the cutoff comparison
  /// is done client-side: the SQL side filters only the translatable predicate
  /// (<c>ProcessedAt != null</c>) and caps the read to a batch, then the <c>ProcessedAt &lt; cutoff</c>
  /// test runs in memory. The delete is batched (<see cref="OutboxOptions.RetentionBatchSize"/>)
  /// so a large backlog is drained over several ticks rather than loaded all at once.
  /// </summary>
  internal async Task<int> SweepAsync(CampusCanteenDbContext dbContext, CancellationToken cancellationToken)
  {
    var cutoff = _timeProvider.GetUtcNow().AddHours(-Math.Max(0, _options.RetentionHours));
    var batchSize = Math.Max(1, _options.RetentionBatchSize);

    // Load a capped batch of processed candidates (the only translatable filter), then apply
    // the DateTimeOffset cutoff in memory. ProcessedAt != null rows are the processed backlog
    // (published or dead-lettered); unprocessed rows (ProcessedAt == null) are never loaded.
    var candidates = await dbContext.OutboxMessages
      .Where(m => m.ProcessedAt != null)
      .Take(batchSize)
      .ToListAsync(cancellationToken);

    var expired = candidates
      .Where(m => m.ProcessedAt < cutoff)
      .ToList();

    if (expired.Count == 0)
    {
      return 0;
    }

    dbContext.OutboxMessages.RemoveRange(expired);
    await dbContext.SaveChangesAsync(cancellationToken);

    OutboxMetrics.Pruned.Add(expired.Count);
    return expired.Count;
  }
}
