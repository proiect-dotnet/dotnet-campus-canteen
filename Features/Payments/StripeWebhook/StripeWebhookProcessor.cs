using dotnet_campus_canteen.Features.Common;
using dotnet_campus_canteen.Features.Payments.ConfirmPayment;
using dotnet_campus_canteen.Features.Payments.FailPayment;
using Stripe;
using StripePaymentIntent = Stripe.PaymentIntent;

namespace dotnet_campus_canteen.Features.Payments.StripeWebhook;

/// <summary>
/// Turns a raw, UNTRUSTED Stripe webhook request into calls on the existing ConfirmPayment /
/// FailPayment command handlers. The processor is deliberately transport-light: it takes the
/// raw body bytes/string and the <c>Stripe-Signature</c> header value, so the HTTP endpoint
/// stays a thin shell and this logic is unit-testable with real signature verification plus
/// fake command handlers.
/// <para>
/// Security posture: the signature is verified against the RAW body via
/// <see cref="EventUtility.ConstructEvent(string, string, string, long, bool)"/>. Any missing
/// secret, missing/invalid signature, or unparseable body yields
/// <see cref="StripeWebhookResult.BadRequest"/> and NOTHING is processed. The payload is never
/// trusted until the signature checks out.
/// </para>
/// </summary>
public sealed class StripeWebhookProcessor
{
  public const string SucceededEvent = "payment_intent.succeeded";
  public const string FailedEvent = "payment_intent.payment_failed";
  public const string CanceledEvent = "payment_intent.canceled";

  // Order.ConfirmPayment() / Cancel() return this code when the order is no longer in a state
  // that allows the transition — e.g. a duplicate webhook for an already-confirmed order. We
  // treat that specific case as an idempotent no-op (200), not a server error.
  private const string InvalidTransitionCode = "InvalidOrderStatusTransition";
  private const string InvalidPaymentTransitionCode = "InvalidPaymentTransition";

  private readonly ICommandHandler<ConfirmPaymentCommand, ConfirmPaymentResponse> _confirm;
  private readonly ICommandHandler<FailPaymentCommand, FailPaymentResponse> _fail;
  private readonly ILogger<StripeWebhookProcessor> _logger;

  public StripeWebhookProcessor(
    ICommandHandler<ConfirmPaymentCommand, ConfirmPaymentResponse> confirm,
    ICommandHandler<FailPaymentCommand, FailPaymentResponse> fail,
    ILogger<StripeWebhookProcessor> logger)
  {
    _confirm = confirm;
    _fail = fail;
    _logger = logger;
  }

  public async Task<StripeWebhookResult> ProcessAsync(string requestBody, string? signatureHeader, string? webhookSecret)
  {
    // No secret configured -> we cannot verify -> reject. This keeps the route registered and
    // stable while making the webhook inert until Stripe is configured.
    if (string.IsNullOrWhiteSpace(webhookSecret))
    {
      _logger.LogWarning("Stripe webhook called but no webhook secret is configured; rejecting.");
      return StripeWebhookResult.BadRequest;
    }

    if (string.IsNullOrWhiteSpace(signatureHeader))
    {
      _logger.LogWarning("Stripe webhook called without a Stripe-Signature header; rejecting.");
      return StripeWebhookResult.BadRequest;
    }

    Event stripeEvent;
    try
    {
      // throwOnApiVersionMismatch: false so a minor Stripe API version difference between the
      // account and the SDK does not drop otherwise-valid, signed events.
      stripeEvent = EventUtility.ConstructEvent(requestBody, signatureHeader, webhookSecret, throwOnApiVersionMismatch: false);
    }
    catch (StripeException ex)
    {
      // Covers a forged/wrong signature and a malformed payload. Never log the body.
      _logger.LogWarning("Stripe webhook signature verification failed: {Reason}", ex.Message);
      return StripeWebhookResult.BadRequest;
    }

    return stripeEvent.Type switch
    {
      SucceededEvent => await HandleSucceededAsync(stripeEvent),
      FailedEvent or CanceledEvent => await HandleFailedAsync(stripeEvent),
      // Stripe retries only on non-2xx, so acknowledge unknown/uninteresting events with 200.
      _ => Ack(stripeEvent, "ignored unhandled event type"),
    };
  }

  private async Task<StripeWebhookResult> HandleSucceededAsync(Event stripeEvent)
  {
    if (!TryResolveOrder(stripeEvent, out var orderId, out var providerReference))
    {
      // Signed but we cannot correlate it to an order; acknowledge so Stripe stops retrying.
      return Ack(stripeEvent, "could not resolve order id");
    }

    var result = await _confirm.HandleAsync(new ConfirmPaymentCommand(orderId, providerReference));
    if (result.IsFailure)
    {
      if (IsIdempotentNoOp(result.Error!.Code))
      {
        return Ack(stripeEvent, $"already confirmed ({result.Error.Code})");
      }

      _logger.LogWarning("Stripe webhook {EventId}: ConfirmPayment failed for Order {OrderId}: {Code}", stripeEvent.Id, orderId, result.Error.Code);
      return StripeWebhookResult.BadRequest;
    }

    _logger.LogInformation("Stripe webhook {EventId}: confirmed payment for Order {OrderId}", stripeEvent.Id, orderId);
    return StripeWebhookResult.Processed;
  }

  private async Task<StripeWebhookResult> HandleFailedAsync(Event stripeEvent)
  {
    if (!TryResolveOrder(stripeEvent, out var orderId, out var providerReference))
    {
      return Ack(stripeEvent, "could not resolve order id");
    }

    // expired:false — a Stripe failure/cancel event is treated as a failure, not an expiry.
    var result = await _fail.HandleAsync(new FailPaymentCommand(orderId, Expired: false, ProviderReference: providerReference));
    if (result.IsFailure)
    {
      if (IsIdempotentNoOp(result.Error!.Code))
      {
        return Ack(stripeEvent, $"already resolved ({result.Error.Code})");
      }

      _logger.LogWarning("Stripe webhook {EventId}: FailPayment failed for Order {OrderId}: {Code}", stripeEvent.Id, orderId, result.Error.Code);
      return StripeWebhookResult.BadRequest;
    }

    _logger.LogInformation("Stripe webhook {EventId}: failed/cancelled Order {OrderId}", stripeEvent.Id, orderId);
    return StripeWebhookResult.Processed;
  }

  /// <summary>
  /// Resolves the order id and provider reference from a verified PaymentIntent event. Prefers
  /// the <c>orderId</c> metadata we set at creation; the PaymentIntent id is always used as the
  /// provider reference so ConfirmPayment/FailPayment can match the stored payment.
  /// </summary>
  private static bool TryResolveOrder(Event stripeEvent, out Guid orderId, out string? providerReference)
  {
    orderId = Guid.Empty;
    providerReference = null;

    if (stripeEvent.Data?.Object is not StripePaymentIntent intent)
    {
      return false;
    }

    providerReference = intent.Id;

    if (intent.Metadata is not null
        && intent.Metadata.TryGetValue("orderId", out var raw)
        && Guid.TryParse(raw, out var parsed))
    {
      orderId = parsed;
      return true;
    }

    return false;
  }

  private static bool IsIdempotentNoOp(string errorCode) =>
    errorCode is InvalidTransitionCode or InvalidPaymentTransitionCode;

  private StripeWebhookResult Ack(Event stripeEvent, string reason)
  {
    _logger.LogInformation("Stripe webhook {EventId} ({Type}): {Reason}", stripeEvent.Id, stripeEvent.Type, reason);
    return StripeWebhookResult.Processed;
  }
}

/// <summary>Outcome of processing a webhook: 200 (processed or idempotently ignored) or 400.</summary>
public enum StripeWebhookResult
{
  Processed,
  BadRequest,
}
