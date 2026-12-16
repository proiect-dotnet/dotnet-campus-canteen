using dotnet_campus_canteen.Domain.Loyalty;

namespace dotnet_campus_canteen.Features.Me.GetMyLoyalty;

/// <summary>The signed-in student's loyalty snapshot: balance, tier progress, reward catalog, ledger.</summary>
public record GetMyLoyaltyResponse(
    long PointsBalance,
    long LifetimeEarnedPoints,
    LoyaltyTier Tier,
    decimal EffectiveMultiplier,
    long? NextTierThreshold,
    bool MultiplierResetActive,
    IReadOnlyList<LoyaltyRewardDto> Rewards,
    IReadOnlyList<LoyaltyTransactionDto> Transactions);

public record LoyaltyRewardDto(string Code, long CostPoints, decimal DiscountRon);

public record LoyaltyTransactionDto(
    Guid Id,
    LoyaltyTransactionType TransactionType,
    long PointsDelta,
    string? Description,
    DateTimeOffset CreatedAtUtc);
