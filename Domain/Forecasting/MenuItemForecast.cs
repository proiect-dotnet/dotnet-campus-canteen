namespace dotnet_campus_canteen.Domain.Forecasting;

public record MenuItemForecast(Guid MenuItemId, string Method, DateOnly FirstDay, IReadOnlyList<ForecastPoint> Points);
