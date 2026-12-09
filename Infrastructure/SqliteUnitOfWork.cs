using dotnet_campus_canteen.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace dotnet_campus_canteen.Infrastructure;

public sealed class SqliteUnitOfWork : IUnitOfWork
{
  // Optimistic concurrency now enforces the "two students, one portion" race at the store
  // (Version tokens on Order/StockItem + the stock repository's own short-lived lock), so
  // the previous process-wide write lock is gone. A concurrent write surfaces as a
  // DbUpdateConcurrencyException; we retry the whole operation a bounded number of times so
  // a genuine conflict is resolved deterministically (one winner) without serializing every
  // unrelated write.
  private const int MaxConflictRetries = 3;
  private readonly CampusCanteenDbContext _context;

  public SqliteUnitOfWork(CampusCanteenDbContext context)
  {
    _context = context;
  }

  public async Task<Result<T>> ExecuteAsync<T>(Func<Task<Result<T>>> operation)
  {
    if (_context.Database.CurrentTransaction is not null)
    {
      return await operation();
    }

    for (var attempt = 0; ; attempt++)
    {
      await using var transaction = await _context.Database.BeginTransactionAsync();
      try
      {
        var result = await operation();
        if (result.IsFailure)
        {
          await transaction.RollbackAsync();
          return result;
        }

        await transaction.CommitAsync();
        return result;
      }
      catch (DbUpdateConcurrencyException) when (attempt < MaxConflictRetries)
      {
        // A concurrent write bumped a Version token between our read and save. Roll back,
        // drop the stale tracked state, and retry so the loser re-reads fresh data.
        await transaction.RollbackAsync();
        _context.ChangeTracker.Clear();
      }
      catch (DbUpdateConcurrencyException)
      {
        await transaction.RollbackAsync();
        return Result<T>.Failure(new Error("ConcurrencyConflict", "The operation conflicted with a concurrent write and could not be completed after retrying. Please retry."));
      }
      catch (Exception ex)
      {
        await transaction.RollbackAsync();
        return Result<T>.Failure(new Error("DatabaseError", ex.Message));
      }
    }
  }
}
