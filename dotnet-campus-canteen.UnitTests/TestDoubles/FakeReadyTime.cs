using dotnet_campus_canteen.Domain.ReadyTimes;

namespace dotnet_campus_canteen.Tests.TestDoubles;

/// <summary>Hand-written fake clock: time only moves when a test calls <see cref="Advance"/>.</summary>
public sealed class FakeTimeProvider : TimeProvider
{
    public FakeTimeProvider(DateTimeOffset utcNow)
    {
        UtcNow = utcNow;
    }

    public DateTimeOffset UtcNow { get; private set; }

    public override DateTimeOffset GetUtcNow() => UtcNow;

    /// <summary>
    /// LocalTimeZone is UTC so <see cref="GetLocalNow"/> returns the same value as <see cref="GetUtcNow"/>.
    /// Set UtcNow to the desired local hour directly.
    /// </summary>
    public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;

    public void Advance(TimeSpan by) => UtcNow = UtcNow.Add(by);

    // ---- Convenience factories for the 10:00 cutoff rule tests ----

    /// <summary>Creates a fake clock set to 09:00 UTC today (before the 10:00 order cutoff).</summary>
    public static FakeTimeProvider BeforeCutoff()
    {
        var today = DateTimeOffset.UtcNow.Date;
        return new FakeTimeProvider(new DateTimeOffset(today.Year, today.Month, today.Day, 9, 0, 0, TimeSpan.Zero));
    }

    /// <summary>Creates a fake clock set to 10:01 UTC today (after the 10:00 order cutoff).</summary>
    public static FakeTimeProvider AfterCutoff()
    {
        var today = DateTimeOffset.UtcNow.Date;
        return new FakeTimeProvider(new DateTimeOffset(today.Year, today.Month, today.Day, 10, 1, 0, TimeSpan.Zero));
    }

    /// <summary>Creates a fake clock set to 11:00 UTC today (after the 10:00 cutoff — pickup is allowed).</summary>
    public static FakeTimeProvider AfterCutoffForPickup()
    {
        var today = DateTimeOffset.UtcNow.Date;
        return new FakeTimeProvider(new DateTimeOffset(today.Year, today.Month, today.Day, 11, 0, 0, TimeSpan.Zero));
    }
}

public sealed class FakeReadyTimeEstimator : IReadyTimeEstimator
{
    public ReadyTimeEstimate Result { get; set; } = new(10, 14);

    public ReadyTimeInput? LastInput { get; private set; }

    public ReadyTimeEstimate Estimate(ReadyTimeInput input)
    {
        LastInput = input;
        return Result;
    }
}
