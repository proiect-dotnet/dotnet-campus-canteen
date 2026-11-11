using dotnet_campus_canteen.Domain.Stocks;

namespace dotnet_campus_canteen.Tests.Infrastructure;

// Test-only helper: reads the quantity of one ingredient through the real repository
internal static class StockRepositoryTestExtensions
{
  public static async Task<int> GetStockAsync(this IStockRepository repository, Ingredient ingredient)
  {
    var stocks = await repository.GetAllStocksAsync();
    return stocks.GetValueOrDefault(ingredient);
  }
}
