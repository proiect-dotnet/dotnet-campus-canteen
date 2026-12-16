using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.Orders;
using Microsoft.EntityFrameworkCore;

namespace dotnet_campus_canteen.Infrastructure;

public class SqliteOrderRepository : IOrderRepository
{
  private readonly CampusCanteenDbContext _context;

  public SqliteOrderRepository(CampusCanteenDbContext context)
  {
    _context = context;
  }

  public async Task<Result> AddAsync(Order order)
  {
    try
    {
      var exists = await _context.Orders.AnyAsync(o => o.Id == order.Id);
      if (exists)
      {
        return Result.Failure(new Error("OrderAlreadyExists", $"Order with ID {order.Id} already exists"));
      }

      await _context.Orders.AddAsync(order);
      await _context.SaveChangesAsync();
      return Result.Success();
    }
    catch (DbUpdateConcurrencyException)
    {
      return Result.Failure(new Error("OrderConflict", "The order was modified by another request. Please retry with the latest version."));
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
      var order = await _context.Orders.FindAsync(id);
      if (order is null)
      {
        return Result.Failure(new Error("OrderNotFound", $"Order with ID {id} was not found"));
      }

      _context.Orders.Remove(order);
      await _context.SaveChangesAsync();
      return Result.Success();
    }
    catch (DbUpdateConcurrencyException)
    {
      return Result.Failure(new Error("OrderConflict", "The order was modified by another request. Please retry with the latest version."));
    }
    catch (Exception ex)
    {
      return Result.Failure(new Error("DatabaseError", ex.Message));
    }
  }

  public async Task<IReadOnlyList<Order>> GetAllAsync()
  {
    var orders = await _context.Orders.AsNoTracking().ToListAsync();
    return orders.AsReadOnly();
  }

  public async Task<IReadOnlyList<Order>> GetByStatusesAsync(IReadOnlyCollection<OrderStatus> statuses)
  {
    var orders = await _context.Orders
      .AsNoTracking()
      .Where(o => statuses.Contains(o.Status))
      .ToListAsync();
    return orders.AsReadOnly();
  }

  public async Task<IReadOnlyList<Order>> GetActiveByPickupDateRangeAsync(DateTime fromInclusive, DateTime toExclusive)
  {
    // "Active" here means every order that still holds a pickup slot, i.e. everything except
    // Cancelled. AwaitingPayment (unpaid card order) is deliberately included so a student who
    // is mid-payment keeps their slot and counts toward window crowding, exactly like a Placed
    // order. Expiry/cleanup of abandoned AwaitingPayment orders (so they stop blocking capacity
    // forever) is NOT handled here; it belongs to the ProcessExpiredOrders / restock-on-failure
    // sweep (Wave 2). This method stays a pure query.
    var activeOrders = await _context.Orders
      .AsNoTracking()
      .Where(o => o.Status != OrderStatus.Cancelled)
      .ToListAsync();

    return activeOrders
      .Where(o => o.PickupWindow.Start >= fromInclusive && o.PickupWindow.Start < toExclusive)
      .ToList()
      .AsReadOnly();
  }

  public async Task<Order?> GetByIdAsync(Guid id)
  {
    return await _context.Orders.FindAsync(id);
  }

  public async Task<IReadOnlyList<Order>> GetByStudentIdAsync(Guid studentId)
  {
    var orders = await _context.Orders
      .AsNoTracking()
      .Where(o => o.StudentId == studentId)
      .ToListAsync();
    return orders.AsReadOnly();
  }

  public async Task<Result> UpdateAsync(Order order)
  {
    try
    {
      var entry = _context.Entry(order);
      if (entry.State == EntityState.Detached)
      {
        var exists = await _context.Orders.AnyAsync(o => o.Id == order.Id);
        if (!exists)
        {
          return Result.Failure(new Error("OrderNotFound", $"Order with ID {order.Id} was not found"));
        }

        _context.Orders.Update(order);
      }

      await _context.SaveChangesAsync();
      return Result.Success();
    }
    catch (DbUpdateConcurrencyException)
    {
      return Result.Failure(new Error("OrderConflict", "The order was modified by another request. Please retry with the latest version."));
    }
    catch (Exception ex)
    {
      return Result.Failure(new Error("DatabaseError", ex.Message));
    }
  }
}
