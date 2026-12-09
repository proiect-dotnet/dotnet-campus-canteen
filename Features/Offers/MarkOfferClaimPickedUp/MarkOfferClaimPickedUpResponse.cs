using dotnet_campus_canteen.Domain.Offers;

namespace dotnet_campus_canteen.Features.Offers.MarkOfferClaimPickedUp;

public record MarkOfferClaimPickedUpResponse(Guid Id, OfferClaimStatus Status, DateTimeOffset? PickedUpAt);
