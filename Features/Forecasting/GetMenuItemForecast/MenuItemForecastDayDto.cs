namespace dotnet_campus_canteen.Features.Forecasting.GetMenuItemForecast;

public record MenuItemForecastDayDto(DateOnly Date, int PredictedPortions, int LowerBound, int UpperBound);
