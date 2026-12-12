using dotnet_campus_canteen.Domain.MenuItems;
using dotnet_campus_canteen.Domain.Offers;

namespace dotnet_campus_canteen.Features.Offers;

/// <summary>A student's own reservation. The source order (another student's) is not exposed.</summary>
public record OfferClaimResponse(
  Guid ClaimId,
  Guid OfferId,
  Guid MenuItemId,
  string MenuItemName,
  int Quantity,
  decimal OriginalPrice,
  decimal OfferPrice,
  Currency Currency,
  OfferClaimStatus Status,
  DateTimeOffset ClaimedAt,
  DateTimeOffset? PickedUpAt);
