using System.Collections.ObjectModel;
using dotnet_campus_canteen.Domain.Ingredients;
using dotnet_campus_canteen.Domain.Stocks;
using Microsoft.EntityFrameworkCore;

namespace dotnet_campus_canteen.Infrastructure;

public class SqliteStockRepository : IStockRepository
{
  private static readonly object _stockLock = new();
  private readonly AppDbContext _context;

  public SqliteStockRepository(AppDbContext context)
  {
    _context = context;
  }

  public int GetStock(Ingredient ingredient)
  {
    lock (_stockLock)
    {
      var item = _context.Stocks.Find(ingredient);
      if (item is not null)
      {
        _context.Entry(item).Reload();
      }
      return item?.Quantity ?? 0;
    }
  }

  public IReadOnlyDictionary<Ingredient, int> GetAllStocks()
  {
    lock (_stockLock)
    {
      var stocks = _context.Stocks.AsNoTracking().ToDictionary(s => s.Ingredient, s => s.Quantity);
      return new ReadOnlyDictionary<Ingredient, int>(stocks);
    }
  }

  public void SetStock(Ingredient ingredient, int quantity)
  {
    if (quantity < 0)
    {
      throw new ArgumentOutOfRangeException(nameof(quantity), "Quantity cannot be negative.");
    }

    lock (_stockLock)
    {
      var item = _context.Stocks.Find(ingredient);
      if (item is not null)
      {
        _context.Entry(item).Reload();
        item.Quantity = quantity;
      }
      else
      {
        _context.Stocks.Add(new StockItem { Ingredient = ingredient, Quantity = quantity });
      }

      _context.SaveChanges();
    }
  }

  public void AddStock(Ingredient ingredient, int quantity)
  {
    if (quantity < 0)
    {
      throw new ArgumentOutOfRangeException(nameof(quantity), "Quantity to add cannot be negative.");
    }

    lock (_stockLock)
    {
      var item = _context.Stocks.Find(ingredient);
      if (item is not null)
      {
        _context.Entry(item).Reload();
        item.Quantity += quantity;
      }
      else
      {
        _context.Stocks.Add(new StockItem { Ingredient = ingredient, Quantity = quantity });
      }

      _context.SaveChanges();
    }
  }

  public bool TryDeductStocks(
      IReadOnlyDictionary<Ingredient, int> requiredStocks,
      out Ingredient missingIngredient,
      out int availableQuantity)
  {
    if (requiredStocks.Count == 0)
    {
      missingIngredient = default;
      availableQuantity = 0;
      return true;
    }

    lock (_stockLock)
    {
      var items = new Dictionary<Ingredient, StockItem>();
      foreach (var (ing, needed) in requiredStocks)
      {
        var item = _context.Stocks.Find(ing);
        if (item is not null)
        {
          _context.Entry(item).Reload();
        }

        var available = item?.Quantity ?? 0;
        if (available < needed)
        {
          missingIngredient = ing;
          availableQuantity = available;
          return false;
        }

        items[ing] = item!;
      }

      foreach (var (ing, needed) in requiredStocks)
      {
        items[ing].Quantity -= needed;
      }

      _context.SaveChanges();

      missingIngredient = default;
      availableQuantity = 0;
      return true;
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

    return TryDeductStocks(new Dictionary<Ingredient, int> { [ingredient] = quantity }, out _, out _);
  }

  public decimal GetPrice(Ingredient ingredient)
  {
    var item = _context.Stocks.Find(ingredient);
    return item?.Price ?? 0m;
  }

  public IReadOnlyDictionary<Ingredient, decimal> GetAllPrices()
  {
    var prices = _context.Stocks.AsNoTracking().ToDictionary(s => s.Ingredient, s => s.Price);
    return new ReadOnlyDictionary<Ingredient, decimal>(prices);
  }

  public void SetPrice(Ingredient ingredient, decimal price)
  {
    if (price < 0)
    {
      throw new ArgumentOutOfRangeException(nameof(price), "Price cannot be negative.");
    }

    lock (_stockLock)
    {
      var item = _context.Stocks.Find(ingredient);
      if (item is not null)
      {
        item.Price = price;
      }
      else
      {
        _context.Stocks.Add(new StockItem { Ingredient = ingredient, Price = price });
      }

      _context.SaveChanges();
    }
  }
}
