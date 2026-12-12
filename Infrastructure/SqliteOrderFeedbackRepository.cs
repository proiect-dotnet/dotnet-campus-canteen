using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.Orders;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace dotnet_campus_canteen.Infrastructure;

public class SqliteOrderFeedbackRepository : IOrderFeedbackRepository
{
  private const int SqliteConstraintErrorCode = 19;

  private readonly CampusCanteenDbContext _context;

  public SqliteOrderFeedbackRepository(CampusCanteenDbContext context)
  {
    _context = context;
  }

  public async Task<Result> AddAsync(OrderFeedback feedback)
  {
    try
    {
      if (await _context.OrderFeedbacks.AnyAsync(f => f.OrderId == feedback.OrderId))
      {
        return Result.Failure(AlreadyExists(feedback.OrderId));
      }

      await _context.OrderFeedbacks.AddAsync(feedback);
      await _context.SaveChangesAsync();
      return Result.Success();
    }
    catch (DbUpdateException ex) when (ex.InnerException is SqliteException { SqliteErrorCode: SqliteConstraintErrorCode })
    {
      _context.Entry(feedback).State = EntityState.Detached;
      return Result.Failure(AlreadyExists(feedback.OrderId));
    }
    catch (Exception ex)
    {
      _context.Entry(feedback).State = EntityState.Detached;
      return Result.Failure(new Error("DatabaseError", ex.Message));
    }
  }

  public async Task<OrderFeedback?> GetByOrderIdAsync(Guid orderId)
  {
    return await _context.OrderFeedbacks
      .AsNoTracking()
      .FirstOrDefaultAsync(f => f.OrderId == orderId);
  }

  public async Task<IReadOnlyList<OrderFeedback>> GetByOrderIdsAsync(IReadOnlyCollection<Guid> orderIds)
  {
    if (orderIds.Count == 0)
    {
      return [];
    }

    var feedbacks = await _context.OrderFeedbacks
      .AsNoTracking()
      .Where(f => orderIds.Contains(f.OrderId))
      .ToListAsync();
    return feedbacks.AsReadOnly();
  }

  public async Task<IReadOnlyList<OrderFeedback>> GetAllAsync()
  {
    var feedbacks = await _context.OrderFeedbacks
      .AsNoTracking()
      .ToListAsync();
    return feedbacks.AsReadOnly();
  }

  public async Task<IReadOnlyList<OrderFeedback>> GetRecentAsync(int limit)
  {
    var effectiveLimit = Math.Clamp(limit, 1, 100);
    // Order in-memory after loading because SQLite stores DateTimeOffset as TEXT.
    var feedbacks = await _context.OrderFeedbacks
      .AsNoTracking()
      .ToListAsync();

    return feedbacks
      .OrderByDescending(f => f.CreatedAt)
      .Take(effectiveLimit)
      .ToList()
      .AsReadOnly();
  }

  private static Error AlreadyExists(Guid orderId) =>
    new("FeedbackAlreadyExists", $"Feedback for Order {orderId} has already been submitted.");
}
