namespace dotnet_campus_canteen.Domain.Payments;

/// <summary>
/// Lifecycle of a <see cref="Payment"/>. Stored as a string (HasConversion&lt;string&gt;()) so
/// position never affects persistence.
/// </summary>
public enum PaymentStatus
{
  /// <summary>
  /// A card payment whose intent has been created with the provider but not yet confirmed.
  /// The order sits in <c>OrderStatus.AwaitingPayment</c> while a payment is Pending.
  /// </summary>
  Pending,

  /// <summary>Provider confirmed the payment; the order is (or becomes) Placed.</summary>
  Succeeded,

  /// <summary>Provider reported the payment failed; the order is cancelled and stock restocked.</summary>
  Failed,

  /// <summary>The payment intent was canceled/expired before confirmation; order cancelled, stock restocked.</summary>
  Canceled,

  /// <summary>
  /// A cash order: no provider is involved and the student pays at pickup. The order is Placed
  /// immediately. This marks the money as outstanding (due at pickup) without going through a
  /// payment provider, which keeps cash payments queryable alongside card payments.
  /// </summary>
  CashDue
}
