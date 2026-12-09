using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.MenuItems;
using Microsoft.EntityFrameworkCore;

namespace dotnet_campus_canteen.Infrastructure;

public class SqliteMenuItemRepository : IMenuItemRepository
{
  private readonly CampusCanteenDbContext _context;

  public SqliteMenuItemRepository(CampusCanteenDbContext context)
  {
    _context = context;
  }

  public async Task<Result> AddAsync(MenuItem item)
  {
    try
    {
      var exists = await _context.MenuItems.AnyAsync(m => m.Id == item.Id);
      if (exists)
      {
        return Result.Failure(new Error("MenuItemAlreadyExists", $"MenuItem with ID {item.Id} already exists"));
      }

      await _context.MenuItems.AddAsync(item);
      await _context.SaveChangesAsync();
      return Result.Success();
    }
    catch (DbUpdateConcurrencyException)
    {
      return Result.Failure(new Error("MenuItemConflict", "The menu item was modified by another request. Please retry with the latest version."));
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
      var item = await _context.MenuItems.FindAsync(id);
      if (item is null)
      {
        return Result.Failure(new Error("MenuItemNotFound", $"MenuItem with ID {id} was not found"));
      }

      _context.MenuItems.Remove(item);
      await _context.SaveChangesAsync();
      return Result.Success();
    }
    catch (DbUpdateConcurrencyException)
    {
      return Result.Failure(new Error("MenuItemConflict", "The menu item was modified by another request. Please retry with the latest version."));
    }
    catch (Exception ex)
    {
      return Result.Failure(new Error("DatabaseError", ex.Message));
    }
  }

  public async Task<IReadOnlyList<MenuItem>> GetAllAsync()
  {
    var items = await _context.MenuItems.AsNoTracking().ToListAsync();
    return items.AsReadOnly();
  }

  public async Task<IReadOnlyList<MenuItem>> GetByIdsAsync(IReadOnlyCollection<Guid> ids)
  {
    var items = await _context.MenuItems
      .AsNoTracking()
      .Where(item => ids.Contains(item.Id))
      .ToListAsync();
    return items.AsReadOnly();
  }

  public async Task<MenuItem?> GetByIdAsync(Guid id)
  {
    return await _context.MenuItems.FindAsync(id);
  }

  public async Task<Result> UpdateAsync(MenuItem item)
  {
    try
    {
      var entry = _context.Entry(item);
      if (entry.State == EntityState.Detached)
      {
        var exists = await _context.MenuItems.AnyAsync(m => m.Id == item.Id);
        if (!exists)
        {
          return Result.Failure(new Error("MenuItemNotFound", $"MenuItem with ID {item.Id} was not found"));
        }

        _context.MenuItems.Update(item);
      }

      await _context.SaveChangesAsync();
      return Result.Success();
    }
    catch (DbUpdateConcurrencyException)
    {
      return Result.Failure(new Error("MenuItemConflict", "The menu item was modified by another request. Please retry with the latest version."));
    }
    catch (Exception ex)
    {
      return Result.Failure(new Error("DatabaseError", ex.Message));
    }
  }
}
