using dotnet_campus_canteen.Domain.Offers;

namespace dotnet_campus_canteen.Features.Offers;

public static class OfferClaimMapping
{
  public const string UnknownName = "Unknown";

  public static OfferClaimResponse ToResponse(OfferClaim claim, string menuItemName) =>
    new(
      claim.Id,
      claim.SourceLineId,
      claim.MenuItemId,
      menuItemName,
      claim.Quantity,
      claim.OriginalPrice,
      claim.OfferPrice,
      claim.Currency,
      claim.Status,
      claim.ClaimedAt,
      claim.PickedUpAt);
}
