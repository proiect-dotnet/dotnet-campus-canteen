using dotnet_campus_canteen.Domain.Loyalty;
using FluentAssertions;
using FsCheck;
using FsCheck.Fluent;
using FsCheck.Xunit;

namespace dotnet_campus_canteen.Tests.Domain.Loyalty;

public sealed class LoyaltyRedeemPolicyTests
{
  private static readonly LoyaltyReward Reward10 = new("REWARD_10RON", 500, 10m);

  [Fact]
  public void Validate_succeeds_when_balance_covers_cost()
  {
    LoyaltyRedeemPolicy.Validate(Reward10, balance: 500, subtotalRon: 25m)
      .IsSuccess.Should().BeTrue();
  }

  [Fact]
  public void Validate_fails_with_insufficient_points()
  {
    var result = LoyaltyRedeemPolicy.Validate(Reward10, balance: 499, subtotalRon: 25m);
    result.IsFailure.Should().BeTrue();
    result.Error!.Code.Should().Be("InsufficientPoints");
  }

  [Fact]
  public void Validate_fails_with_invalid_reward_code_for_null()
  {
    var result = LoyaltyRedeemPolicy.Validate(null, balance: 10_000, subtotalRon: 25m);
    result.IsFailure.Should().BeTrue();
    result.Error!.Code.Should().Be("InvalidRewardCode");
  }

  [Fact]
  public void Validate_fails_on_empty_order()
  {
    var result = LoyaltyRedeemPolicy.Validate(Reward10, balance: 500, subtotalRon: 0m);
    result.IsFailure.Should().BeTrue();
    result.Error!.Code.Should().Be("InvalidRedemption");
  }

  [Fact]
  public void Validate_fails_on_misconfigured_reward()
  {
    var bad = new LoyaltyReward("BAD", 0, 0m);
    var result = LoyaltyRedeemPolicy.Validate(bad, balance: 500, subtotalRon: 25m);
    result.IsFailure.Should().BeTrue();
    result.Error!.Code.Should().Be("InvalidReward");
  }

  [Fact]
  public void ComputeFinalTotal_subtracts_discount()
  {
    LoyaltyRedeemPolicy.ComputeFinalTotal(25m, 10m).Should().Be(15m);
  }

  [Fact]
  public void ComputeFinalTotal_clamps_to_zero_when_discount_exceeds_subtotal()
  {
    LoyaltyRedeemPolicy.ComputeFinalTotal(15m, 20m).Should().Be(0m);
  }

  private static Arbitrary<decimal> NonNegativeRon() =>
    Gen.Choose(0, 100_00).Select(c => c / 100m).ToArbitrary();

  [Property]
  public Property FinalTotal_is_never_negative()
  {
    return Prop.ForAll(NonNegativeRon(), NonNegativeRon(), (subtotal, discount) =>
      LoyaltyRedeemPolicy.ComputeFinalTotal(subtotal, discount) >= 0m);
  }

  [Property]
  public Property FinalTotal_never_exceeds_subtotal()
  {
    return Prop.ForAll(NonNegativeRon(), NonNegativeRon(), (subtotal, discount) =>
      LoyaltyRedeemPolicy.ComputeFinalTotal(subtotal, discount) <= subtotal);
  }
}
