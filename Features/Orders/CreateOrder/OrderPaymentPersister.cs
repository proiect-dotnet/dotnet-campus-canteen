using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Domain.Payments;

namespace dotnet_campus_canteen.Features.Orders.CreateOrder;

/// <summary>
/// The result of attaching a payment to a persisted order: the provider reference and client
/// secret a card order needs, both null for a cash order.
/// </summary>
public readonly record struct OrderPaymentResult(string? PaymentReference, string? PaymentClientSecret);

/// <summary>
/// Creates the single <see cref="Payment"/> row that accompanies an order and, for a card order,
/// asks the provider for a PaymentIntent. Extracted from <see cref="CreateOrderHandler"/> so the
/// last-minute offer flow (<c>ClaimOfferHandler</c>) reuses the identical card/cash payment
/// machinery instead of duplicating the Stripe/Payment logic. Must be called inside the same unit
/// of work as the order insert so a provider failure rolls the whole thing back.
/// </summary>
public static class OrderPaymentPersister
{
  public static async Task<Result<OrderPaymentResult>> CreatePaymentForOrderAsync(
    Order order,
    IPaymentRepository paymentRepo,
    IPaymentProvider paymentProvider,
    DateTimeOffset now,
    ILogger logger)
  {
    // Charge the net amount the student actually owes: FinalTotal = subtotal - loyalty discount,
    // clamped at zero. With no redemption FinalTotal equals order.Total.Value, so flows that never
    // redeem (e.g. the offer-claim path) are unchanged.
    var amountMinorUnits = MoneyMinorUnits.FromDecimal(order.FinalTotal, order.Total.Currency);

    if (order.PaymentMethod == PaymentMethod.Card)
    {
      var paymentResult = Payment.CreateForCard(Guid.NewGuid(), order.Id, amountMinorUnits, order.Total.Currency, now);
      if (paymentResult.IsFailure)
      {
        logger.LogWarning("Failed to create card Payment for Order {OrderId}: {Message}", order.Id, paymentResult.Error!.Message);
        return Result.Failure<OrderPaymentResult>(paymentResult.Error!);
      }

      var payment = paymentResult.Value;

      var intentResult = await paymentProvider.CreatePaymentIntentAsync(order.Id, amountMinorUnits, order.Total.Currency);
      if (intentResult.IsFailure)
      {
        logger.LogWarning("Payment provider {Provider} failed to create an intent for Order {OrderId}: {Message}", paymentProvider.Name, order.Id, intentResult.Error!.Message);
        return Result.Failure<OrderPaymentResult>(intentResult.Error!);
      }

      payment.AttachProviderReference(intentResult.Value.ProviderReference, now);

      var addPaymentResult = await paymentRepo.AddAsync(payment);
      if (addPaymentResult.IsFailure)
      {
        logger.LogWarning("Failed to persist card Payment for Order {OrderId}: {Message}", order.Id, addPaymentResult.Error!.Message);
        return Result.Failure<OrderPaymentResult>(addPaymentResult.Error!);
      }

      return Result.Success(new OrderPaymentResult(intentResult.Value.ProviderReference, intentResult.Value.ClientSecret));
    }

    var cashResult = Payment.CreateForCash(Guid.NewGuid(), order.Id, amountMinorUnits, order.Total.Currency, now);
    if (cashResult.IsFailure)
    {
      logger.LogWarning("Failed to create cash Payment for Order {OrderId}: {Message}", order.Id, cashResult.Error!.Message);
      return Result.Failure<OrderPaymentResult>(cashResult.Error!);
    }

    var addCashResult = await paymentRepo.AddAsync(cashResult.Value);
    if (addCashResult.IsFailure)
    {
      logger.LogWarning("Failed to persist cash Payment for Order {OrderId}: {Message}", order.Id, addCashResult.Error!.Message);
      return Result.Failure<OrderPaymentResult>(addCashResult.Error!);
    }

    return Result.Success(new OrderPaymentResult(null, null));
  }
}
