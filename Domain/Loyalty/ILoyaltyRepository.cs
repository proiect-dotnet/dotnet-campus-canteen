using dotnet_campus_canteen.Domain.Common;

namespace dotnet_campus_canteen.Domain.Loyalty;

/// <summary>
/// Persistence for the loyalty account (1:1 with a student) and its append-only ledger. The
/// account is lazily created, so <see cref="GetOrCreateAccountAsync"/> returns a tracked, ready
/// aggregate whether or not a row existed. Writes participate in the caller's ambient transaction
/// (the <c>IUnitOfWork</c> that wraps order creation / status transitions): callers mutate the
/// tracked account and append a transaction, then save through the unit of work.
/// </summary>
public interface ILoyaltyRepository
{
  /// <summary>
  /// Returns the tracked loyalty account for the student, creating and attaching a fresh
  /// zero-balance account when none exists. The new account is only persisted when the ambient
  /// SaveChanges runs.
  /// </summary>
  Task<Result<LoyaltyAccount>> GetOrCreateAccountAsync(Guid studentId);

  /// <summary>Reads the account without tracking, or null when the student has none yet.</summary>
  Task<LoyaltyAccount?> GetAccountAsync(Guid studentId);

  /// <summary>
  /// Appends a ledger entry. Fails with <c>LoyaltyTransactionConflict</c> when an entry with the
  /// same (ReferenceType, ReferenceId, TransactionType) already exists — the idempotency guard
  /// against duplicated handler retries or redelivered events. Staged in the change tracker; the
  /// unique-constraint violation surfaces when the ambient SaveChanges runs.
  /// </summary>
  Task<Result> AddTransactionAsync(LoyaltyTransaction transaction);

  /// <summary>True when a ledger entry with this idempotency key already exists.</summary>
  Task<bool> TransactionExistsAsync(string referenceType, Guid referenceId, LoyaltyTransactionType transactionType);

  /// <summary>Recent ledger entries for a student, newest first, bounded by <paramref name="limit"/>.</summary>
  Task<IReadOnlyList<LoyaltyTransaction>> GetRecentTransactionsAsync(Guid studentId, int limit);
}
