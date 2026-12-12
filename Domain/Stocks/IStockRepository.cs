using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.Ingredients;

namespace dotnet_campus_canteen.Domain.Stocks;

public interface IStockRepository
{
  Task<IReadOnlyDictionary<Ingredient, int>> GetAllStocksAsync();
  Task SetStockAsync(Ingredient ingredient, int quantity);
  Task AddStockAsync(Ingredient ingredient, int quantity);
  Task<Result> DeductStocksAsync(IReadOnlyDictionary<Ingredient, int> requiredStocks);
  Task<IReadOnlyDictionary<Ingredient, decimal>> GetAllPricesAsync();
}
