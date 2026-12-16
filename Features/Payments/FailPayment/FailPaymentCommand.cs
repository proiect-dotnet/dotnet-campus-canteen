namespace dotnet_campus_canteen.Features.Payments.FailPayment;

/// <summary>
/// Cancels a card order whose payment failed or expired and restocks the reserved ingredients.
/// <paramref name="Expired"/> distinguishes an expiry (payment intent timed out) from an
/// outright failure, which only affects how the payment row is marked (Canceled vs Failed).
/// <paramref name="ProviderReference"/> is optional and, when given, is checked against the
/// stored payment so a webhook (Task 2.2) can target the right payment.
/// </summary>
public record FailPaymentCommand(Guid OrderId, bool Expired = false, string? ProviderReference = null);
