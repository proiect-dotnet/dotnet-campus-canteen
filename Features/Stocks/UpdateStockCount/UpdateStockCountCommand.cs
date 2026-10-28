using dotnet_campus_canteen.Domain.Ingredients;

namespace dotnet_campus_canteen.Features.Stocks.UpdateStockCount;

public record UpdateStockCountCommand(Ingredient Ingredient, int Quantity);
