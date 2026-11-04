namespace dotnet_campus_canteen.Features.Forecasting.GetStockNeeds;

public record GetStockNeedsResponse(int Days, int TotalPredictedOrders, int MenuItemCount, IReadOnlyList<StockNeedDto> Ingredients);
