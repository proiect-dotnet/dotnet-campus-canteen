using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.Loyalty;
using dotnet_campus_canteen.Domain.Offers;
using dotnet_campus_canteen.Domain.Orders;

namespace dotnet_campus_canteen.Features.Loyalty;

/// <summary>
/// The single choke point for every loyalty mutation. Composes the pure Wave 1 policies with the
/// repository and writes the account change + ledger entry into the CALLER's ambient transaction
/// (the IUnitOfWork that already wraps order creation / status transitions) — it never opens its
/// own transaction or saves, so the point change commits atomically with the order change.
///
/// <para>
/// Idempotency: every method keys off (ReferenceType, ReferenceId, TransactionType). If that entry
/// already exists, the method returns success without touching the account, so a duplicated
/// pickup/cancel/noshow event or a handler retry can never double-award or double-refund. The
/// unique index is the hard guarantee behind the pre-check.
/// </para>
/// </summary>
public sealed class LoyaltyService
{
  public const string OrderReference = "Order";
  public const string OfferClaimReference = "OfferClaim";

  private readonly ILoyaltyRepository _repo;
  private readonly TimeProvider _timeProvider;
  private readonly ILogger<LoyaltyService> _logger;

  public LoyaltyService(
    ILoyaltyRepository repo,
    TimeProvider timeProvider,
    ILogger<LoyaltyService> logger)
  {
    _repo = repo;
    _timeProvider = timeProvider;
    _logger = logger;
  }

  /// <summary>
  /// Debits points for a reward redeemed at checkout. Validates affordability via the redeem policy,
  /// debits the tracked account, and stages a Redeemed ledger entry keyed on the order. Returns the
  /// redeemed point count on success. The caller has the account tracked by the ambient context.
  /// </summary>
  public async Task<Result<long>> RedeemAsync(LoyaltyAccount account, LoyaltyReward reward, Guid orderId)
  {
    ArgumentNullException.ThrowIfNull(account);
    ArgumentNullException.ThrowIfNull(reward);

    var redeem = account.Redeem(reward.CostPoints, OrderReference, orderId, $"Redeemed {reward.Code}", _timeProvider.GetUtcNow());
    if (redeem.IsFailure)
    {
      return Result.Failure<long>(redeem.Error!);
    }

    var add = await _repo.AddTransactionAsync(redeem.Value);
    if (add.IsFailure)
    {
      return Result.Failure<long>(add.Error!);
    }

    return Result.Success(reward.CostPoints);
  }

  /// <summary>
  /// Credits points earned when an order is picked up, on the order's FinalTotal (net of any loyalty
  /// discount). Idempotent on (Order, orderId, Earned): a re-run returns success without re-crediting.
  /// </summary>
  public async Task<Result> AwardForOrderAsync(Order order)
  {
    ArgumentNullException.ThrowIfNull(order);
    return await AwardAsync(order.StudentId, OrderReference, order.Id, order.FinalTotal, isOfferPickup: false, $"Pickup for order {order.Id}");
  }

  /// <summary>
  /// Credits points earned when a claimed last-minute offer is picked up, on the discounted price
  /// paid, with the food-waste bonus multiplier. Idempotent on (OfferClaim, claimId, Earned).
  /// </summary>
  public async Task<Result> AwardForOfferAsync(OfferClaim claim)
  {
    ArgumentNullException.ThrowIfNull(claim);
    var paid = claim.OfferPrice * claim.Quantity;
    return await AwardAsync(claim.ClaimedByStudentId, OfferClaimReference, claim.Id, paid, isOfferPickup: true, $"Offer pickup for claim {claim.Id}");
  }

  /// <summary>
  /// Refunds the points a cancelled order redeemed. No-op success when the order redeemed nothing.
  /// Idempotent on (Order, orderId, Refunded).
  /// </summary>
  public async Task<Result> RefundAsync(Order order)
  {
    ArgumentNullException.ThrowIfNull(order);

    if (order.RedeemedPoints is not > 0)
    {
      return Result.Success();
    }

    var points = order.RedeemedPoints.Value;

    if (await _repo.TransactionExistsAsync(OrderReference, order.Id, LoyaltyTransactionType.Refunded))
    {
      _logger.LogInformation("Refund for order {OrderId} already applied; skipping (idempotent).", order.Id);
      return Result.Success();
    }

    var accountResult = await _repo.GetOrCreateAccountAsync(order.StudentId);
    if (accountResult.IsFailure)
    {
      return Result.Failure(accountResult.Error!);
    }

    var refund = accountResult.Value.Refund(points, OrderReference, order.Id, $"Refund for cancelled order {order.Id}", _timeProvider.GetUtcNow());
    if (refund.IsFailure)
    {
      return Result.Failure(refund.Error!);
    }

    var add = await _repo.AddTransactionAsync(refund.Value);
    if (add.IsFailure && add.Error!.Code == "LoyaltyTransactionConflict")
    {
      // A concurrent refund beat us between the pre-check and here; the other write already restored
      // the points, so treat as success and do not persist our duplicate account change.
      return Result.Success();
    }

    return add;
  }

  /// <summary>
  /// Applies the NoShow consequence: redeemed points are forfeited (no refund) and the account's
  /// earning multiplier is reset to 1.0x until the next successful earn. Idempotent: the reset is
  /// set-once and no ledger entry is written (a NoShow neither credits nor debits points).
  /// </summary>
  public async Task<Result> ForfeitAndResetAsync(Order order)
  {
    ArgumentNullException.ThrowIfNull(order);

    var accountResult = await _repo.GetOrCreateAccountAsync(order.StudentId);
    if (accountResult.IsFailure)
    {
      return Result.Failure(accountResult.Error!);
    }

    // No ledger entry and no point change: the redeemed points are simply not refunded, and the
    // reset flag is idempotent (setting it twice is harmless).
    accountResult.Value.ApplyNoShow();
    return Result.Success();
  }

  private async Task<Result> AwardAsync(
    Guid studentId,
    string referenceType,
    Guid referenceId,
    decimal netPaidRon,
    bool isOfferPickup,
    string description)
  {
    if (await _repo.TransactionExistsAsync(referenceType, referenceId, LoyaltyTransactionType.Earned))
    {
      _logger.LogInformation("Earn for {ReferenceType} {ReferenceId} already applied; skipping (idempotent).", referenceType, referenceId);
      return Result.Success();
    }

    var accountResult = await _repo.GetOrCreateAccountAsync(studentId);
    if (accountResult.IsFailure)
    {
      return Result.Failure(accountResult.Error!);
    }

    var account = accountResult.Value;
    var points = LoyaltyEarnPolicy.ComputeEarnedPoints(netPaidRon, account.Tier, isOfferPickup, account.MultiplierResetActive);
    if (points <= 0)
    {
      // Nothing to award (e.g. a fully-discounted order). Still clear the reset flag so a free order
      // doesn't permanently pin the multiplier; a pickup is a "successful completion" either way.
      if (account.MultiplierResetActive)
      {
        account.ClearMultiplierReset();
      }

      return Result.Success();
    }

    var earn = account.Earn(points, referenceType, referenceId, description, _timeProvider.GetUtcNow());
    if (earn.IsFailure)
    {
      return Result.Failure(earn.Error!);
    }

    var add = await _repo.AddTransactionAsync(earn.Value);
    if (add.IsFailure && add.Error!.Code == "LoyaltyTransactionConflict")
    {
      // A concurrent award beat us; the points were already credited by the winner. Treat as success.
      return Result.Success();
    }

    return add;
  }
}
