namespace dotnet_campus_canteen.Infrastructure.Payments;

/// <summary>
/// Binds the <c>Payments</c> configuration section. <see cref="Provider"/> selects the card
/// payment provider; it defaults to <c>Fake</c> so tests and offline dev auto-confirm card
/// payments without any external service. Task 2.2 adds <c>Stripe</c> (plus a
/// <c>Payments:Stripe</c> sub-section for keys) without changing this shape.
/// </summary>
public class PaymentOptions
{
  public const string SectionName = "Payments";

  public const string FakeProvider = "Fake";
  public const string StripeProvider = "Stripe";

  public string Provider { get; set; } = FakeProvider;

  /// <summary>
  /// Stripe keys and secrets. Only read when <see cref="Provider"/> is <c>Stripe</c>; empty by
  /// default so the Fake provider needs no Stripe config and never touches the network. Values
  /// come from configuration/user-secrets/environment only — never checked into source.
  /// </summary>
  public StripePaymentOptions Stripe { get; set; } = new();
}

/// <summary>
/// The <c>Payments:Stripe</c> sub-section. <see cref="SecretKey"/> authorizes server-side API
/// calls (creating a PaymentIntent); <see cref="WebhookSecret"/> verifies that an inbound
/// webhook was really signed by Stripe. <see cref="PublishableKey"/> is the browser-safe key a
/// frontend SDK uses — carried here for completeness (Wave 4), unused server-side.
/// </summary>
public class StripePaymentOptions
{
  public string? SecretKey { get; set; }

  public string? WebhookSecret { get; set; }

  public string? PublishableKey { get; set; }
}
