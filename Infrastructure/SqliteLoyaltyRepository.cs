using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.Loyalty;
using Microsoft.EntityFrameworkCore;

namespace dotnet_campus_canteen.Infrastructure;

/// <summary>
/// SQLite-backed loyalty persistence. Reads/writes go through the shared scoped
/// <see cref="CampusCanteenDbContext"/>, so account mutations and ledger inserts staged here are
/// committed by whichever ambient transaction the caller's unit of work owns — making the point
/// change atomic with the order creation or status transition that triggered it.
///
/// <para>
/// <see cref="AddTransactionAsync"/> deliberately does NOT call SaveChanges: it stages the entity
/// and does a best-effort duplicate pre-check. The real idempotency guarantee is the unique index
/// on (ReferenceType, ReferenceId, TransactionType); a concurrent duplicate that slips past the
/// pre-check is rejected by the DB when the ambient SaveChanges runs, surfacing as a
/// DbUpdateException the unit of work turns into a conflict. <see cref="LoyaltyService"/> treats an
/// already-existing entry as an idempotent success.
/// </para>
/// </summary>
public class SqliteLoyaltyRepository : ILoyaltyRepository
{
  private readonly CampusCanteenDbContext _context;

  public SqliteLoyaltyRepository(CampusCanteenDbContext context)
  {
    _context = context;
  }

  public async Task<Result<LoyaltyAccount>> GetOrCreateAccountAsync(Guid studentId)
  {
    if (studentId == Guid.Empty)
    {
      return Result.Failure<LoyaltyAccount>(new Error("InvalidLoyaltyAccount", "StudentId cannot be empty."));
    }

    var existing = await _context.LoyaltyAccounts
      .FirstOrDefaultAsync(a => a.StudentId == studentId);
    if (existing is not null)
    {
      return Result.Success(existing);
    }

    var created = LoyaltyAccount.Create(studentId);
    if (created.IsFailure)
    {
      return Result.Failure<LoyaltyAccount>(created.Error!);
    }

    await _context.LoyaltyAccounts.AddAsync(created.Value);
    return Result.Success(created.Value);
  }

  public async Task<LoyaltyAccount?> GetAccountAsync(Guid studentId)
  {
    return await _context.LoyaltyAccounts
      .AsNoTracking()
      .FirstOrDefaultAsync(a => a.StudentId == studentId);
  }

  public async Task<Result> AddTransactionAsync(LoyaltyTransaction transaction)
  {
    if (await TransactionExistsAsync(transaction.ReferenceType, transaction.ReferenceId, transaction.TransactionType))
    {
      return Result.Failure(TransactionConflict(transaction));
    }

    await _context.LoyaltyTransactions.AddAsync(transaction);
    return Result.Success();
  }

  public async Task<bool> TransactionExistsAsync(string referenceType, Guid referenceId, LoyaltyTransactionType transactionType)
  {
    return await _context.LoyaltyTransactions
      .AsNoTracking()
      .AnyAsync(t => t.ReferenceType == referenceType
                     && t.ReferenceId == referenceId
                     && t.TransactionType == transactionType);
  }

  public async Task<IReadOnlyList<LoyaltyTransaction>> GetRecentTransactionsAsync(Guid studentId, int limit)
  {
    var effectiveLimit = Math.Clamp(limit, 1, 100);

    // Filter by student in SQL (indexed), but order/take in memory: SQLite stores DateTimeOffset
    // as TEXT and cannot ORDER BY it, the same limitation SqliteOrderFeedbackRepository works
    // around. A student's ledger is small, so loading it to sort is acceptable.
    var transactions = await _context.LoyaltyTransactions
      .AsNoTracking()
      .Where(t => t.StudentId == studentId)
      .ToListAsync();

    return transactions
      .OrderByDescending(t => t.CreatedAtUtc)
      .ThenByDescending(t => t.Id)
      .Take(effectiveLimit)
      .ToList()
      .AsReadOnly();
  }

  private static Error TransactionConflict(LoyaltyTransaction transaction) =>
    new("LoyaltyTransactionConflict",
      $"A {transaction.TransactionType} loyalty transaction already exists for {transaction.ReferenceType} {transaction.ReferenceId}.");
}
