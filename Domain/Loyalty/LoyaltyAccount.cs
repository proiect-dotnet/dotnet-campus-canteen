using dotnet_campus_canteen.Domain.Common;

namespace dotnet_campus_canteen.Domain.Loyalty;

/// <summary>
/// A student's loyalty account (1:1 with <c>Student</c>, keyed by <see cref="StudentId"/>). Holds
/// the spendable <see cref="PointsBalance"/>, the lifetime-earned total that drives the tier, and
/// the post-NoShow <see cref="MultiplierResetActive"/> flag.
///
/// Each mutating method applies the change in-memory and returns the <see cref="LoyaltyTransaction"/>
/// the caller must append to the append-only ledger in the same transaction. The aggregate raises
/// no domain events. <see cref="Version"/> is an optimistic-concurrency token bumped by the
/// DbContext (never by the domain), mirroring <c>Order.Version</c>; it makes concurrent redemptions
/// safe without any locking.
/// </summary>
public sealed class LoyaltyAccount
{
  public Guid StudentId { get; private set; }

  public long PointsBalance { get; private set; }

  public long LifetimeEarnedPoints { get; private set; }

  public bool MultiplierResetActive { get; private set; }

  public int Version { get; private set; }

  // EF materialization constructor.
  private LoyaltyAccount()
  {
  }

  private LoyaltyAccount(Guid studentId)
  {
    StudentId = studentId;
  }

  /// <summary>Creates a fresh zero-balance Bronze account for a student (lazy creation).</summary>
  public static Result<LoyaltyAccount> Create(Guid studentId)
  {
    if (studentId == Guid.Empty)
    {
      return Result.Failure<LoyaltyAccount>(new Error("InvalidLoyaltyAccount", "StudentId cannot be empty."));
    }

    return Result.Success(new LoyaltyAccount(studentId));
  }

  /// <summary>The current tier, derived from lifetime earned points.</summary>
  public LoyaltyTier Tier => LoyaltyTierPolicy.TierFor(LifetimeEarnedPoints);

  /// <summary>
  /// Credits points earned at pickup. Increases both balance and lifetime total, and consumes the
  /// post-NoShow multiplier reset (the next successful earn clears it). A non-positive
  /// <paramref name="points"/> is rejected so the ledger never records a zero/negative "Earned".
  /// </summary>
  public Result<LoyaltyTransaction> Earn(
    long points,
    string referenceType,
    Guid referenceId,
    string? description,
    DateTimeOffset nowUtc)
  {
    var referenceCheck = ValidateReference(referenceType, referenceId);
    if (referenceCheck.IsFailure)
    {
      return Result.Failure<LoyaltyTransaction>(referenceCheck.Error!);
    }

    if (points <= 0)
    {
      return Result.Failure<LoyaltyTransaction>(
        new Error("InvalidLoyaltyEarn", $"Earned points must be positive. Provided: {points}."));
    }

    PointsBalance += points;
    LifetimeEarnedPoints += points;
    MultiplierResetActive = false;

    return Result.Success(new LoyaltyTransaction(
      Guid.NewGuid(), StudentId, referenceType, referenceId,
      LoyaltyTransactionType.Earned, points, description, nowUtc));
  }

  /// <summary>
  /// Debits points at checkout. Fails if the balance is insufficient so the balance can never go
  /// negative. Does not change the lifetime total (spending points never lowers the tier).
  /// </summary>
  public Result<LoyaltyTransaction> Redeem(
    long points,
    string referenceType,
    Guid referenceId,
    string? description,
    DateTimeOffset nowUtc)
  {
    var referenceCheck = ValidateReference(referenceType, referenceId);
    if (referenceCheck.IsFailure)
    {
      return Result.Failure<LoyaltyTransaction>(referenceCheck.Error!);
    }

    if (points <= 0)
    {
      return Result.Failure<LoyaltyTransaction>(
        new Error("InvalidLoyaltyRedeem", $"Redeemed points must be positive. Provided: {points}."));
    }

    if (PointsBalance < points)
    {
      return Result.Failure<LoyaltyTransaction>(new Error(
        "InsufficientPoints",
        $"Not enough loyalty points to redeem. Required: {points}, available: {PointsBalance}."));
    }

    PointsBalance -= points;

    return Result.Success(new LoyaltyTransaction(
      Guid.NewGuid(), StudentId, referenceType, referenceId,
      LoyaltyTransactionType.Redeemed, -points, description, nowUtc));
  }

  /// <summary>
  /// Credits previously redeemed points back when a redeemed order is cancelled before the cutoff.
  /// Restores balance only; the lifetime total was never changed by the redemption.
  /// </summary>
  public Result<LoyaltyTransaction> Refund(
    long points,
    string referenceType,
    Guid referenceId,
    string? description,
    DateTimeOffset nowUtc)
  {
    var referenceCheck = ValidateReference(referenceType, referenceId);
    if (referenceCheck.IsFailure)
    {
      return Result.Failure<LoyaltyTransaction>(referenceCheck.Error!);
    }

    if (points <= 0)
    {
      return Result.Failure<LoyaltyTransaction>(
        new Error("InvalidLoyaltyRefund", $"Refunded points must be positive. Provided: {points}."));
    }

    PointsBalance += points;

    return Result.Success(new LoyaltyTransaction(
      Guid.NewGuid(), StudentId, referenceType, referenceId,
      LoyaltyTransactionType.Refunded, points, description, nowUtc));
  }

  /// <summary>
  /// Applies the NoShow consequence: no points change, but the active earning multiplier is reset
  /// to 1.0x until the next successful earn. Never deducts existing points. This is a pure state
  /// change with no ledger entry (a NoShow neither credits nor debits points).
  /// </summary>
  public void ApplyNoShow()
  {
    MultiplierResetActive = true;
  }

  /// <summary>
  /// Clears the post-NoShow multiplier reset without earning points. Used when a pickup earns zero
  /// points (e.g. a fully-discounted order) but still counts as a successful completion, so the
  /// 1.0x penalty should not persist to the next order. A normal <see cref="Earn"/> clears it too.
  /// </summary>
  public void ClearMultiplierReset()
  {
    MultiplierResetActive = false;
  }

  private static Result ValidateReference(string referenceType, Guid referenceId)
  {
    if (string.IsNullOrWhiteSpace(referenceType))
    {
      return Result.Failure(new Error("InvalidLoyaltyReference", "ReferenceType cannot be empty."));
    }

    if (referenceId == Guid.Empty)
    {
      return Result.Failure(new Error("InvalidLoyaltyReference", "ReferenceId cannot be empty."));
    }

    return Result.Success();
  }
}
