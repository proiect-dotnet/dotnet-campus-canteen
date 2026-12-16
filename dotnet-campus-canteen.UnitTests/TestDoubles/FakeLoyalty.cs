using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.Loyalty;

namespace dotnet_campus_canteen.Tests.TestDoubles;

/// <summary>
/// In-memory loyalty persistence. Like the SQLite unique index, a second ledger entry with the same
/// (ReferenceType, ReferenceId, TransactionType) fails with LoyaltyTransactionConflict. Staged
/// writes are "committed" immediately (there is no ambient transaction in a unit test).
/// </summary>
public sealed class FakeLoyaltyRepository : ILoyaltyRepository
{
    public List<LoyaltyAccount> Accounts { get; } = [];
    public List<LoyaltyTransaction> Transactions { get; } = [];
    public Result? AddTransactionOverride { get; set; }

    public LoyaltyAccount Seed(Guid studentId, long balance = 0, long lifetime = 0)
    {
        var account = LoyaltyAccount.Create(studentId).Value;
        if (balance > 0)
        {
            account.Earn(balance, "Seed", Guid.NewGuid(), "seed", DateTimeOffset.UnixEpoch);
        }

        // Earn above set lifetime == balance; adjust lifetime independently if asked for more.
        if (lifetime > account.LifetimeEarnedPoints)
        {
            account.Earn(lifetime - account.LifetimeEarnedPoints, "Seed", Guid.NewGuid(), "seed-lifetime", DateTimeOffset.UnixEpoch);
        }

        Accounts.Add(account);
        return account;
    }

    public Task<Result<LoyaltyAccount>> GetOrCreateAccountAsync(Guid studentId)
    {
        var existing = Accounts.SingleOrDefault(a => a.StudentId == studentId);
        if (existing is not null)
        {
            return Task.FromResult(Result.Success(existing));
        }

        var created = LoyaltyAccount.Create(studentId);
        if (created.IsSuccess)
        {
            Accounts.Add(created.Value);
        }

        return Task.FromResult(created);
    }

    public Task<LoyaltyAccount?> GetAccountAsync(Guid studentId) =>
        Task.FromResult(Accounts.SingleOrDefault(a => a.StudentId == studentId));

    public Task<Result> AddTransactionAsync(LoyaltyTransaction transaction)
    {
        if (AddTransactionOverride is not null)
        {
            return Task.FromResult(AddTransactionOverride);
        }

        if (Transactions.Any(t => t.ReferenceType == transaction.ReferenceType
                                  && t.ReferenceId == transaction.ReferenceId
                                  && t.TransactionType == transaction.TransactionType))
        {
            return Task.FromResult(Result.Failure(new Error("LoyaltyTransactionConflict", "duplicate")));
        }

        Transactions.Add(transaction);
        return Task.FromResult(Result.Success());
    }

    public Task<bool> TransactionExistsAsync(string referenceType, Guid referenceId, LoyaltyTransactionType transactionType) =>
        Task.FromResult(Transactions.Any(t => t.ReferenceType == referenceType
                                              && t.ReferenceId == referenceId
                                              && t.TransactionType == transactionType));

    public Task<IReadOnlyList<LoyaltyTransaction>> GetRecentTransactionsAsync(Guid studentId, int limit)
    {
        var recent = Transactions
            .Where(t => t.StudentId == studentId)
            .OrderByDescending(t => t.CreatedAtUtc)
            .ThenByDescending(t => t.Id)
            .Take(Math.Clamp(limit, 1, 100))
            .ToList();
        return Task.FromResult<IReadOnlyList<LoyaltyTransaction>>(recent);
    }
}
