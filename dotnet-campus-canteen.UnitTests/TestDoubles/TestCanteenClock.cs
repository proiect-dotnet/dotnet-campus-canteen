using dotnet_campus_canteen.Domain.Common;

namespace dotnet_campus_canteen.Tests.TestDoubles;

/// <summary>
/// A deterministic <see cref="ICanteenClock"/> for unit tests: "now" and "today"
/// are whatever the test pins, independent of the machine clock or time zone.
/// </summary>
public sealed class TestCanteenClock : ICanteenClock
{
  private readonly DateTimeOffset _now;

  public TestCanteenClock(DateTimeOffset now) => _now = now;

  /// <summary>
  /// Builds a real <see cref="dotnet_campus_canteen.Infrastructure.Time.CanteenClock"/> over the
  /// given <paramref name="timeProvider"/> using <paramref name="timeZone"/> (default UTC).
  /// Lets existing tests that pin a UTC instant keep their expected dates by using the UTC zone,
  /// while a test that wants real zone conversion passes an IANA id like "Europe/Bucharest".
  /// </summary>
  public static ICanteenClock Over(TimeProvider timeProvider, string timeZone = "UTC") =>
    new dotnet_campus_canteen.Infrastructure.Time.CanteenClock(
      timeProvider,
      Microsoft.Extensions.Options.Options.Create(
        new dotnet_campus_canteen.Infrastructure.Time.CanteenClockOptions { TimeZone = timeZone }),
      Microsoft.Extensions.Logging.Abstractions.NullLogger<
        dotnet_campus_canteen.Infrastructure.Time.CanteenClock>.Instance);

  /// <summary>Pins the clock to midnight of <paramref name="today"/> (UTC offset).</summary>
  public TestCanteenClock(DateOnly today)
    : this(new DateTimeOffset(today.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero)) { }

  public DateTimeOffset Now() => _now;

  public DateOnly Today() => DateOnly.FromDateTime(_now.DateTime);

  // The test double treats instants as already in the pinned zone (offset-preserving),
  // which keeps day-grouping tests deterministic without a real TimeZoneInfo.
  public DateTimeOffset ToLocal(DateTimeOffset instant) => instant;
}
