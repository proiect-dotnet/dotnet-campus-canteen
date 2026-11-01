using dotnet_campus_canteen.Domain.Forecasting;

namespace dotnet_campus_canteen.Tests.TestDoubles;

public sealed class FakeOrderHistoryProvider : IOrderHistoryProvider
{
    public static readonly DateOnly LastDay = new(2026, 10, 31);

    public List<DailyOrderCount> History { get; } =
    [
        new(LastDay.AddDays(-2), 100),
        new(LastDay.AddDays(-1), 110),
        new(LastDay, 30)
    ];

    public IReadOnlyList<DailyOrderCount> GetDailyOrderCounts() => History.ToList();
}

public sealed class FakeDemandForecaster : IDemandForecaster
{
    public int OrdersPerDay { get; set; } = 10;
    public int? LastHorizon { get; private set; }

    public IReadOnlyList<int> Forecast(IReadOnlyList<int> history, int horizon)
    {
        LastHorizon = horizon;
        return Enumerable.Repeat(OrdersPerDay, horizon).ToList();
    }
}
