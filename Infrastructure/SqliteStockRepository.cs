using System.Collections.ObjectModel;
using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.Ingredients;
using dotnet_campus_canteen.Domain.Stocks;
using Microsoft.EntityFrameworkCore;

namespace dotnet_campus_canteen.Infrastructure;

public class SqliteStockRepository : IStockRepository
{
  // SemaphoreSlim instead of lock: a lock block cannot contain await
  private static readonly SemaphoreSlim _stockLock = new(1, 1);
  private readonly CampusCanteenDbContext _context;

  public SqliteStockRepository(CampusCanteenDbContext context)
  {
    _context = context;
  }

  public async Task<IReadOnlyDictionary<Ingredient, int>> GetAllStocksAsync()
  {
    await _stockLock.WaitAsync();
    try
    {
      var stocks = await _context.Stocks.AsNoTracking().ToDictionaryAsync(s => s.Ingredient, s => s.Quantity);
      return new ReadOnlyDictionary<Ingredient, int>(stocks);
    }
    finally
    {
      _stockLock.Release();
    }
  }

  public async Task SetStockAsync(Ingredient ingredient, int quantity)
  {
    if (quantity < 0)
    {
      throw new ArgumentOutOfRangeException(nameof(quantity), "Quantity cannot be negative.");
    }

    await _stockLock.WaitAsync();
    try
    {
      var item = await _context.Stocks.FindAsync(ingredient);
      if (item is not null)
      {
        await _context.Entry(item).ReloadAsync();
        item.Quantity = quantity;
      }
      else
      {
        _context.Stocks.Add(new StockItem { Ingredient = ingredient, Quantity = quantity });
      }

      await _context.SaveChangesAsync();
    }
    finally
    {
      _stockLock.Release();
    }
  }

  public async Task AddStockAsync(Ingredient ingredient, int quantity)
  {
    if (quantity < 0)
    {
      throw new ArgumentOutOfRangeException(nameof(quantity), "Quantity to add cannot be negative.");
    }

    await _stockLock.WaitAsync();
    try
    {
      var item = await _context.Stocks.FindAsync(ingredient);
      if (item is not null)
      {
        await _context.Entry(item).ReloadAsync();
        item.Quantity += quantity;
      }
      else
      {
        _context.Stocks.Add(new StockItem { Ingredient = ingredient, Quantity = quantity });
      }

      await _context.SaveChangesAsync();
    }
    finally
    {
      _stockLock.Release();
    }
  }

  public async Task<Result> DeductStocksAsync(IReadOnlyDictionary<Ingredient, int> requiredStocks)
  {
    if (requiredStocks.Count == 0)
    {
      return Result.Success();
    }

    await _stockLock.WaitAsync();
    try
    {
      var items = new Dictionary<Ingredient, StockItem>();
      foreach (var (ing, needed) in requiredStocks)
      {
        var item = await _context.Stocks.FindAsync(ing);
        if (item is not null)
        {
          await _context.Entry(item).ReloadAsync();
        }

        var available = item?.Quantity ?? 0;
        if (available < needed)
        {
          return Result.Failure(new Error("InsufficientStock", $"Not enough stock for ingredient '{ing}'. Required: {needed}, Available: {available}"));
        }

        items[ing] = item!;
      }

      foreach (var (ing, needed) in requiredStocks)
      {
        items[ing].Quantity -= needed;
      }

      await _context.SaveChangesAsync();
      return Result.Success();
    }
    catch (DbUpdateConcurrencyException)
    {
      return Result.Failure(new Error("StockConflict", "Stock was modified concurrently by another request. Please retry."));
    }
    catch (Exception ex)
    {
      return Result.Failure(new Error("DatabaseError", ex.Message));
    }
    finally
    {
      _stockLock.Release();
    }
  }

  public async Task<IReadOnlyDictionary<Ingredient, decimal>> GetAllPricesAsync()
  {
    await _stockLock.WaitAsync();
    try
    {
      var prices = await _context.Stocks.AsNoTracking().ToDictionaryAsync(s => s.Ingredient, s => s.Price);
      return new ReadOnlyDictionary<Ingredient, decimal>(prices);
    }
    finally
    {
      _stockLock.Release();
    }
  }
}
