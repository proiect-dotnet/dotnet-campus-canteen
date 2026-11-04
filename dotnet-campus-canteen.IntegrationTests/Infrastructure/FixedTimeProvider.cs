namespace dotnet_campus_canteen.Tests.Infrastructure;

/// <summary>
/// A minimal TimeProvider that always returns a fixed time-of-day today.
/// Used in integration tests to avoid depending on when the CI pipeline runs
/// (order cutoff is 10:00, so tests must run with a clock showing before 10:00).
/// </summary>
internal sealed class FixedTimeProvider : TimeProvider
{
    private readonly TimeSpan _localTimeOfDay;
    private readonly TimeZoneInfo _localZone;

    public FixedTimeProvider(TimeSpan localTimeOfDay)
    {
        _localTimeOfDay = localTimeOfDay;
        _localZone = TimeZoneInfo.Local;
    }

    public override DateTimeOffset GetUtcNow()
    {
        var localOffset = _localZone.GetUtcOffset(DateTime.UtcNow);
        var today = DateTime.UtcNow.Date + localOffset; // today in local calendar
        var localNow = new DateTimeOffset(today.Year, today.Month, today.Day,
            _localTimeOfDay.Hours, _localTimeOfDay.Minutes, _localTimeOfDay.Seconds,
            localOffset);
        return localNow.ToUniversalTime();
    }

    public override TimeZoneInfo LocalTimeZone => _localZone;
}
