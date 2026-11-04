using dotnet_campus_canteen.Domain.Forecasting;
using dotnet_campus_canteen.Domain.MenuItems;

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

    public Dictionary<Guid, IReadOnlyList<DailyOrderCount>> SalesByMenuItem { get; } = [];

    public IReadOnlyList<DailyOrderCount> GetDailyOrderCounts() => History.ToList();

    public IReadOnlyList<MenuItemSalesHistory> GetDailySalesByMenuItem(IReadOnlyCollection<Guid> menuItemIds) =>
        menuItemIds.Select(id => new MenuItemSalesHistory(id, SalesByMenuItem.GetValueOrDefault(id, []))).ToList();

    public void SetSales(Guid menuItemId, params int[] series) =>
        SalesByMenuItem[menuItemId] = series
            .Select((portions, i) => new DailyOrderCount(LastDay.AddDays(i - series.Length + 1), portions))
            .ToList();
}

public sealed class FakeDemandForecaster : IDemandForecaster
{
    public int OrdersPerDay { get; set; } = 10;
    public int IntervalMargin { get; set; } = 2;
    public int? LastHorizon { get; private set; }
    public int MinHistoryDays { get; set; } = 14;

    public IReadOnlyList<int> Forecast(IReadOnlyList<int> history, int horizon)
    {
        LastHorizon = horizon;
        return Enumerable.Repeat(OrdersPerDay, horizon).ToList();
    }

    public IReadOnlyList<ForecastPoint> ForecastWithInterval(IReadOnlyList<int> history, int horizon)
    {
        LastHorizon = horizon;
        return Enumerable.Repeat(new ForecastPoint(OrdersPerDay, OrdersPerDay - IntervalMargin, OrdersPerDay + IntervalMargin), horizon).ToList();
    }
}

public sealed class FakeMenuItemDemandForecaster : IMenuItemDemandForecaster
{
    public static readonly DateOnly FirstDay = new(2026, 11, 1);

    public Dictionary<Guid, int> PortionsPerDay { get; } = [];
    public string Method { get; set; } = ForecastMethod.Ssa;
    public int? LastHorizon { get; private set; }

    public IReadOnlyList<MenuItemForecast> Forecast(IReadOnlyCollection<MenuItem> menuItems, int horizon)
    {
        LastHorizon = horizon;
        return menuItems
            .Select(item =>
            {
                var portions = PortionsPerDay.GetValueOrDefault(item.Id);
                var points = Enumerable.Repeat(new ForecastPoint(portions, Math.Max(0, portions - 1), portions + 1), horizon).ToList();
                return new MenuItemForecast(item.Id, Method, FirstDay, points);
            })
            .ToList();
    }

    public ForecastEvaluationReport Evaluate(IReadOnlyCollection<MenuItem> menuItems) =>
        new(null, menuItems.Select(item => new MenuItemEvaluation(item.Id, null)).ToList());
}
