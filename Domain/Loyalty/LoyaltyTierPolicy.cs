namespace dotnet_campus_canteen.Domain.Loyalty;

/// <summary>
/// Pure tier math: maps lifetime earned points to a <see cref="LoyaltyTier"/>, its earning
/// multiplier, and the next-tier threshold. No I/O, no time, no randomness.
/// </summary>
public static class LoyaltyTierPolicy
{
  // Lower bounds (inclusive) for each tier, in lifetime earned points.
  public const long SilverThreshold = 1_000;
  public const long GoldThreshold = 2_500;

  public const decimal BronzeMultiplier = 1.0m;
  public const decimal SilverMultiplier = 1.2m;
  public const decimal GoldMultiplier = 1.5m;

  /// <summary>The tier a student is in for the given non-negative lifetime earned points.</summary>
  public static LoyaltyTier TierFor(long lifetimeEarnedPoints)
  {
    if (lifetimeEarnedPoints >= GoldThreshold)
    {
      return LoyaltyTier.Gold;
    }

    if (lifetimeEarnedPoints >= SilverThreshold)
    {
      return LoyaltyTier.Silver;
    }

    return LoyaltyTier.Bronze;
  }

  /// <summary>The base earning multiplier for a tier.</summary>
  public static decimal MultiplierFor(LoyaltyTier tier) => tier switch
  {
    LoyaltyTier.Gold => GoldMultiplier,
    LoyaltyTier.Silver => SilverMultiplier,
    _ => BronzeMultiplier,
  };

  /// <summary>
  /// The lifetime-points threshold at which the student reaches the next tier, or <c>null</c>
  /// when already at the top tier (Gold).
  /// </summary>
  public static long? NextTierThreshold(LoyaltyTier tier) => tier switch
  {
    LoyaltyTier.Bronze => SilverThreshold,
    LoyaltyTier.Silver => GoldThreshold,
    _ => null,
  };
}
