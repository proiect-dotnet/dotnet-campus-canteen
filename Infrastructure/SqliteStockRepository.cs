using dotnet_campus_canteen.Domain.Ingredients;
using dotnet_campus_canteen.Domain.Stocks;
using Microsoft.EntityFrameworkCore;

namespace dotnet_campus_canteen.Infrastructure;

public class SqliteStockRepository : IStockRepository
{
  private readonly AppDbContext _context;
  private readonly object _lock = new();

  public SqliteStockRepository(AppDbContext context)
  {
    _context = context;
  }

  public int GetStock(Ingredient ingredient)
  {
    var item = _context.Stocks.Find(ingredient);
    return item?.Quantity ?? 0;
  }

  public IReadOnlyDictionary<Ingredient, int> GetAllStocks()
  {
    return _context.Stocks
      .AsNoTracking()
      .ToDictionary(s => s.Ingredient, s => s.Quantity);
  }

  public void SetStock(Ingredient ingredient, int quantity)
  {
    if (quantity < 0)
    {
      throw new ArgumentOutOfRangeException(nameof(quantity), "Quantity cannot be negative.");
    }

    lock (_lock)
    {
      var item = _context.Stocks.Find(ingredient);
      if (item is null)
      {
        item = new StockItem(ingredient, quantity, 0m);
        _context.Stocks.Add(item);
      }
      else
      {
        item.Quantity = quantity;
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

    lock (_lock)
    {
      var item = _context.Stocks.Find(ingredient);
      if (item is null)
      {
        item = new StockItem(ingredient, quantity, 0m);
        _context.Stocks.Add(item);
      }
      else
      {
        item.Quantity += quantity;
      }

      _context.SaveChanges();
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
      var item = _context.Stocks.Find(ingredient);
      if (item is null || item.Quantity < quantity)
      {
        return false;
      }

      item.Quantity -= quantity;
      _context.SaveChanges();
      return true;
    }
  }

  public decimal GetPrice(Ingredient ingredient)
  {
    var item = _context.Stocks.Find(ingredient);
    return item?.Price ?? 0m;
  }

  public IReadOnlyDictionary<Ingredient, decimal> GetAllPrices()
  {
    return _context.Stocks
      .AsNoTracking()
      .ToDictionary(s => s.Ingredient, s => s.Price);
  }

  public void SetPrice(Ingredient ingredient, decimal price)
  {
    if (price < 0)
    {
      throw new ArgumentOutOfRangeException(nameof(price), "Price cannot be negative.");
    }

    lock (_lock)
    {
      var item = _context.Stocks.Find(ingredient);
      if (item is null)
      {
        item = new StockItem(ingredient, 0, price);
        _context.Stocks.Add(item);
      }
      else
      {
        item.Price = price;
      }

      _context.SaveChanges();
    }
  }
}
