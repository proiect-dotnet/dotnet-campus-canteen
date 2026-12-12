using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace dotnet_campus_canteen.Infrastructure.Messaging;

/// <summary>
/// Polls the outbox for unprocessed, due rows and publishes each through
/// <see cref="IEventBusPublisher"/>, giving at-least-once delivery that survives crashes:
/// a row stays unprocessed until a publish is confirmed. On a publish failure the row is
/// retried with capped exponential backoff; after <see cref="OutboxOptions.MaxAttempts"/>
/// it is dead-lettered (marked processed so it is not retried forever) and logged at Error.
/// Modeled on <c>AlmostReadyBackgroundService</c>: scoped resolution per tick, a
/// <see cref="PeriodicTimer"/> driven by the injected <see cref="TimeProvider"/>, and a
/// per-tick try/catch. Disabled when <c>Outbox:RelayEnabled</c> is false (Testing).
/// </summary>
public sealed class OutboxRelayBackgroundService : BackgroundService
{
  private readonly IServiceScopeFactory _scopeFactory;
  private readonly TimeProvider _timeProvider;
  private readonly OutboxOptions _options;
  private readonly RabbitMqOptions _rabbitOptions;
  private readonly ILogger<OutboxRelayBackgroundService> _logger;

  public OutboxRelayBackgroundService(
    IServiceScopeFactory scopeFactory,
    TimeProvider timeProvider,
    IOptions<OutboxOptions> options,
    IOptions<RabbitMqOptions> rabbitOptions,
    ILogger<OutboxRelayBackgroundService> logger)
  {
    _scopeFactory = scopeFactory;
    _timeProvider = timeProvider;
    _options = options.Value;
    _rabbitOptions = rabbitOptions.Value;
    _logger = logger;
  }

  protected override async Task ExecuteAsync(CancellationToken stoppingToken)
  {
    if (!_options.RelayEnabled || !_rabbitOptions.Enabled)
    {
      _logger.LogInformation("Outbox relay is disabled (RelayEnabled={RelayEnabled}, RabbitMq:Enabled={BrokerEnabled})",
        _options.RelayEnabled, _rabbitOptions.Enabled);
      return;
    }

    var interval = TimeSpan.FromSeconds(Math.Max(1, _options.PollIntervalSeconds));
    _logger.LogInformation("Outbox relay polls every {Interval}", interval);
    using var timer = new PeriodicTimer(interval, _timeProvider);

    try
    {
      while (await timer.WaitForNextTickAsync(stoppingToken))
      {
        try
        {
          using var scope = _scopeFactory.CreateScope();
          var dbContext = scope.ServiceProvider.GetRequiredService<CampusCanteenDbContext>();
          var publisher = scope.ServiceProvider.GetRequiredService<IEventBusPublisher>();
          await ProcessBatchAsync(dbContext, publisher, stoppingToken);
        }
        catch (Exception ex)
        {
          _logger.LogError(ex, "Outbox relay tick failed: {Message}", ex.Message);
        }
      }
    }
    catch (OperationCanceledException)
    {
      // Application is shutting down.
    }
  }

  /// <summary>
  /// Processes one batch of due outbox rows. Extracted and internally visible so unit tests
  /// drive it directly with a fake publisher and fake clock over an in-memory SQLite
  /// context. Each row is published in its own try/catch so one bad row does not abort the
  /// batch; all state changes are saved once at the end.
  /// </summary>
  internal async Task<int> ProcessBatchAsync(
    CampusCanteenDbContext dbContext,
    IEventBusPublisher publisher,
    CancellationToken cancellationToken)
  {
    var now = _timeProvider.GetUtcNow();
    var publishedCount = 0;

    // SQLite's EF provider cannot ORDER BY or compare DateTimeOffset in SQL, so both the
    // oldest-first ordering and the NextAttemptAt backoff gate are applied in memory. The
    // SQL side filters the translatable predicate (ProcessedAt == null) and caps the read;
    // the unprocessed backlog is naturally small because each tick drains it. We read a few
    // extra rows (cap > BatchSize) so that gating out not-yet-due rows client-side still
    // leaves a full batch of due rows to process.
    var readCap = Math.Max(1, _options.BatchSize) * 4;
    var candidates = await dbContext.OutboxMessages
      .Where(m => m.ProcessedAt == null)
      .Take(readCap)
      .ToListAsync(cancellationToken);

    var due = candidates
      .Where(m => m.NextAttemptAt == null || m.NextAttemptAt <= now)
      .OrderBy(m => m.OccurredAt)
      .Take(Math.Max(1, _options.BatchSize))
      .ToList();

    foreach (var row in due)
    {
      try
      {
        await publisher.PublishAsync(row.Type, row.Payload, cancellationToken);
        row.ProcessedAt = now;
        row.LastError = null;
        row.NextAttemptAt = null;
        publishedCount++;
      }
      catch (Exception ex)
      {
        HandleFailure(row, ex, now);
      }
    }

    if (due.Count > 0)
    {
      await dbContext.SaveChangesAsync(cancellationToken);
    }

    if (publishedCount > 0)
    {
      OutboxMetrics.Published.Add(publishedCount);
      // One summary line per tick at Information; per-row failures/dead-letters already log
      // at Warning/Error, so the hot path is not spammed with per-row success logs.
      _logger.LogInformation("Outbox relay published {Count} rows this tick", publishedCount);
    }

    return due.Count;
  }

  private void HandleFailure(OutboxMessage row, Exception ex, DateTimeOffset now)
  {
    row.Attempts++;
    row.LastError = ex.Message;

    if (row.Attempts >= _options.MaxAttempts)
    {
      // Dead-letter: stop retrying. The row is marked processed so the due query skips it,
      // and LastError preserves why it failed for diagnostics.
      row.ProcessedAt = now;
      row.NextAttemptAt = null;
      OutboxMetrics.DeadLettered.Add(1);
      _logger.LogError(
        ex,
        "Outbox row {Id} ({Type}) dead-lettered after {Attempts} attempts: {Message}",
        row.Id, row.Type, row.Attempts, ex.Message);
      return;
    }

    row.NextAttemptAt = now.Add(ComputeBackoff(row.Attempts));
    _logger.LogWarning(
      "Outbox row {Id} ({Type}) publish failed (attempt {Attempts}), retrying after {NextAttemptAt}: {Message}",
      row.Id, row.Type, row.Attempts, row.NextAttemptAt, ex.Message);
  }

  /// <summary>
  /// Capped exponential backoff: min(Base * 2^(Attempts-1), Max). Attempts is the post-
  /// increment count, so the first failure (Attempts == 1) waits Base seconds.
  /// </summary>
  private TimeSpan ComputeBackoff(int attempts)
  {
    var baseSeconds = Math.Max(1, _options.BaseBackoffSeconds);
    var maxSeconds = Math.Max(baseSeconds, _options.MaxBackoffSeconds);

    // Compute in double to avoid overflow when the shift would exceed int range, then cap.
    var raw = baseSeconds * Math.Pow(2, attempts - 1);
    var seconds = raw >= maxSeconds ? maxSeconds : (int)raw;
    return TimeSpan.FromSeconds(seconds);
  }
}
