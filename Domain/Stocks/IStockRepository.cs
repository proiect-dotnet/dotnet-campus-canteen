using dotnet_campus_canteen.Domain.Ingredients;

namespace dotnet_campus_canteen.Domain.Stocks;

public interface IStockRepository
{
  int GetStock(Ingredient ingredient);
  IReadOnlyDictionary<Ingredient, int> GetAllStocks();
  void SetStock(Ingredient ingredient, int quantity);
  void AddStock(Ingredient ingredient, int quantity);
  bool TryDeductStock(Ingredient ingredient, int quantity);
  decimal GetPrice(Ingredient ingredient);
  IReadOnlyDictionary<Ingredient, decimal> GetAllPrices();
  void SetPrice(Ingredient ingredient, decimal price);
}
