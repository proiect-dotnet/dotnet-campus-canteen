using dotnet_campus_canteen.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace dotnet_campus_canteen.Infrastructure;

public sealed class SqliteUnitOfWork : IUnitOfWork
{
  // Serialize write transactions across scoped DbContexts to avoid SQLite lock contention.
  private static readonly SemaphoreSlim _transactionLock = new(1, 1);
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

    await _transactionLock.WaitAsync();
    try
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
      catch (Exception ex)
      {
        await transaction.RollbackAsync();
        return Result<T>.Failure(new Error("DatabaseError", ex.Message));
      }
    }
    finally
    {
      _transactionLock.Release();
    }
  }
}
