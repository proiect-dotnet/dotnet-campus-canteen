namespace dotnet_campus_canteen.Domain.Common;

/// <summary>
/// The canteen's wall clock. Every business rule that depends on "now" or "today"
/// as the institution experiences it (order cutoff, the current day's menu, the
/// daily report's date, ready-time hour-of-day) reads it through this port, so the
/// answer is the canteen's local time regardless of the server's own time zone.
///
/// This exists because the server runs on UTC in production: reading
/// <c>TimeProvider.GetLocalNow()</c> directly would give UTC, shifting a "10:00"
/// cutoff to 12:00/13:00 Romanian time. The implementation converts
/// <c>TimeProvider.GetUtcNow()</c> into the configured canteen time zone.
///
/// Stored timestamps (outbox, payments, feedback, audit) stay in UTC and keep
/// using <c>TimeProvider.GetUtcNow()</c> directly — they are instants, not
/// wall-clock concepts, so they must not go through this clock.
/// </summary>
public interface ICanteenClock
{
  /// <summary>The current instant expressed in the canteen's local time zone.</summary>
  DateTimeOffset Now();

  /// <summary>Today's date in the canteen's local time zone.</summary>
  DateOnly Today();

  /// <summary>
  /// Converts any instant into the canteen's local time zone. Use it to decide
  /// which canteen day a stored UTC timestamp (e.g. an offer's claim time) falls on.
  /// </summary>
  DateTimeOffset ToLocal(DateTimeOffset instant);
}
