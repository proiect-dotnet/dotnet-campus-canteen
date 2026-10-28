using System.Collections.ObjectModel;
using dotnet_campus_canteen.Domain.Ingredients;
using dotnet_campus_canteen.Domain.Stocks;
using Microsoft.EntityFrameworkCore;

namespace dotnet_campus_canteen.Infrastructure;

public class SqliteStockRepository : IStockRepository
{
  private readonly AppDbContext _context;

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

    var stocks = _context.Stocks.AsNoTracking().ToDictionary(s => s.Ingredient, s => s.Quantity);
    return new ReadOnlyDictionary<Ingredient, int>(stocks);

  }

  public void SetStock(Ingredient ingredient, int quantity)
  {
    if (quantity < 0)
    {
      throw new ArgumentOutOfRangeException(nameof(quantity), "Quantity cannot be negative.");
    }

    var item = _context.Stocks.Find(ingredient);
    if (item is not null)
    {
      item.Quantity = quantity;
    }
    else
    {
      _context.Stocks.Add(new StockItem { Ingredient = ingredient, Quantity = quantity });
    }

    _context.SaveChanges();

  }

  public void AddStock(Ingredient ingredient, int quantity)
  {
    if (quantity < 0)
    {
      throw new ArgumentOutOfRangeException(nameof(quantity), "Quantity to add cannot be negative.");
    }

    var item = _context.Stocks.Find(ingredient);
    if (item is not null)
    {
      item.Quantity += quantity;
    }
    else
    {
      _context.Stocks.Add(new StockItem { Ingredient = ingredient, Quantity = quantity });
    }

    _context.SaveChanges();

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

    var item = _context.Stocks.Find(ingredient);
    if (item is null || item.Quantity < quantity)
    {
      return false;
    }

    item.Quantity -= quantity;
    _context.SaveChanges();
    return true;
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
