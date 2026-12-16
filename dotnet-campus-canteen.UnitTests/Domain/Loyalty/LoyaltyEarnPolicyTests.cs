using dotnet_campus_canteen.Domain.Loyalty;
using FluentAssertions;
using FsCheck;
using FsCheck.Fluent;
using FsCheck.Xunit;

namespace dotnet_campus_canteen.Tests.Domain.Loyalty;

public sealed class LoyaltyEarnPolicyTests
{
  [Fact]
  public void Base_rate_is_10_points_per_ron_at_bronze()
  {
    // 20 RON * 10 = 200 base, Bronze 1.0x.
    LoyaltyEarnPolicy.ComputeEarnedPoints(20m, LoyaltyTier.Bronze, isOfferPickup: false, multiplierResetActive: false)
      .Should().Be(200);
  }

  [Theory]
  [InlineData(LoyaltyTier.Bronze, 200)]   // 200 * 1.0
  [InlineData(LoyaltyTier.Silver, 240)]   // 200 * 1.2
  [InlineData(LoyaltyTier.Gold, 300)]     // 200 * 1.5
  public void Tier_multiplier_is_applied(LoyaltyTier tier, long expected)
  {
    LoyaltyEarnPolicy.ComputeEarnedPoints(20m, tier, isOfferPickup: false, multiplierResetActive: false)
      .Should().Be(expected);
  }

  [Fact]
  public void Offer_pickup_uses_max_of_tier_and_two_and_does_not_stack()
  {
    // Silver tier (1.2x) offer pickup -> Max(1.2, 2.0) = 2.0x, not 1.2*2.0.
    // 10 RON * 10 = 100 base * 2.0 = 200.
    LoyaltyEarnPolicy.ComputeEarnedPoints(10m, LoyaltyTier.Silver, isOfferPickup: true, multiplierResetActive: false)
      .Should().Be(200);
  }

  [Fact]
  public void Offer_pickup_keeps_gold_multiplier_when_higher_than_two()
  {
    // Gold tier (1.5x) < 2.0, so offer bonus wins: Max(1.5, 2.0) = 2.0x.
    LoyaltyEarnPolicy.ComputeEarnedPoints(10m, LoyaltyTier.Gold, isOfferPickup: true, multiplierResetActive: false)
      .Should().Be(200);
  }

  [Fact]
  public void Reset_forces_one_x_multiplier_regardless_of_tier_or_offer()
  {
    LoyaltyEarnPolicy.ComputeEarnedPoints(20m, LoyaltyTier.Gold, isOfferPickup: true, multiplierResetActive: true)
      .Should().Be(200); // 200 base * 1.0
  }

  [Theory]
  [InlineData(0)]
  [InlineData(-5)]
  public void Zero_or_negative_net_paid_earns_nothing(decimal netPaid)
  {
    LoyaltyEarnPolicy.ComputeEarnedPoints(netPaid, LoyaltyTier.Gold, isOfferPickup: true, multiplierResetActive: false)
      .Should().Be(0);
  }

  [Fact]
  public void Base_points_floor_sub_ron_amounts()
  {
    // 0.09 RON * 10 = 0.9 -> floor 0 base points -> 0 earned.
    LoyaltyEarnPolicy.ComputeEarnedPoints(0.09m, LoyaltyTier.Gold, isOfferPickup: false, multiplierResetActive: false)
      .Should().Be(0);
  }

  private static Arbitrary<decimal> NetPaidRon() =>
    Gen.Choose(0, 100_00).Select(cents => cents / 100m).ToArbitrary();

  private static Arbitrary<LoyaltyTier> AnyTier() =>
    Gen.Elements(LoyaltyTier.Bronze, LoyaltyTier.Silver, LoyaltyTier.Gold).ToArbitrary();

  [Property]
  public Property Earned_points_are_never_negative()
  {
    return Prop.ForAll(NetPaidRon(), AnyTier(), (net, tier) =>
    {
      var normal = LoyaltyEarnPolicy.ComputeEarnedPoints(net, tier, false, false);
      var offer = LoyaltyEarnPolicy.ComputeEarnedPoints(net, tier, true, false);
      var reset = LoyaltyEarnPolicy.ComputeEarnedPoints(net, tier, true, true);
      return normal >= 0 && offer >= 0 && reset >= 0;
    });
  }

  [Property]
  public Property Earned_points_are_monotonic_non_decreasing_in_net_paid()
  {
    return Prop.ForAll(NetPaidRon(), NetPaidRon(), AnyTier(), (a, b, tier) =>
    {
      var (lo, hi) = a <= b ? (a, b) : (b, a);
      var earnedLo = LoyaltyEarnPolicy.ComputeEarnedPoints(lo, tier, false, false);
      var earnedHi = LoyaltyEarnPolicy.ComputeEarnedPoints(hi, tier, false, false);
      return earnedHi >= earnedLo;
    });
  }

  private static Arbitrary<bool> AnyBool() =>
    Gen.Elements(true, false).ToArbitrary();

  [Property]
  public Property Reset_never_earns_more_than_the_unreset_result()
  {
    return Prop.ForAll(NetPaidRon(), AnyTier(), AnyBool(), (net, tier, isOffer) =>
    {
      var resetEarned = LoyaltyEarnPolicy.ComputeEarnedPoints(net, tier, isOffer, true);
      var normalEarned = LoyaltyEarnPolicy.ComputeEarnedPoints(net, tier, isOffer, false);
      return resetEarned <= normalEarned;
    });
  }
}
