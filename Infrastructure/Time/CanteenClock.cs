using dotnet_campus_canteen.Domain.Common;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace dotnet_campus_canteen.Infrastructure.Time;

/// <summary>
/// Converts the UTC instant from <see cref="TimeProvider"/> into the canteen's
/// configured local time zone. See <see cref="ICanteenClock"/> for why this
/// exists. The resolved <see cref="TimeZoneInfo"/> is cached once; an unknown or
/// invalid zone id falls back to UTC with a warning rather than crashing startup.
/// </summary>
public sealed class CanteenClock : ICanteenClock
{
  private readonly TimeProvider _timeProvider;
  private readonly TimeZoneInfo _timeZone;

  public CanteenClock(TimeProvider timeProvider, IOptions<CanteenClockOptions> options, ILogger<CanteenClock> logger)
  {
    _timeProvider = timeProvider;
    var id = options.Value.TimeZone;

    try
    {
      _timeZone = TimeZoneInfo.FindSystemTimeZoneById(id);
    }
    catch (Exception ex) when (ex is TimeZoneNotFoundException or InvalidTimeZoneException)
    {
      logger.LogWarning(ex,
        "Canteen time zone '{TimeZone}' could not be resolved; falling back to UTC. " +
        "Order cutoff and 'today' will use UTC until this is fixed.", id);
      _timeZone = TimeZoneInfo.Utc;
    }
  }

  public DateTimeOffset Now() =>
    TimeZoneInfo.ConvertTime(_timeProvider.GetUtcNow(), _timeZone);

  public DateOnly Today() => DateOnly.FromDateTime(Now().DateTime);

  public DateTimeOffset ToLocal(DateTimeOffset instant) =>
    TimeZoneInfo.ConvertTime(instant, _timeZone);

  /// <summary>
  /// A clock over the given <see cref="TimeProvider"/> using the DEFAULT canteen
  /// time zone. Lets a handler with an optional <see cref="ICanteenClock"/> fall
  /// back to a sensible clock when DI did not supply one (e.g. older unit tests
  /// that construct the handler directly), instead of silently using UTC.
  /// </summary>
  public static ICanteenClock Default(TimeProvider timeProvider) =>
    new CanteenClock(
      timeProvider,
      Options.Create(new CanteenClockOptions()),
      Microsoft.Extensions.Logging.Abstractions.NullLogger<CanteenClock>.Instance);
}
