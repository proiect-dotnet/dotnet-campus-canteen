using System.Collections.Concurrent;
using dotnet_campus_canteen.Domain.Ingredients;
using dotnet_campus_canteen.Domain.Stocks;

namespace dotnet_campus_canteen.Infrastructure;

public class InMemoryStockRepository : IStockRepository
{
  private readonly ConcurrentDictionary<Ingredient, int> _stocks;
  private readonly ConcurrentDictionary<Ingredient, decimal> _prices;
  private readonly object _lock = new();

  public InMemoryStockRepository()
  {
    _stocks = new ConcurrentDictionary<Ingredient, int>
    {
      [Ingredient.Potato] = 100,
      [Ingredient.Bread] = 50,
      [Ingredient.Ketchup] = 200,
      [Ingredient.Mayo] = 150,
      [Ingredient.Chicken] = 40,
      [Ingredient.Cheese] = 60,
      [Ingredient.Lettuce] = 30,
      [Ingredient.Tomato] = 45,
      [Ingredient.Bun] = 80,
      [Ingredient.BeefPatty] = 50,
      [Ingredient.Egg] = 120,
      [Ingredient.Rice] = 90
    };

    _prices = new ConcurrentDictionary<Ingredient, decimal>
    {
      [Ingredient.Potato] = 2.50m,
      [Ingredient.Bread] = 3.00m,
      [Ingredient.Ketchup] = 1.50m,
      [Ingredient.Mayo] = 1.50m,
      [Ingredient.Chicken] = 12.00m,
      [Ingredient.Cheese] = 5.00m,
      [Ingredient.Lettuce] = 2.00m,
      [Ingredient.Tomato] = 3.50m,
      [Ingredient.Bun] = 2.00m,
      [Ingredient.BeefPatty] = 10.00m,
      [Ingredient.Egg] = 1.50m,
      [Ingredient.Rice] = 4.00m
    };
  }

  public int GetStock(Ingredient ingredient)
  {
    return _stocks.TryGetValue(ingredient, out var quantity) ? quantity : 0;
  }

  public IReadOnlyDictionary<Ingredient, int> GetAllStocks()
  {
    return new Dictionary<Ingredient, int>(_stocks);
  }

  public void SetStock(Ingredient ingredient, int quantity)
  {
    if (quantity < 0)
    {
      throw new ArgumentOutOfRangeException(nameof(quantity), "Quantity cannot be negative.");
    }

    _stocks[ingredient] = quantity;
  }

  public void AddStock(Ingredient ingredient, int quantity)
  {
    if (quantity < 0)
    {
      throw new ArgumentOutOfRangeException(nameof(quantity), "Quantity to add cannot be negative.");
    }

    lock (_lock)
    {
      _stocks[ingredient] = GetStock(ingredient) + quantity;
    }
  }

  public bool TryDeductStock(Ingredient ingredient, int quantity)
  {
    if (quantity < 0)
    {
      AddStock(ingredient, -quantity);
      return true;
    }

    if (quantity == 0)
    {
      return true;
    }

    lock (_lock)
    {
      var currentStock = GetStock(ingredient);
      if (currentStock < quantity)
      {
        return false;
      }

      _stocks[ingredient] = currentStock - quantity;
      return true;
    }
  }

  public decimal GetPrice(Ingredient ingredient)
  {
    return _prices.TryGetValue(ingredient, out var price) ? price : 0m;
  }

  public IReadOnlyDictionary<Ingredient, decimal> GetAllPrices()
  {
    return new Dictionary<Ingredient, decimal>(_prices);
  }

  public void SetPrice(Ingredient ingredient, decimal price)
  {
    if (price < 0)
    {
      throw new ArgumentOutOfRangeException(nameof(price), "Price cannot be negative.");
    }

    _prices[ingredient] = price;
  }
}
