using dotnet_campus_canteen.Domain.Orders;

namespace dotnet_campus_canteen.Features.Offers.ClaimOffer;

/// <summary>
/// Optional body. Same allergen acknowledgement as when placing an order. The PaymentMethod
/// travels as a numeric enum (Cash=0, Card=1) and defaults to cash, matching POST /api/v2/me/orders.
/// </summary>
public record ClaimOfferRequest(
    bool AcknowledgeAllergens = false,
    PaymentMethod PaymentMethod = PaymentMethod.Cash);
