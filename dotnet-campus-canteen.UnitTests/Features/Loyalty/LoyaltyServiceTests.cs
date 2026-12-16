using dotnet_campus_canteen.Domain.Ingredients;
using dotnet_campus_canteen.Domain.Loyalty;
using dotnet_campus_canteen.Domain.MenuItems;
using dotnet_campus_canteen.Domain.Offers;
using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Features.Loyalty;
using dotnet_campus_canteen.Tests.TestDoubles;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;

namespace dotnet_campus_canteen.Tests.Features.Loyalty;

public sealed class LoyaltyServiceTests
{
  private static readonly DateTimeOffset Now = new(2026, 12, 16, 11, 0, 0, TimeSpan.Zero);
  private readonly FakeTimeProvider _clock = new(Now);

  private LoyaltyService NewService(FakeLoyaltyRepository repo) =>
    new(repo, _clock, NullLogger<LoyaltyService>.Instance);

  private static Order PickedUpOrder(Guid studentId, decimal unitPrice, int quantity = 1, (string Code, long Points, decimal Discount)? redemption = null)
  {
    var line = OrderLine.Create(Guid.NewGuid(), Guid.NewGuid(), quantity, new Price(unitPrice, Currency.RON)).Value;
    var window = PickupWindow.Create(new DateTime(2026, 12, 16, 13, 0, 0), new DateTime(2026, 12, 16, 13, 15, 0)).Value;
    var order = Order.Create(Guid.NewGuid(), studentId, window, [line]).Value;
    if (redemption is { } r)
    {
      order.ApplyLoyaltyRedemption(r.Code, r.Points, r.Discount);
    }

    order.MarkPickedUp();
    return order;
  }

  [Fact]
  public async Task AwardForOrder_credits_floor_of_net_times_rate_times_multiplier()
  {
    // Bronze (1.0x), 20 RON net -> 200 points.
    var studentId = Guid.NewGuid();
    var repo = new FakeLoyaltyRepository();
    var order = PickedUpOrder(studentId, 20m);

    var result = await NewService(repo).AwardForOrderAsync(order);

    result.IsSuccess.Should().BeTrue();
    repo.Accounts.Single().PointsBalance.Should().Be(200);
    repo.Transactions.Single().TransactionType.Should().Be(LoyaltyTransactionType.Earned);
  }

  [Fact]
  public async Task AwardForOrder_uses_FinalTotal_not_subtotal_when_order_redeemed()
  {
    // Subtotal 25 RON, 10 RON discount -> FinalTotal 15 RON -> 150 points at Bronze.
    var studentId = Guid.NewGuid();
    var repo = new FakeLoyaltyRepository();
    var order = PickedUpOrder(studentId, 25m, redemption: ("REWARD_10RON", 500, 10m));

    await NewService(repo).AwardForOrderAsync(order);

    repo.Accounts.Single().PointsBalance.Should().Be(150);
  }

  [Fact]
  public async Task AwardForOrder_is_idempotent_second_call_is_noop_success()
  {
    var studentId = Guid.NewGuid();
    var repo = new FakeLoyaltyRepository();
    var order = PickedUpOrder(studentId, 20m);
    var service = NewService(repo);

    (await service.AwardForOrderAsync(order)).IsSuccess.Should().BeTrue();
    (await service.AwardForOrderAsync(order)).IsSuccess.Should().BeTrue();

    repo.Transactions.Should().ContainSingle();
    repo.Accounts.Single().PointsBalance.Should().Be(200);
  }

  [Fact]
  public async Task AwardForOffer_uses_max_two_x_multiplier_on_discounted_price()
  {
    // Bronze offer pickup: Max(1.0, 2.0) = 2.0x on 8 RON paid (2 x 4) -> 160 points.
    var studentId = Guid.NewGuid();
    var repo = new FakeLoyaltyRepository();
    var offer = new LastMinuteOffer(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), 2,
      Array.Empty<Ingredient>(), new Price(8m, Currency.RON), new Price(4m, Currency.RON), Now.AddMinutes(-10), Now.AddMinutes(50));
    var claim = OfferClaim.Create(Guid.NewGuid(), offer, studentId, Guid.NewGuid(), Now).Value;
    claim.MarkPickedUp(Now);

    await NewService(repo).AwardForOfferAsync(claim);

    repo.Accounts.Single().PointsBalance.Should().Be(160);
  }

  [Fact]
  public async Task Redeem_debits_account_and_records_negative_ledger_entry()
  {
    var studentId = Guid.NewGuid();
    var repo = new FakeLoyaltyRepository();
    var account = repo.Seed(studentId, balance: 500);
    var orderId = Guid.NewGuid();

    var result = await NewService(repo).RedeemAsync(account, new LoyaltyReward("REWARD_10RON", 500, 10m), orderId);

    result.IsSuccess.Should().BeTrue();
    result.Value.Should().Be(500);
    account.PointsBalance.Should().Be(0);
    repo.Transactions.Single(t => t.TransactionType == LoyaltyTransactionType.Redeemed).PointsDelta.Should().Be(-500);
  }

  [Fact]
  public async Task Redeem_fails_when_balance_insufficient()
  {
    var studentId = Guid.NewGuid();
    var repo = new FakeLoyaltyRepository();
    var account = repo.Seed(studentId, balance: 499);

    var result = await NewService(repo).RedeemAsync(account, new LoyaltyReward("REWARD_10RON", 500, 10m), Guid.NewGuid());

    result.IsFailure.Should().BeTrue();
    result.Error!.Code.Should().Be("InsufficientPoints");
    account.PointsBalance.Should().Be(499);
  }

  [Fact]
  public async Task Refund_restores_redeemed_points_once()
  {
    var studentId = Guid.NewGuid();
    var orderId = Guid.NewGuid();
    var repo = new FakeLoyaltyRepository();
    repo.Seed(studentId, balance: 0);
    var order = PickedUpOrder(studentId, 25m, redemption: ("REWARD_10RON", 500, 10m));
    // Re-create with the same student but cancellable status: use a fresh order carrying redemption.
    var line = OrderLine.Create(Guid.NewGuid(), Guid.NewGuid(), 1, new Price(25m, Currency.RON)).Value;
    var window = PickupWindow.Create(new DateTime(2026, 12, 16, 13, 0, 0), new DateTime(2026, 12, 16, 13, 15, 0)).Value;
    var cancelled = Order.Create(Guid.NewGuid(), studentId, window, [line]).Value;
    cancelled.ApplyLoyaltyRedemption("REWARD_10RON", 500, 10m);

    var service = NewService(repo);
    (await service.RefundAsync(cancelled)).IsSuccess.Should().BeTrue();
    (await service.RefundAsync(cancelled)).IsSuccess.Should().BeTrue(); // idempotent

    repo.Accounts.Single(a => a.StudentId == studentId).PointsBalance.Should().Be(500);
    repo.Transactions.Count(t => t.TransactionType == LoyaltyTransactionType.Refunded).Should().Be(1);
  }

  [Fact]
  public async Task Refund_is_noop_when_order_redeemed_nothing()
  {
    var studentId = Guid.NewGuid();
    var repo = new FakeLoyaltyRepository();
    var line = OrderLine.Create(Guid.NewGuid(), Guid.NewGuid(), 1, new Price(25m, Currency.RON)).Value;
    var window = PickupWindow.Create(new DateTime(2026, 12, 16, 13, 0, 0), new DateTime(2026, 12, 16, 13, 15, 0)).Value;
    var order = Order.Create(Guid.NewGuid(), studentId, window, [line]).Value;

    (await NewService(repo).RefundAsync(order)).IsSuccess.Should().BeTrue();
    repo.Transactions.Should().BeEmpty();
  }

  [Fact]
  public async Task ForfeitAndReset_sets_reset_flag_without_refunding()
  {
    var studentId = Guid.NewGuid();
    var repo = new FakeLoyaltyRepository();
    var account = repo.Seed(studentId, balance: 300);
    var line = OrderLine.Create(Guid.NewGuid(), Guid.NewGuid(), 1, new Price(25m, Currency.RON)).Value;
    var window = PickupWindow.Create(new DateTime(2026, 12, 16, 13, 0, 0), new DateTime(2026, 12, 16, 13, 15, 0)).Value;
    var order = Order.Create(Guid.NewGuid(), studentId, window, [line]).Value;
    order.ApplyLoyaltyRedemption("REWARD_5RON", 250, 5m);

    var result = await NewService(repo).ForfeitAndResetAsync(order);

    result.IsSuccess.Should().BeTrue();
    account.MultiplierResetActive.Should().BeTrue();
    account.PointsBalance.Should().Be(300); // not refunded
    repo.Transactions.Should().BeEmpty();
  }

  [Fact]
  public async Task Earn_after_noshow_reset_uses_one_x_then_clears()
  {
    // Gold-lifetime student hit by a NoShow earns at 1.0x on the next pickup, then normal after.
    var studentId = Guid.NewGuid();
    var repo = new FakeLoyaltyRepository();
    var account = repo.Seed(studentId, lifetime: 3000);
    account.ApplyNoShow();

    var order = PickedUpOrder(studentId, 20m);
    await NewService(repo).AwardForOrderAsync(order);

    // Reset consumed: 200 * 1.0 = 200 (not 300 at Gold).
    repo.Transactions.Single(t => t.TransactionType == LoyaltyTransactionType.Earned).PointsDelta.Should().Be(200);
    account.MultiplierResetActive.Should().BeFalse();
  }
}
