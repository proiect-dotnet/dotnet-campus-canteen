using dotnet_campus_canteen.Domain.Ingredients;

namespace dotnet_campus_canteen.Features.Stocks.GetStocks;

public record GetStocksQuery(Ingredient? Ingredient = null);
