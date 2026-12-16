namespace dotnet_campus_canteen.Domain.Loyalty;

/// <summary>
/// Pure earning math. Points are earned only on a picked-up order (or a picked-up last-minute
/// offer claim); this policy just computes "how many" given the net amount actually paid and
/// the student's current tier/multiplier state. No I/O, no time, no randomness.
/// </summary>
public static class LoyaltyEarnPolicy
{
  /// <summary>Base points awarded per 1 RON actually paid, before any multiplier.</summary>
  public const int BasePointsPerRon = 10;

  /// <summary>Multiplier applied to a picked-up last-minute offer claim (food-waste bonus).</summary>
  public const decimal OfferPickupMultiplier = 2.0m;

  /// <summary>
  /// Points earned for a pickup.
  /// <paramref name="netPaidRon"/> is the net amount paid in RON (order FinalTotal, or the
  /// discounted price paid for an offer claim). <paramref name="isOfferPickup"/> selects the
  /// food-waste bonus, which does not stack with the tier multiplier — the effective multiplier
  /// is <c>Max(tierMultiplier, 2.0)</c>. <paramref name="multiplierResetActive"/> forces the
  /// effective multiplier to 1.0x (post-NoShow penalty) regardless of tier or offer bonus.
  /// Returns 0 for a net paid of zero or less. Never negative.
  /// </summary>
  public static long ComputeEarnedPoints(
    decimal netPaidRon,
    LoyaltyTier tier,
    bool isOfferPickup,
    bool multiplierResetActive)
  {
    if (netPaidRon <= 0m)
    {
      return 0;
    }

    var basePoints = (long)Math.Floor(netPaidRon * BasePointsPerRon);
    if (basePoints <= 0)
    {
      return 0;
    }

    var effectiveMultiplier = EffectiveMultiplier(tier, isOfferPickup, multiplierResetActive);
    var earned = (long)Math.Floor(basePoints * effectiveMultiplier);
    return earned < 0 ? 0 : earned;
  }

  /// <summary>
  /// The multiplier actually applied to the base points. A NoShow penalty (reset active) pins it
  /// to 1.0x; otherwise an offer pickup uses <c>Max(tierMultiplier, 2.0)</c> and a normal pickup
  /// uses the tier multiplier.
  /// </summary>
  public static decimal EffectiveMultiplier(
    LoyaltyTier tier,
    bool isOfferPickup,
    bool multiplierResetActive)
  {
    if (multiplierResetActive)
    {
      return 1.0m;
    }

    var tierMultiplier = LoyaltyTierPolicy.MultiplierFor(tier);
    return isOfferPickup ? Math.Max(tierMultiplier, OfferPickupMultiplier) : tierMultiplier;
  }
}
