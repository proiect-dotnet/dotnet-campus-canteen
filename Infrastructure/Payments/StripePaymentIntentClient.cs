using Microsoft.Extensions.Options;
using Stripe;

namespace dotnet_campus_canteen.Infrastructure.Payments;

/// <summary>
/// Real implementation of <see cref="IStripePaymentIntentClient"/> that calls Stripe over the
/// network via Stripe.net's <see cref="PaymentIntentService"/>. The secret key comes from
/// <c>Payments:Stripe:SecretKey</c> and is passed per-request via <see cref="RequestOptions"/>
/// rather than mutating the process-global <c>StripeConfiguration.ApiKey</c>, so the key stays
/// scoped to these calls. Only constructed when <c>Payments:Provider = "Stripe"</c>.
/// </summary>
internal sealed class StripePaymentIntentClient : IStripePaymentIntentClient
{
  private readonly PaymentIntentService _service;
  private readonly string _secretKey;

  public StripePaymentIntentClient(IOptions<PaymentOptions> options)
  {
    var secretKey = options.Value.Stripe.SecretKey;
    if (string.IsNullOrWhiteSpace(secretKey))
    {
      // Belt-and-braces: SelectProvider already fails fast when the key is missing under
      // Stripe. This guards direct construction so a missing key can never silently produce
      // unauthenticated Stripe calls.
      throw new InvalidOperationException(
        "Payments:Stripe:SecretKey is required when Payments:Provider is \"Stripe\".");
    }

    _secretKey = secretKey;
    _service = new PaymentIntentService();
  }

  public async Task<PaymentIntent> CreateAsync(PaymentIntentCreateOptions options, CancellationToken cancellationToken)
  {
    var requestOptions = new RequestOptions { ApiKey = _secretKey };
    return await _service.CreateAsync(options, requestOptions, cancellationToken);
  }
}
