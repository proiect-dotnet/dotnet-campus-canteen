using dotnet_campus_canteen.Domain.Ingredients;

namespace dotnet_campus_canteen.Domain.Stocks;

public interface IStockRepository
{
  int GetStock(Ingredient ingredient);
  IReadOnlyDictionary<Ingredient, int> GetAllStocks();
  void SetStock(Ingredient ingredient, int quantity);
  void AddStock(Ingredient ingredient, int quantity);
  bool TryDeductStock(Ingredient ingredient, int quantity);
  bool TryDeductStocks(IReadOnlyDictionary<Ingredient, int> requiredStocks, out Ingredient missingIngredient, out int availableQuantity);
  decimal GetPrice(Ingredient ingredient);
  IReadOnlyDictionary<Ingredient, decimal> GetAllPrices();
  void SetPrice(Ingredient ingredient, decimal price);
}
