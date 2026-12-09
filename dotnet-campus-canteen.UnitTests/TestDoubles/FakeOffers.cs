using dotnet_campus_canteen.Domain.Accounts;
using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.Offers;

namespace dotnet_campus_canteen.Tests.TestDoubles;

/// <summary>In-memory offer claims. Like the SQLite unique index, a second claim of the same source line fails.</summary>
public sealed class FakeOfferClaimRepository : IOfferClaimRepository
{
    public List<OfferClaim> Claims { get; } = [];
    public Result? AddResultOverride { get; set; }
    public Result UpdateResult { get; set; } = Result.Success();

    public Task<Result> AddAsync(OfferClaim claim)
    {
        if (AddResultOverride is not null)
        {
            return Task.FromResult(AddResultOverride);
        }

        if (Claims.Any(c => c.SourceLineId == claim.SourceLineId))
        {
            return Task.FromResult(Result.Failure(new Error("OfferClaimConflict", "This offer has already been claimed by another student")));
        }

        Claims.Add(claim);
        return Task.FromResult(Result.Success());
    }

    public Task<OfferClaim?> GetByIdAsync(Guid id) =>
        Task.FromResult(Claims.SingleOrDefault(c => c.Id == id));

    public Task<IReadOnlyList<OfferClaim>> GetBySourceOrderIdsAsync(IReadOnlyCollection<Guid> sourceOrderIds) =>
        Task.FromResult<IReadOnlyList<OfferClaim>>(Claims.Where(c => sourceOrderIds.Contains(c.SourceOrderId)).ToList());

    public Task<IReadOnlyList<OfferClaim>> GetByStudentIdAsync(Guid studentId) =>
        Task.FromResult<IReadOnlyList<OfferClaim>>(Claims.Where(c => c.ClaimedByStudentId == studentId).ToList());

    public Task<IReadOnlyList<OfferClaim>> GetByStatusAsync(OfferClaimStatus status) =>
        Task.FromResult<IReadOnlyList<OfferClaim>>(Claims.Where(c => c.Status == status).ToList());

    public Task<Result> UpdateAsync(OfferClaim claim) => Task.FromResult(UpdateResult);
}

public sealed class FakeStudentAccountRepository : IStudentAccountRepository
{
    public List<StudentAccount> Accounts { get; } = [];

    public void Link(string userId, Guid studentId) => Accounts.Add(StudentAccount.Create(userId, studentId).Value);

    public Task<StudentAccount?> GetByUserIdAsync(string userId) =>
        Task.FromResult(Accounts.SingleOrDefault(a => a.UserId == userId));

    public Task<Result> AddAsync(StudentAccount account)
    {
        Accounts.Add(account);
        return Task.FromResult(Result.Success());
    }
}
