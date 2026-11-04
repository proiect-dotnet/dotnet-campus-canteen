namespace dotnet_campus_canteen.Features.Forecasting.GetMenuItemForecast;

public record GetMenuItemForecastResponse(Guid MenuItemId, string Name, string Method, IReadOnlyList<MenuItemForecastDayDto> Forecast);
