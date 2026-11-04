namespace dotnet_campus_canteen.Domain.Forecasting;

// Consecutive days ending on the same last day as the total series. May be shorter or empty for a new menu item.
public record MenuItemSalesHistory(Guid MenuItemId, IReadOnlyList<DailyOrderCount> History);
