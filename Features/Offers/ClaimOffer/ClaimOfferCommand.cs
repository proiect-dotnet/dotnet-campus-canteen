namespace dotnet_campus_canteen.Features.Offers.ClaimOffer;

public record ClaimOfferCommand(string UserId, Guid OfferId, bool AcknowledgeAllergens);
