namespace dotnet_campus_canteen.Features.Payments.ConfirmPayment;

/// <summary>
/// Confirms a card payment. <paramref name="ProviderReference"/> is optional: when supplied it
/// is checked against the stored payment so a webhook (Task 2.2) can confirm by reference; when
/// omitted (fake provider / direct call) the order's single payment is used.
/// </summary>
public record ConfirmPaymentCommand(Guid OrderId, string? ProviderReference = null);
