namespace dotnet_campus_canteen.Domain.Loyalty;

/// <summary>
/// One append-only loyalty ledger entry. <see cref="ReferenceType"/>/<see cref="ReferenceId"/>
/// identify what caused the change ("Order"/"OfferClaim" + the entity id); together with
/// <see cref="TransactionType"/> they form the unique idempotency key, so a duplicated handler
/// retry or redelivered event can never post the same credit/debit twice.
/// <see cref="PointsDelta"/> is signed: positive for Earned/Refunded, negative for Redeemed.
/// </summary>
public sealed class LoyaltyTransaction
{
  public Guid Id { get; init; }

  public Guid StudentId { get; init; }

  public string ReferenceType { get; init; } = null!;

  public Guid ReferenceId { get; init; }

  public LoyaltyTransactionType TransactionType { get; init; }

  public long PointsDelta { get; init; }

  public string? Description { get; init; }

  public DateTimeOffset CreatedAtUtc { get; init; }

  // EF materialization constructor.
  private LoyaltyTransaction()
  {
  }

  internal LoyaltyTransaction(
    Guid id,
    Guid studentId,
    string referenceType,
    Guid referenceId,
    LoyaltyTransactionType transactionType,
    long pointsDelta,
    string? description,
    DateTimeOffset createdAtUtc)
  {
    Id = id;
    StudentId = studentId;
    ReferenceType = referenceType;
    ReferenceId = referenceId;
    TransactionType = transactionType;
    PointsDelta = pointsDelta;
    Description = description;
    CreatedAtUtc = createdAtUtc;
  }
}
