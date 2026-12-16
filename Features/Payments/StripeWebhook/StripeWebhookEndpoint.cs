using dotnet_campus_canteen.Infrastructure.Payments;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace dotnet_campus_canteen.Features.Payments.StripeWebhook;

/// <summary>
/// POST /api/v1/payments/stripe/webhook — the endpoint Stripe calls. It is intentionally
/// ANONYMOUS (Stripe cannot present a JWT): no authorization policy is applied, and the app
/// sets no fallback policy, so the route is open at the auth layer but protected by Stripe
/// signature verification instead. Authenticity comes from the signature, not from a token.
/// <para>
/// The raw request body is read verbatim and handed to <see cref="StripeWebhookProcessor"/>;
/// the signature MUST be verified against those exact bytes, so the endpoint must NOT model-bind
/// or let the framework reshape the JSON.
/// </para>
/// </summary>
public static class StripeWebhookEndpoint
{
  public const string SignatureHeader = "Stripe-Signature";

  public static void Map(RouteGroupBuilder group)
  {
    group.MapPost("/stripe/webhook", Handle)
      // Explicit: no auth. Clear in code and immune to a future fallback-policy change.
      .AllowAnonymous()
      .WithName("StripeWebhook");
  }

  private static async Task<Results<Ok, BadRequest>> Handle(
    HttpRequest request,
    [FromServices] StripeWebhookProcessor processor,
    [FromServices] IOptions<PaymentOptions> options,
    CancellationToken cancellationToken)
  {
    // Read the raw body exactly as sent — signature verification depends on the unparsed bytes.
    string body;
    using (var reader = new StreamReader(request.Body))
    {
      body = await reader.ReadToEndAsync(cancellationToken);
    }

    var signature = request.Headers[SignatureHeader].ToString();
    var webhookSecret = options.Value.Stripe.WebhookSecret;

    var result = await processor.ProcessAsync(body, signature, webhookSecret);

    return result == StripeWebhookResult.Processed
      ? TypedResults.Ok()
      : TypedResults.BadRequest();
  }
}
