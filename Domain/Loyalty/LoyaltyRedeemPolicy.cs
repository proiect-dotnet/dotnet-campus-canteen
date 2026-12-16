using dotnet_campus_canteen.Domain.Common;

namespace dotnet_campus_canteen.Domain.Loyalty;

/// <summary>
/// Pure redemption math: validates that a reward can be applied given a balance and subtotal, and
/// computes the final total after the discount. No I/O, no time, no randomness. The caller is
/// responsible for the atomic point deduction; this policy only decides "is it allowed" and
/// "what does the student pay".
/// </summary>
public static class LoyaltyRedeemPolicy
{
  /// <summary>
  /// Checks that <paramref name="reward"/> is non-null, that the student can afford its point
  /// cost, and that the subtotal is sane. Returns a typed failure otherwise.
  /// </summary>
  public static Result Validate(LoyaltyReward? reward, long balance, decimal subtotalRon)
  {
    // "InvalidReward" (not "...NotFound"): a bad/unknown reward code is a client input error -> 400,
    // not a 404. ErrorExtensions maps any code ending in "NotFound" to 404, which we don't want here.
    if (reward is null)
    {
      return Result.Failure(new Error("InvalidRewardCode", "The requested reward does not exist."));
    }

    if (string.IsNullOrWhiteSpace(reward.Code))
    {
      return Result.Failure(new Error("InvalidRewardCode", "The requested reward does not exist."));
    }

    if (reward.CostPoints <= 0 || reward.DiscountRon <= 0m)
    {
      return Result.Failure(new Error("InvalidReward", $"Reward '{reward.Code}' is misconfigured."));
    }

    if (subtotalRon <= 0m)
    {
      return Result.Failure(new Error("InvalidRedemption", "Cannot redeem a reward on an empty order."));
    }

    if (balance < reward.CostPoints)
    {
      return Result.Failure(new Error(
        "InsufficientPoints",
        $"Not enough loyalty points to redeem '{reward.Code}'. Required: {reward.CostPoints}, available: {balance}."));
    }

    return Result.Success();
  }

  /// <summary>
  /// Final total after applying a discount, never below zero. A discount larger than the subtotal
  /// simply yields a final total of 0 (the student still spends the reward's full point cost).
  /// </summary>
  public static decimal ComputeFinalTotal(decimal subtotalRon, decimal discountRon)
  {
    var final = subtotalRon - discountRon;
    return final < 0m ? 0m : final;
  }
}
