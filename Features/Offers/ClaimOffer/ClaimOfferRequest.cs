namespace dotnet_campus_canteen.Features.Offers.ClaimOffer;

/// <summary>Optional body. Same allergen acknowledgement as when placing an order.</summary>
public record ClaimOfferRequest(bool AcknowledgeAllergens = false);
