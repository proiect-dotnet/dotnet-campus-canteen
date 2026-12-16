using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.MenuItems;

namespace dotnet_campus_canteen.Domain.Payments;

/// <summary>
/// Abstraction over a card payment provider. Kept deliberately small: the only thing the
/// application layer needs from a provider at order time is to start a payment and get back a
/// reference plus (for real providers) a client secret. Confirmation arrives asynchronously —
/// for the fake provider via <see cref="AutoConfirms"/>, and for Stripe (Task 2.2) via a
/// signature-verified webhook that maps <c>payment_intent.succeeded</c> to the ConfirmPayment
/// command and <c>payment_failed</c> to the cancel/restock command.
/// <para>
/// Webhook signature verification is intentionally NOT on this interface: it belongs to the
/// HTTP webhook endpoint (a separate seam, Task 2.2) so that adding Stripe does not reshape
/// this interface or any DTO. A Stripe implementation of this interface only needs to build a
/// real PaymentIntent in <see cref="CreatePaymentIntentAsync"/> and return
/// <see cref="AutoConfirms"/> = false.
/// </para>
/// </summary>
public interface IPaymentProvider
{
  /// <summary>
  /// Identifies the provider (e.g. "Fake", "Stripe"). Mirrors the feature-flag value used to
  /// select the implementation, so logs and tests can assert which provider is active.
  /// </summary>
  string Name { get; }

  /// <summary>
  /// Whether a successful payment is confirmed synchronously by the provider itself (the fake
  /// provider) rather than by an out-of-band webhook (Stripe). When true, the caller can
  /// immediately drive the ConfirmPayment command; when false it waits for the webhook.
  /// </summary>
  bool AutoConfirms { get; }

  /// <summary>
  /// Starts a card payment for <paramref name="orderId"/> and returns the provider reference
  /// plus an optional client secret. Called inside the CreateOrder unit of work so a provider
  /// failure rolls the whole order back.
  /// </summary>
  Task<Result<PaymentIntent>> CreatePaymentIntentAsync(Guid orderId, long amountMinorUnits, Currency currency, CancellationToken cancellationToken = default);
}
