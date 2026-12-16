using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.MenuItems;
using dotnet_campus_canteen.Domain.Payments;

namespace dotnet_campus_canteen.Infrastructure.Payments;

/// <summary>
/// Offline/test payment provider. It never calls an external service: it mints a deterministic
/// provider reference and "auto-confirms" (<see cref="AutoConfirms"/> = true), so a card order
/// can be driven straight to Placed by the caller/tests without a real gateway or webhook. It
/// returns no client secret because there is nothing for a browser SDK to complete. This is the
/// default provider (<c>Payments:Provider = "Fake"</c>) so the app and the integration suite run
/// without Stripe. Task 2.2 adds a StripePaymentProvider implementing the same interface.
/// </summary>
public sealed class FakePaymentProvider : IPaymentProvider
{
  public const string ReferencePrefix = "fake_pi_";

  public string Name => PaymentOptions.FakeProvider;

  public bool AutoConfirms => true;

  public Task<Result<PaymentIntent>> CreatePaymentIntentAsync(Guid orderId, long amountMinorUnits, Currency currency, CancellationToken cancellationToken = default)
  {
    // Deterministic, collision-free reference derived from the order so tests and the confirm
    // flow can correlate without a network round-trip. No client secret: nothing to complete.
    var intent = new PaymentIntent($"{ReferencePrefix}{orderId:N}", ClientSecret: null);
    return Task.FromResult(Result.Success(intent));
  }
}
