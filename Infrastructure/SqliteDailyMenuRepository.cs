using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.DailyMenus;
using Microsoft.EntityFrameworkCore;

namespace dotnet_campus_canteen.Infrastructure;

public class SqliteDailyMenuRepository : IDailyMenuRepository
{
  private readonly CampusCanteenDbContext _context;

  public SqliteDailyMenuRepository(CampusCanteenDbContext context)
  {
    _context = context;
  }

  public async Task<Result> AddAsync(DailyMenu item)
  {
    try
    {
      var exists = await _context.DailyMenus.AnyAsync(m => m.Id == item.Id);
      if (exists)
      {
        return Result.Failure(new Error("DailyMenuAlreadyExists", $"DailyMenu with ID {item.Id} already exists"));
      }

      await _context.DailyMenus.AddAsync(item);
      await _context.SaveChangesAsync();
      return Result.Success();
    }
    catch (DbUpdateConcurrencyException)
    {
      return Result.Failure(new Error("DailyMenuConflict", "The daily menu was modified by another request. Please retry with the latest version."));
    }
    catch (Exception ex)
    {
      return Result.Failure(new Error("DatabaseError", ex.Message));
    }
  }

  public async Task<Result> DeleteAsync(Guid id)
  {
    try
    {
      var item = await _context.DailyMenus.FindAsync(id);
      if (item is null)
      {
        return Result.Failure(new Error("DailyMenuNotFound", $"DailyMenu with ID {id} was not found"));
      }

      _context.DailyMenus.Remove(item);
      await _context.SaveChangesAsync();
      return Result.Success();
    }
    catch (DbUpdateConcurrencyException)
    {
      return Result.Failure(new Error("DailyMenuConflict", "The daily menu was modified by another request. Please retry with the latest version."));
    }
    catch (Exception ex)
    {
      return Result.Failure(new Error("DatabaseError", ex.Message));
    }
  }

  public async Task<IReadOnlyList<DailyMenu>> GetAllAsync()
  {
    var items = await _context.DailyMenus.AsNoTracking().ToListAsync();
    return items.AsReadOnly();
  }

  public async Task<DailyMenu?> GetByIdAsync(Guid id)
  {
    return await _context.DailyMenus.FindAsync(id);
  }

  public async Task<DailyMenu?> GetByDateAsync(DateOnly date)
  {
    return await _context.DailyMenus
      .AsNoTracking()
      .FirstOrDefaultAsync(m => m.MenuDate == date);
  }

  public async Task<Result> UpdateAsync(DailyMenu item)
  {
    try
    {
      var entry = _context.Entry(item);
      if (entry.State == EntityState.Detached)
      {
        var exists = await _context.DailyMenus.AnyAsync(m => m.Id == item.Id);
        if (!exists)
        {
          return Result.Failure(new Error("DailyMenuNotFound", $"DailyMenu with ID {item.Id} was not found"));
        }

        _context.DailyMenus.Update(item);
      }

      await _context.SaveChangesAsync();
      return Result.Success();
    }
    catch (DbUpdateConcurrencyException)
    {
      return Result.Failure(new Error("DailyMenuConflict", "The daily menu was modified by another request. Please retry with the latest version."));
    }
    catch (Exception ex)
    {
      return Result.Failure(new Error("DatabaseError", ex.Message));
    }
  }
}
