using dotnet_campus_canteen.Domain.Payments;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace dotnet_campus_canteen.Infrastructure.Payments;

public static class PaymentExtensions
{
  /// <summary>
  /// Registers payment options, the payment repository, and the <see cref="IPaymentProvider"/>.
  /// The implementation is chosen at runtime from <c>Payments:Provider</c> via <c>IOptions</c>
  /// rather than at registration time. This mirrors the RabbitMq-vs-NoOp reasoning in
  /// MessagingExtensions: a layered config (e.g. a test host adding in-memory overrides after
  /// the app's sources) is not yet visible when registration runs, so reading the flag here
  /// would be fragile. Keeping one runtime source of truth (IOptions) avoids that and gives
  /// the Stripe branch a single place to live.
  /// </summary>
  public static IServiceCollection AddPayments(this IServiceCollection services, IConfiguration configuration)
  {
    services.TryAddSingleton(TimeProvider.System);

    services.Configure<PaymentOptions>(configuration.GetSection(PaymentOptions.SectionName));

    services.AddScoped<IPaymentRepository, SqlitePaymentRepository>();

    // Register each concrete provider so the selector can resolve the configured one. The fake
    // provider is stateless and cheap, so a singleton is fine.
    services.AddSingleton<FakePaymentProvider>();

    // Stripe provider + its SDK seam. Registered unconditionally so the selector can resolve
    // them when Stripe is the configured provider; they are never constructed under the Fake
    // default, so no Stripe key is needed for offline dev or tests.
    services.AddSingleton<IStripePaymentIntentClient, StripePaymentIntentClient>();
    services.AddSingleton<StripePaymentProvider>(sp => new StripePaymentProvider(
      sp.GetRequiredService<IStripePaymentIntentClient>(),
      sp.GetRequiredService<ILogger<StripePaymentProvider>>()));

    services.AddScoped<IPaymentProvider>(sp =>
    {
      var options = sp.GetRequiredService<IOptions<PaymentOptions>>().Value;
      return SelectProvider(sp, options);
    });

    return services;
  }

  private static IPaymentProvider SelectProvider(IServiceProvider sp, PaymentOptions options)
  {
    // Anything other than "Stripe" (including the "Fake" default and unknown values) uses the
    // fake provider so the app never fails to boot because of a misconfigured flag.
    return options.Provider switch
    {
      PaymentOptions.StripeProvider => ResolveStripe(sp, options),
      _ => sp.GetRequiredService<FakePaymentProvider>(),
    };
  }

  /// <summary>
  /// Resolves the Stripe provider, failing fast with a clear message when the secret key is
  /// absent — mirroring the strict-env checks elsewhere. A misconfigured Stripe selection
  /// should surface immediately at resolve/startup, not as an unauthenticated API call later.
  /// </summary>
  private static IPaymentProvider ResolveStripe(IServiceProvider sp, PaymentOptions options)
  {
    if (string.IsNullOrWhiteSpace(options.Stripe.SecretKey))
    {
      throw new InvalidOperationException(
        "Payments:Provider is \"Stripe\" but Payments:Stripe:SecretKey is not configured. " +
        "Set it via configuration, user-secrets, or an environment variable (never in source).");
    }

    return sp.GetRequiredService<StripePaymentProvider>();
  }
}
