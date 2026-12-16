using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.MenuItems;
using dotnet_campus_canteen.Domain.Orders;

namespace dotnet_campus_canteen.Domain.Payments;

/// <summary>
/// One payment record per order. Stored relationally (scalar columns, not JSON) so it stays
/// queryable (e.g. by OrderId or Status). The amount is kept in minor units (e.g. cents/bani)
/// as a long because that is the currency-agnostic unit every payment provider — including
/// Stripe in Task 2.2 — expects, which avoids rounding drift from repeatedly converting a
/// decimal to/from the provider's integer amount.
/// </summary>
public class Payment
{
  public Guid Id { get; init; }

  public Guid OrderId { get; private set; }

  public PaymentMethod Method { get; private set; }

  /// <summary>The charge amount in the currency's minor unit (cents/bani).</summary>
  public long AmountMinorUnits { get; private set; }

  public Currency Currency { get; private set; }

  public PaymentStatus Status { get; private set; }

  /// <summary>
  /// The provider's reference for this payment (e.g. a Stripe PaymentIntent id). Null for cash,
  /// and set by the provider when a card intent is created.
  /// </summary>
  public string? ProviderReference { get; private set; }

  public DateTimeOffset CreatedAt { get; private set; }

  public DateTimeOffset UpdatedAt { get; private set; }

  private Payment()
  {
  }

  /// <summary>
  /// Creates the pending card payment that accompanies a card order. The provider reference is
  /// attached later via <see cref="AttachProviderReference"/> once the intent is created.
  /// </summary>
  public static Result<Payment> CreateForCard(Guid id, Guid orderId, long amountMinorUnits, Currency currency, DateTimeOffset createdAt)
  {
    var validation = Validate(id, orderId, amountMinorUnits);
    if (validation.IsFailure)
    {
      return Result.Failure<Payment>(validation.Error!);
    }

    return Result.Success(new Payment
    {
      Id = id,
      OrderId = orderId,
      Method = PaymentMethod.Card,
      AmountMinorUnits = amountMinorUnits,
      Currency = currency,
      Status = PaymentStatus.Pending,
      ProviderReference = null,
      CreatedAt = createdAt,
      UpdatedAt = createdAt,
    });
  }

  /// <summary>
  /// Creates the cash payment that accompanies a cash order. It never touches a provider: the
  /// money is <see cref="PaymentStatus.CashDue"/> and collected at pickup.
  /// </summary>
  public static Result<Payment> CreateForCash(Guid id, Guid orderId, long amountMinorUnits, Currency currency, DateTimeOffset createdAt)
  {
    var validation = Validate(id, orderId, amountMinorUnits);
    if (validation.IsFailure)
    {
      return Result.Failure<Payment>(validation.Error!);
    }

    return Result.Success(new Payment
    {
      Id = id,
      OrderId = orderId,
      Method = PaymentMethod.Cash,
      AmountMinorUnits = amountMinorUnits,
      Currency = currency,
      Status = PaymentStatus.CashDue,
      ProviderReference = null,
      CreatedAt = createdAt,
      UpdatedAt = createdAt,
    });
  }

  private static Result Validate(Guid id, Guid orderId, long amountMinorUnits)
  {
    if (id == Guid.Empty)
    {
      return Result.Failure(new Error("InvalidPayment", "Payment ID cannot be empty"));
    }

    if (orderId == Guid.Empty)
    {
      return Result.Failure(new Error("InvalidPayment", "Payment OrderId cannot be empty"));
    }

    if (amountMinorUnits < 0)
    {
      return Result.Failure(new Error("InvalidPayment", $"Payment amount cannot be negative | Provided: {amountMinorUnits}"));
    }

    return Result.Success();
  }

  public void AttachProviderReference(string providerReference, DateTimeOffset at)
  {
    ProviderReference = providerReference;
    UpdatedAt = at;
  }

  public Result MarkSucceeded(DateTimeOffset at)
  {
    if (Status == PaymentStatus.Succeeded)
    {
      return Result.Success();
    }

    if (Status != PaymentStatus.Pending)
    {
      return Result.Failure(new Error("InvalidPaymentTransition", $"Can't mark Payment succeeded when status is {Status} | Transition is only allowed from {PaymentStatus.Pending}"));
    }

    Status = PaymentStatus.Succeeded;
    UpdatedAt = at;
    return Result.Success();
  }

  public Result MarkFailed(DateTimeOffset at)
  {
    if (Status != PaymentStatus.Pending)
    {
      return Result.Failure(new Error("InvalidPaymentTransition", $"Can't mark Payment failed when status is {Status} | Transition is only allowed from {PaymentStatus.Pending}"));
    }

    Status = PaymentStatus.Failed;
    UpdatedAt = at;
    return Result.Success();
  }

  public Result MarkCanceled(DateTimeOffset at)
  {
    if (Status != PaymentStatus.Pending)
    {
      return Result.Failure(new Error("InvalidPaymentTransition", $"Can't mark Payment canceled when status is {Status} | Transition is only allowed from {PaymentStatus.Pending}"));
    }

    Status = PaymentStatus.Canceled;
    UpdatedAt = at;
    return Result.Success();
  }
}
