namespace dotnet_campus_canteen.Features.Forecasting.GetOrderHistory;

/// <summary>One day of the order history the demand forecast is trained on.</summary>
public record GetOrderHistoryResponse(DateOnly Date, int Orders);
