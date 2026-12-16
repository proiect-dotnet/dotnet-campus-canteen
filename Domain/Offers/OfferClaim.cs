using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.MenuItems;

namespace dotnet_campus_canteen.Domain.Offers;

/// <summary>
/// A student's claim of a last-minute offer. The source order line is unique in storage, so two
/// students can never hold the same offer: the second INSERT is rejected by the unique index.
/// Claiming never touches stock (the ingredients were deducted when the original order was placed).
/// A claim now also links to the real <see cref="OrderId"/> created for the student, so the offer
/// behaves like any other order (payment gate, pickup code, "My Orders"); the claim row survives
/// only as the atomic dedup record that guarantees one claim per offer line.
/// </summary>
public class OfferClaim
{
  public Guid Id { get; init; }

  public Guid SourceOrderId { get; private set; }

  /// <summary>The source order line id, which is also the offer id.</summary>
  public Guid SourceLineId { get; private set; }

  public Guid MenuItemId { get; private set; }

  public int Quantity { get; private set; }

  public Guid ClaimedByStudentId { get; private set; }

  /// <summary>The real Order created when this offer was claimed. The offer is now a normal order.</summary>
  public Guid OrderId { get; private set; }

  public decimal OriginalPrice { get; private set; }

  public decimal OfferPrice { get; private set; }

  public Currency Currency { get; private set; }

  public DateTimeOffset ClaimedAt { get; private set; }

  public OfferClaimStatus Status { get; private set; }

  public DateTimeOffset? PickedUpAt { get; private set; }

  /// <summary>Optimistic-concurrency token, bumped by CampusCanteenDbContext on every update.</summary>
  public int Version { get; private set; }

  private OfferClaim()
  {
  }

  public static Result<OfferClaim> Create(Guid id, LastMinuteOffer offer, Guid studentId, Guid orderId, DateTimeOffset claimedAt)
  {
    if (offer is null)
    {
      return Result.Failure<OfferClaim>(new Error("InvalidOfferClaim", "Offer cannot be null"));
    }

    if (id == Guid.Empty)
    {
      return Result.Failure<OfferClaim>(new Error("InvalidOfferClaim", "Offer claim ID cannot be empty"));
    }

    if (orderId == Guid.Empty)
    {
      return Result.Failure<OfferClaim>(new Error("InvalidOfferClaim", "Offer claim OrderId cannot be empty"));
    }

    var claimable = LastMinuteOfferPolicy.EnsureClaimable(offer, studentId, claimedAt);
    if (claimable.IsFailure)
    {
      return Result.Failure<OfferClaim>(claimable.Error!);
    }

    return Result.Success(new OfferClaim
    {
      Id = id,
      SourceOrderId = offer.SourceOrderId,
      SourceLineId = offer.OfferId,
      MenuItemId = offer.MenuItemId,
      Quantity = offer.Quantity,
      ClaimedByStudentId = studentId,
      OrderId = orderId,
      OriginalPrice = offer.OriginalPrice.Value,
      OfferPrice = offer.OfferPrice.Value,
      Currency = offer.OfferPrice.Currency,
      ClaimedAt = claimedAt,
      Status = OfferClaimStatus.Reserved,
    });
  }

  public Result MarkPickedUp(DateTimeOffset pickedUpAt)
  {
    if (Status != OfferClaimStatus.Reserved)
    {
      return Result.Failure(new Error("OfferClaimPickupConflict", $"Offer claim {Id} was already picked up"));
    }

    Status = OfferClaimStatus.PickedUp;
    PickedUpAt = pickedUpAt;
    return Result.Success();
  }
}
