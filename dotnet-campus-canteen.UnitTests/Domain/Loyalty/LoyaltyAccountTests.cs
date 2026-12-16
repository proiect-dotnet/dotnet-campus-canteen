using dotnet_campus_canteen.Domain.Loyalty;
using FluentAssertions;
using FsCheck;
using FsCheck.Fluent;
using FsCheck.Xunit;

namespace dotnet_campus_canteen.Tests.Domain.Loyalty;

public sealed class LoyaltyAccountTests
{
  private static readonly DateTimeOffset Now = new(2026, 12, 16, 10, 0, 0, TimeSpan.Zero);

  private static LoyaltyAccount NewAccount() => LoyaltyAccount.Create(Guid.NewGuid()).Value;

  [Fact]
  public void Create_rejects_empty_student_id()
  {
    var result = LoyaltyAccount.Create(Guid.Empty);
    result.IsFailure.Should().BeTrue();
    result.Error!.Code.Should().Be("InvalidLoyaltyAccount");
  }

  [Fact]
  public void New_account_starts_at_zero_bronze()
  {
    var account = NewAccount();
    account.PointsBalance.Should().Be(0);
    account.LifetimeEarnedPoints.Should().Be(0);
    account.MultiplierResetActive.Should().BeFalse();
    account.Tier.Should().Be(LoyaltyTier.Bronze);
  }

  [Fact]
  public void Earn_increases_balance_and_lifetime()
  {
    var account = NewAccount();
    var tx = account.Earn(300, "Order", Guid.NewGuid(), "pickup", Now);

    tx.IsSuccess.Should().BeTrue();
    account.PointsBalance.Should().Be(300);
    account.LifetimeEarnedPoints.Should().Be(300);
    tx.Value.TransactionType.Should().Be(LoyaltyTransactionType.Earned);
    tx.Value.PointsDelta.Should().Be(300);
  }

  [Fact]
  public void Earn_rejects_non_positive_points()
  {
    var account = NewAccount();
    account.Earn(0, "Order", Guid.NewGuid(), null, Now).IsFailure.Should().BeTrue();
    account.Earn(-5, "Order", Guid.NewGuid(), null, Now).IsFailure.Should().BeTrue();
  }

  [Fact]
  public void Redeem_decreases_balance_only_not_lifetime()
  {
    var account = NewAccount();
    account.Earn(300, "Order", Guid.NewGuid(), null, Now);

    var tx = account.Redeem(250, "Order", Guid.NewGuid(), "reward", Now);

    tx.IsSuccess.Should().BeTrue();
    account.PointsBalance.Should().Be(50);
    account.LifetimeEarnedPoints.Should().Be(300);
    tx.Value.PointsDelta.Should().Be(-250);
    tx.Value.TransactionType.Should().Be(LoyaltyTransactionType.Redeemed);
  }

  [Fact]
  public void Redeem_rejects_overdraw_and_leaves_balance_unchanged()
  {
    var account = NewAccount();
    account.Earn(100, "Order", Guid.NewGuid(), null, Now);

    var tx = account.Redeem(101, "Order", Guid.NewGuid(), null, Now);

    tx.IsFailure.Should().BeTrue();
    tx.Error!.Code.Should().Be("InsufficientPoints");
    account.PointsBalance.Should().Be(100);
  }

  [Fact]
  public void Refund_restores_balance_only()
  {
    var account = NewAccount();
    account.Earn(300, "Order", Guid.NewGuid(), null, Now);
    account.Redeem(250, "Order", Guid.NewGuid(), null, Now);

    var tx = account.Refund(250, "Order", Guid.NewGuid(), "cancel refund", Now);

    tx.IsSuccess.Should().BeTrue();
    account.PointsBalance.Should().Be(300);
    account.LifetimeEarnedPoints.Should().Be(300);
    tx.Value.PointsDelta.Should().Be(250);
    tx.Value.TransactionType.Should().Be(LoyaltyTransactionType.Refunded);
  }

  [Fact]
  public void ApplyNoShow_sets_reset_flag_without_changing_points()
  {
    var account = NewAccount();
    account.Earn(300, "Order", Guid.NewGuid(), null, Now);

    account.ApplyNoShow();

    account.MultiplierResetActive.Should().BeTrue();
    account.PointsBalance.Should().Be(300);
    account.LifetimeEarnedPoints.Should().Be(300);
  }

  [Fact]
  public void Next_earn_after_noshow_clears_reset_flag()
  {
    var account = NewAccount();
    account.ApplyNoShow();
    account.MultiplierResetActive.Should().BeTrue();

    account.Earn(100, "Order", Guid.NewGuid(), null, Now);

    account.MultiplierResetActive.Should().BeFalse();
  }

  [Fact]
  public void Mutators_reject_invalid_reference()
  {
    var account = NewAccount();
    account.Earn(10, "", Guid.NewGuid(), null, Now).Error!.Code.Should().Be("InvalidLoyaltyReference");
    account.Earn(10, "Order", Guid.Empty, null, Now).Error!.Code.Should().Be("InvalidLoyaltyReference");
  }

  // --- Property: across random operation sequences, balance >= 0 and lifetime is monotonic. ---

  private enum Op { Earn, Redeem, Refund, NoShow }

  private static Arbitrary<(Op op, int amount)[]> OperationSequences()
  {
    var opGen = Gen.Elements(Op.Earn, Op.Redeem, Op.Refund, Op.NoShow);
    var amountGen = Gen.Choose(0, 500);
    var stepGen = opGen.SelectMany(op => amountGen.Select(a => (op, a)));
    return Gen.ListOf(stepGen).Select(l => l.ToArray()).ToArbitrary();
  }

  [Property]
  public Property Balance_never_negative_and_lifetime_monotonic_across_sequences()
  {
    return Prop.ForAll(OperationSequences(), steps =>
    {
      var account = NewAccount();
      long previousLifetime = 0;

      foreach (var (op, amount) in steps)
      {
        switch (op)
        {
          case Op.Earn:
            account.Earn(amount, "Order", Guid.NewGuid(), null, Now);
            break;
          case Op.Redeem:
            account.Redeem(amount, "Order", Guid.NewGuid(), null, Now);
            break;
          case Op.Refund:
            account.Refund(amount, "Order", Guid.NewGuid(), null, Now);
            break;
          case Op.NoShow:
            account.ApplyNoShow();
            break;
        }

        if (account.PointsBalance < 0)
        {
          return false;
        }

        if (account.LifetimeEarnedPoints < previousLifetime)
        {
          return false;
        }

        previousLifetime = account.LifetimeEarnedPoints;
      }

      return true;
    });
  }
}
