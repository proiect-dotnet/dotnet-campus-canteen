namespace dotnet_campus_canteen.Domain.Payments;

/// <summary>
/// The result of asking a provider to start a card payment. <see cref="ProviderReference"/> is
/// the handle the provider (and its webhook, in Task 2.2) uses to identify this payment — for
/// Stripe this is the PaymentIntent id. <see cref="ClientSecret"/> is what a real client hands
/// to the provider's SDK to complete the payment in the browser; it is null for the fake
/// provider (which auto-confirms server-side with nothing for the client to do).
/// </summary>
public sealed record PaymentIntent(string ProviderReference, string? ClientSecret);
