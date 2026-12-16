using dotnet_campus_canteen.Domain.Loyalty;

namespace dotnet_campus_canteen.Features.Loyalty;

/// <summary>
/// The redeemable reward catalog, bound from the <c>LoyaltyRewards</c> configuration section.
/// When the section is absent or empty the built-in defaults (5/10/20 RON) apply, so the feature
/// works out of the box. Codes are matched case-insensitively.
/// </summary>
public sealed class LoyaltyRewardsOptions
{
  public const string SectionName = "LoyaltyRewards";

  public List<LoyaltyRewardOption> Rewards { get; set; } = [];

  private static readonly IReadOnlyList<LoyaltyReward> Defaults =
  [
    new("REWARD_5RON", 250, 5m),
    new("REWARD_10RON", 500, 10m),
    new("REWARD_20RON", 1000, 20m),
  ];

  /// <summary>
  /// The effective catalog: configured rewards when present, otherwise the defaults. Misconfigured
  /// entries (blank code, non-positive cost/discount) are dropped so a bad config row cannot create
  /// an invalid reward.
  /// </summary>
  public IReadOnlyList<LoyaltyReward> GetCatalog()
  {
    if (Rewards.Count == 0)
    {
      return Defaults;
    }

    var catalog = Rewards
      .Where(r => !string.IsNullOrWhiteSpace(r.Code) && r.CostPoints > 0 && r.DiscountRon > 0m)
      .Select(r => new LoyaltyReward(r.Code!.Trim(), r.CostPoints, r.DiscountRon))
      .ToList();

    return catalog.Count > 0 ? catalog : Defaults;
  }

  /// <summary>Finds a reward by code (case-insensitive), or null when not in the catalog.</summary>
  public LoyaltyReward? Find(string? code)
  {
    if (string.IsNullOrWhiteSpace(code))
    {
      return null;
    }

    return GetCatalog().FirstOrDefault(r => string.Equals(r.Code, code.Trim(), StringComparison.OrdinalIgnoreCase));
  }
}

/// <summary>Raw config row, bound from <c>LoyaltyRewards:Rewards</c>.</summary>
public sealed class LoyaltyRewardOption
{
  public string? Code { get; set; }
  public long CostPoints { get; set; }
  public decimal DiscountRon { get; set; }
}
