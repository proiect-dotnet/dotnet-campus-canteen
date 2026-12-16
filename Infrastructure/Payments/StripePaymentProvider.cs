using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.MenuItems;
using dotnet_campus_canteen.Domain.Payments;
using Stripe;
using DomainPaymentIntent = dotnet_campus_canteen.Domain.Payments.PaymentIntent;
using StripePaymentIntent = Stripe.PaymentIntent;

namespace dotnet_campus_canteen.Infrastructure.Payments;

/// <summary>
/// Real card payment provider backed by Stripe. Unlike the fake provider it does NOT
/// auto-confirm (<see cref="AutoConfirms"/> = false): a Stripe payment is completed by the
/// client SDK and confirmed out-of-band by the signature-verified webhook, which maps
/// <c>payment_intent.succeeded</c> to ConfirmPayment and the failure events to FailPayment.
/// <para>
/// The single SDK call lives behind <see cref="IStripePaymentIntentClient"/> so it can be
/// faked in unit tests. Any Stripe/transport exception is wrapped into a
/// <see cref="Error"/>("PaymentProviderError", …) failure Result — nothing throws out of the
/// provider, so a Stripe outage rolls the CreateOrder transaction back cleanly rather than
/// surfacing a 500.
/// </para>
/// </summary>
public sealed class StripePaymentProvider : IPaymentProvider
{
  private readonly IStripePaymentIntentClient _client;
  private readonly ILogger<StripePaymentProvider> _logger;

  internal StripePaymentProvider(IStripePaymentIntentClient client, ILogger<StripePaymentProvider> logger)
  {
    _client = client;
    _logger = logger;
  }

  public string Name => PaymentOptions.StripeProvider;

  public bool AutoConfirms => false;

  public async Task<Result<DomainPaymentIntent>> CreatePaymentIntentAsync(Guid orderId, long amountMinorUnits, Currency currency, CancellationToken cancellationToken = default)
  {
    var options = new PaymentIntentCreateOptions
    {
      Amount = amountMinorUnits,
      Currency = ToStripeCurrency(currency),
      // Enable automatic payment methods but forbid redirect-based ones. Stripe rejects
      // specifying both automatic_payment_methods and allowed_payment_method_types, so we keep
      // only AutomaticPaymentMethods and set AllowRedirects = "never", which limits the offered
      // methods to non-redirect, on-session ones (card). This keeps the Payment Element able to
      // load and render the card field in test mode. Wallets (Apple/Google Pay) need a verified
      // HTTPS domain anyway and don't appear on http://localhost.
      AutomaticPaymentMethods = new PaymentIntentAutomaticPaymentMethodsOptions
      {
        Enabled = true,
        AllowRedirects = "never",
      },
      Metadata = new Dictionary<string, string> { ["orderId"] = orderId.ToString() },
    };

    try
    {
      StripePaymentIntent intent = await _client.CreateAsync(options, cancellationToken);
      return Result.Success(new DomainPaymentIntent(intent.Id, intent.ClientSecret));
    }
    catch (StripeException ex)
    {
      // Log the Stripe error code/message, never the secret key or the full request.
      _logger.LogWarning(ex, "Stripe PaymentIntent creation failed for Order {OrderId}: {StripeError}", orderId, ex.StripeError?.Message ?? ex.Message);
      return Result.Failure<DomainPaymentIntent>(new Error("PaymentProviderError", "Failed to create the Stripe payment intent."));
    }
    catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or OperationCanceledException)
    {
      _logger.LogWarning(ex, "Stripe PaymentIntent creation failed (transport) for Order {OrderId}", orderId);
      return Result.Failure<DomainPaymentIntent>(new Error("PaymentProviderError", "Failed to reach the Stripe payment service."));
    }
  }

  /// <summary>
  /// Maps the domain <see cref="Currency"/> enum to Stripe's lowercase ISO 4217 code. Stripe
  /// requires the currency in lowercase.
  /// </summary>
  internal static string ToStripeCurrency(Currency currency) => currency switch
  {
    Currency.RON => "ron",
    Currency.EUR => "eur",
    Currency.USD => "usd",
    _ => throw new ArgumentOutOfRangeException(nameof(currency), currency, "Unsupported currency for Stripe."),
  };
}
