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

    public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;

    public void Advance(TimeSpan by) => UtcNow = UtcNow.Add(by);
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
