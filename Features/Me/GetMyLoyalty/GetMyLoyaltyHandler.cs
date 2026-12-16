using dotnet_campus_canteen.Domain.Accounts;
using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.Loyalty;
using dotnet_campus_canteen.Features.Common;
using dotnet_campus_canteen.Features.Loyalty;
using Microsoft.Extensions.Options;

namespace dotnet_campus_canteen.Features.Me.GetMyLoyalty;

/// <summary>
/// Read-only projection of the signed-in student's loyalty state: the account (balance, lifetime,
/// tier), the derived tier multiplier and next-tier threshold, the configured reward catalog, and a
/// bounded slice of recent ledger entries. The student is resolved from the token; a student with no
/// account yet gets a zero-balance Bronze snapshot (the account is created lazily on first earn/redeem).
/// </summary>
public class GetMyLoyaltyHandler : IQueryHandler<GetMyLoyaltyQuery, GetMyLoyaltyResponse>
{
  private const int RecentTransactionLimit = 20;

  private readonly IStudentAccountRepository _accountRepo;
  private readonly ILoyaltyRepository _loyaltyRepo;
  private readonly LoyaltyRewardsOptions _rewards;
  private readonly ILogger<GetMyLoyaltyHandler> _logger;

  public GetMyLoyaltyHandler(
      IStudentAccountRepository accountRepo,
      ILoyaltyRepository loyaltyRepo,
      IOptionsSnapshot<LoyaltyRewardsOptions> rewards,
      ILogger<GetMyLoyaltyHandler> logger)
  {
    _accountRepo = accountRepo;
    _loyaltyRepo = loyaltyRepo;
    _rewards = rewards.Value;
    _logger = logger;
  }

  public async Task<Result<GetMyLoyaltyResponse>> HandleAsync(GetMyLoyaltyQuery query)
  {
    var studentId = await _accountRepo.ResolveStudentIdAsync(query.UserId);
    if (studentId.IsFailure)
    {
      _logger.LogWarning("Cannot read loyalty for the current account: {Message}", studentId.Error!.Message);
      return Result.Failure<GetMyLoyaltyResponse>(studentId.Error!);
    }

    var account = await _loyaltyRepo.GetAccountAsync(studentId.Value);

    var balance = account?.PointsBalance ?? 0;
    var lifetime = account?.LifetimeEarnedPoints ?? 0;
    var reset = account?.MultiplierResetActive ?? false;
    var tier = LoyaltyTierPolicy.TierFor(lifetime);
    var effectiveMultiplier = reset ? 1.0m : LoyaltyTierPolicy.MultiplierFor(tier);

    var transactions = account is null
      ? []
      : await _loyaltyRepo.GetRecentTransactionsAsync(studentId.Value, RecentTransactionLimit);

    var rewardDtos = _rewards.GetCatalog()
      .Select(r => new LoyaltyRewardDto(r.Code, r.CostPoints, r.DiscountRon))
      .ToList();

    var transactionDtos = transactions
      .Select(t => new LoyaltyTransactionDto(t.Id, t.TransactionType, t.PointsDelta, t.Description, t.CreatedAtUtc))
      .ToList();

    return Result.Success(new GetMyLoyaltyResponse(
      balance,
      lifetime,
      tier,
      effectiveMultiplier,
      LoyaltyTierPolicy.NextTierThreshold(tier),
      reset,
      rewardDtos,
      transactionDtos));
  }
}
