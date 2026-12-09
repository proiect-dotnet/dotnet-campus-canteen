namespace dotnet_campus_canteen.Infrastructure.Messaging;

/// <summary>
/// Binds the <c>Outbox</c> configuration section. Controls the relay (reads outbox rows
/// and publishes to the broker) and the consumer (reads from the broker and pushes over
/// SignalR). Both background services self-disable via these flags, so they are registered
/// unconditionally and simply no-op when turned off (e.g. in the Testing environment).
/// </summary>
public class OutboxOptions
{
  public const string SectionName = "Outbox";

  /// <summary>When true, the outbox relay publishes due rows to the broker.</summary>
  public bool RelayEnabled { get; set; } = true;

  /// <summary>When true, the consumer reads from the broker and pushes over SignalR.</summary>
  public bool ConsumerEnabled { get; set; } = true;

  /// <summary>How often the relay polls the outbox for due rows.</summary>
  public int PollIntervalSeconds { get; set; } = 5;

  /// <summary>Maximum number of rows the relay processes per tick.</summary>
  public int BatchSize { get; set; } = 50;

  /// <summary>After this many failed attempts a row is dead-lettered (marked processed, no more retries).</summary>
  public int MaxAttempts { get; set; } = 8;

  /// <summary>Base of the capped exponential backoff: wait = min(Base * 2^(Attempts-1), Max).</summary>
  public int BaseBackoffSeconds { get; set; } = 2;

  /// <summary>Upper bound on the backoff wait between retries.</summary>
  public int MaxBackoffSeconds { get; set; } = 300;

  /// <summary>How long processed rows are retained before the retention sweep deletes them.</summary>
  public int RetentionHours { get; set; } = 72;

  /// <summary>When true, the retention sweep deletes processed rows older than <see cref="RetentionHours"/>.</summary>
  public bool RetentionEnabled { get; set; } = true;

  /// <summary>How often the retention sweep runs.</summary>
  public int RetentionSweepIntervalMinutes { get; set; } = 60;

  /// <summary>Maximum number of rows the retention sweep deletes per batch (bounds the load per pass).</summary>
  public int RetentionBatchSize { get; set; } = 500;
}
