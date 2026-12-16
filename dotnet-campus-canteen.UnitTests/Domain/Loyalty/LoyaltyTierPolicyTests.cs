using dotnet_campus_canteen.Domain.Loyalty;
using FluentAssertions;
using FsCheck;
using FsCheck.Fluent;
using FsCheck.Xunit;

namespace dotnet_campus_canteen.Tests.Domain.Loyalty;

public sealed class LoyaltyTierPolicyTests
{
  [Theory]
  [InlineData(0, LoyaltyTier.Bronze)]
  [InlineData(999, LoyaltyTier.Bronze)]
  [InlineData(1000, LoyaltyTier.Silver)]
  [InlineData(2499, LoyaltyTier.Silver)]
  [InlineData(2500, LoyaltyTier.Gold)]
  [InlineData(1_000_000, LoyaltyTier.Gold)]
  public void TierFor_maps_lifetime_points_to_tier_at_boundaries(long lifetime, LoyaltyTier expected)
  {
    LoyaltyTierPolicy.TierFor(lifetime).Should().Be(expected);
  }

  [Fact]
  public void MultiplierFor_returns_tier_multiplier()
  {
    LoyaltyTierPolicy.MultiplierFor(LoyaltyTier.Bronze).Should().Be(1.0m);
    LoyaltyTierPolicy.MultiplierFor(LoyaltyTier.Silver).Should().Be(1.2m);
    LoyaltyTierPolicy.MultiplierFor(LoyaltyTier.Gold).Should().Be(1.5m);
  }

  [Theory]
  [InlineData(LoyaltyTier.Bronze, 1000L)]
  [InlineData(LoyaltyTier.Silver, 2500L)]
  public void NextTierThreshold_returns_next_boundary(LoyaltyTier tier, long expected)
  {
    LoyaltyTierPolicy.NextTierThreshold(tier).Should().Be(expected);
  }

  [Fact]
  public void NextTierThreshold_is_null_for_top_tier()
  {
    LoyaltyTierPolicy.NextTierThreshold(LoyaltyTier.Gold).Should().BeNull();
  }

  private static Arbitrary<long> NonNegativeLifetime() =>
    Gen.Choose(0, 10_000).Select(i => (long)i).ToArbitrary();

  [Property]
  public Property Multiplier_is_monotonic_non_decreasing_in_lifetime_points()
  {
    return Prop.ForAll(NonNegativeLifetime(), NonNegativeLifetime(), (a, b) =>
    {
      var (lo, hi) = a <= b ? (a, b) : (b, a);
      var mLo = LoyaltyTierPolicy.MultiplierFor(LoyaltyTierPolicy.TierFor(lo));
      var mHi = LoyaltyTierPolicy.MultiplierFor(LoyaltyTierPolicy.TierFor(hi));
      return mHi >= mLo;
    });
  }

  [Property]
  public Property TierFor_agrees_with_threshold_constants(long lifetime)
  {
    var clamped = Math.Abs(lifetime % 10_000);
    var tier = LoyaltyTierPolicy.TierFor(clamped);
    var expected = clamped >= LoyaltyTierPolicy.GoldThreshold
      ? LoyaltyTier.Gold
      : clamped >= LoyaltyTierPolicy.SilverThreshold
        ? LoyaltyTier.Silver
        : LoyaltyTier.Bronze;
    return (tier == expected).ToProperty();
  }
}
