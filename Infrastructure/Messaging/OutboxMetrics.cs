using System.Diagnostics.Metrics;

namespace dotnet_campus_canteen.Infrastructure.Messaging;

/// <summary>
/// Minimal metrics for the outbox pipeline, exposed through a single
/// <see cref="System.Diagnostics.Metrics.Meter"/> named <c>CampusCanteen.Outbox</c>.
/// Counters are cheap and allocation-free on the hot path; any OpenTelemetry/metrics
/// exporter that subscribes to the meter picks them up, and they add nothing when nobody
/// listens. Kept deliberately small: published/dead-lettered on the relay, consumed/nacked
/// on the consumer, pruned on the retention sweep. Per-tick summary totals go to structured
/// logs; these counters are the aggregate view over time.
/// </summary>
public static class OutboxMetrics
{
  public const string MeterName = "CampusCanteen.Outbox";

  private static readonly Meter Meter = new(MeterName);

  /// <summary>Outbox rows successfully published to the broker.</summary>
  public static readonly Counter<long> Published =
    Meter.CreateCounter<long>("campus_canteen.outbox.published", unit: "{row}", description: "Outbox rows published to the broker.");

  /// <summary>Outbox rows dead-lettered after exhausting retries.</summary>
  public static readonly Counter<long> DeadLettered =
    Meter.CreateCounter<long>("campus_canteen.outbox.dead_lettered", unit: "{row}", description: "Outbox rows dead-lettered after MaxAttempts.");

  /// <summary>Broker deliveries consumed and pushed over SignalR.</summary>
  public static readonly Counter<long> Consumed =
    Meter.CreateCounter<long>("campus_canteen.outbox.consumed", unit: "{delivery}", description: "Broker deliveries consumed and pushed over SignalR.");

  /// <summary>Broker deliveries nacked (not requeued) after a handling failure.</summary>
  public static readonly Counter<long> Nacked =
    Meter.CreateCounter<long>("campus_canteen.outbox.nacked", unit: "{delivery}", description: "Broker deliveries nacked without requeue.");

  /// <summary>Processed outbox rows deleted by the retention sweep.</summary>
  public static readonly Counter<long> Pruned =
    Meter.CreateCounter<long>("campus_canteen.outbox.pruned", unit: "{row}", description: "Processed outbox rows pruned by the retention sweep.");
}
