using dotnet_campus_canteen.Domain.Ingredients;

namespace dotnet_campus_canteen.Features.Stocks.UpdateStockCount;

public record UpdateStockCountResponse(Ingredient Ingredient, int Quantity);
