namespace dotnet_campus_canteen.Features.Forecasting.GetOrderForecast;

public record GetOrderForecastResponse(DateOnly Date, int PredictedOrders, int LowerBound, int UpperBound);
