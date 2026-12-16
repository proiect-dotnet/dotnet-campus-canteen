using dotnet_campus_canteen.Features.Payments.ConfirmPayment;
using dotnet_campus_canteen.Features.Payments.FailPayment;
using dotnet_campus_canteen.Features.Payments.StripeWebhook;

namespace dotnet_campus_canteen.Features.Payments;

public static class PaymentsEndpoints
{
  public static void MapPaymentsEndpoints(this IEndpointRouteBuilder app)
  {
    var group = app.MapGroup("/api/v1/payments");

    ConfirmPaymentEndpoint.Map(group);
    FailPaymentEndpoint.Map(group);
    // Always mapped so routing is stable; it rejects (400) on every call until the Stripe
    // webhook secret is configured, since without a secret the signature cannot be verified.
    StripeWebhookEndpoint.Map(group);
  }
}
