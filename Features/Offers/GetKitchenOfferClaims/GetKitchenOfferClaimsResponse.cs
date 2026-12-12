using dotnet_campus_canteen.Domain.MenuItems;

namespace dotnet_campus_canteen.Features.Offers.GetKitchenOfferClaims;

/// <summary>A reserved offer that waits at the counter; for the kitchen it is an order ready for pickup.</summary>
public record GetKitchenOfferClaimsResponse(
  Guid ClaimId,
  Guid SourceOrderId,
  Guid MenuItemId,
  string MenuItemName,
  int Quantity,
  decimal OfferPrice,
  Currency Currency,
  Guid StudentId,
  string StudentName,
  DateTimeOffset ClaimedAt);
