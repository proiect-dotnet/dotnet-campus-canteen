using Stripe;

namespace dotnet_campus_canteen.Infrastructure.Payments;

/// <summary>
/// Thin internal seam over the one Stripe SDK call <see cref="StripePaymentProvider"/> makes
/// (creating a PaymentIntent). Stripe.net's <c>PaymentIntentService</c> is awkward to fake
/// without a network round-trip, so the provider depends on this interface instead and unit
/// tests substitute a fake that returns a canned PaymentIntent or throws a simulated
/// <see cref="StripeException"/>. This exists purely for testability and does not change
/// <see cref="dotnet_campus_canteen.Domain.Payments.IPaymentProvider"/> or any DTO.
/// </summary>
internal interface IStripePaymentIntentClient
{
  /// <summary>
  /// Creates a Stripe PaymentIntent. May throw <see cref="StripeException"/> or other transport
  /// errors; <see cref="StripePaymentProvider"/> wraps those into a failure Result so nothing
  /// throws out of the provider.
  /// </summary>
  Task<PaymentIntent> CreateAsync(PaymentIntentCreateOptions options, CancellationToken cancellationToken);
}
