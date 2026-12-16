using dotnet_campus_canteen.Domain.Orders;

namespace dotnet_campus_canteen.Features.Offers.ClaimOffer;

/// <summary>
/// Claims a last-minute offer. The claim is turned into a real Order that goes through the same
/// payment gate as a normal order, so it carries a <see cref="PaymentMethod"/> (Cash=0, Card=1),
/// defaulting to cash to keep existing callers/tests working.
/// </summary>
public record ClaimOfferCommand(
    string UserId,
    Guid OfferId,
    bool AcknowledgeAllergens,
    PaymentMethod PaymentMethod = PaymentMethod.Cash);
