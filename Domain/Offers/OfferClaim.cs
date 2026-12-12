using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.MenuItems;

namespace dotnet_campus_canteen.Domain.Offers;

/// <summary>
/// A student's reservation of a last-minute offer. The source order line is unique in storage,
/// so two students can never hold the same offer. Claiming never touches stock: the ingredients
/// were deducted when the original order was placed.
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

  public static Result<OfferClaim> Create(Guid id, LastMinuteOffer offer, Guid studentId, DateTimeOffset claimedAt)
  {
    if (offer is null)
    {
      return Result.Failure<OfferClaim>(new Error("InvalidOfferClaim", "Offer cannot be null"));
    }

    if (id == Guid.Empty)
    {
      return Result.Failure<OfferClaim>(new Error("InvalidOfferClaim", "Offer claim ID cannot be empty"));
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
