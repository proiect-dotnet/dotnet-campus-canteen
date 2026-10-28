using dotnet_campus_canteen.Domain.Ingredients;

namespace dotnet_campus_canteen.Features.Stocks.GetStocks;

public record StockDto(Ingredient Ingredient, int Quantity, decimal Price);
