using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Domain.Payments;
using dotnet_campus_canteen.Features.Common;

namespace dotnet_campus_canteen.Features.Payments.ConfirmPayment;

/// <summary>
/// Drives a card order from AwaitingPayment to Placed and marks its payment Succeeded. The
/// fake provider's auto-confirm calls this straight after CreateOrder; in Task 2.2 the Stripe
/// webhook maps <c>payment_intent.succeeded</c> to this same command (passing the provider
/// reference), so the webhook endpoint stays a thin adapter over this handler.
/// </summary>
public class ConfirmPaymentHandler : ICommandHandler<ConfirmPaymentCommand, ConfirmPaymentResponse>
{
  private readonly IOrderRepository _orderRepo;
  private readonly IPaymentRepository _paymentRepo;
  private readonly TimeProvider _timeProvider;
  private readonly ILogger<ConfirmPaymentHandler> _logger;
  private readonly IUnitOfWork? _unitOfWork;

  public ConfirmPaymentHandler(
      IOrderRepository orderRepo,
      IPaymentRepository paymentRepo,
      TimeProvider timeProvider,
      ILogger<ConfirmPaymentHandler> logger,
      IUnitOfWork? unitOfWork = null)
  {
    _orderRepo = orderRepo;
    _paymentRepo = paymentRepo;
    _timeProvider = timeProvider;
    _logger = logger;
    _unitOfWork = unitOfWork;
  }

  public async Task<Result<ConfirmPaymentResponse>> HandleAsync(ConfirmPaymentCommand command)
  {
    _logger.LogInformation("Confirming payment for Order {OrderId}", command.OrderId);

    var order = await _orderRepo.GetByIdAsync(command.OrderId);
    if (order is null)
    {
      var error = new Error("OrderNotFound", $"Order with ID {command.OrderId} was not found");
      _logger.LogWarning("Order with ID {OrderId} not found: {Message}", command.OrderId, error.Message);
      return Result.Failure<ConfirmPaymentResponse>(error);
    }

    var payment = await _paymentRepo.GetByOrderIdAsync(command.OrderId);
    if (payment is null)
    {
      var error = new Error("PaymentNotFound", $"No Payment was found for Order {command.OrderId}");
      _logger.LogWarning("Payment for Order {OrderId} not found: {Message}", command.OrderId, error.Message);
      return Result.Failure<ConfirmPaymentResponse>(error);
    }

    if (command.ProviderReference is not null && payment.ProviderReference != command.ProviderReference)
    {
      var error = new Error("PaymentReferenceMismatch", $"The provided payment reference does not match the payment for Order {command.OrderId}");
      _logger.LogWarning("Payment reference mismatch for Order {OrderId}: {Message}", command.OrderId, error.Message);
      return Result.Failure<ConfirmPaymentResponse>(error);
    }

    // Order.ConfirmPayment() rejects anything that is not AwaitingPayment, which is the gate
    // against confirming a cash order or a double-confirm.
    var confirmResult = order.ConfirmPayment();
    if (confirmResult.IsFailure)
    {
      _logger.LogWarning("Cannot confirm payment for Order {OrderId}: {Message}", command.OrderId, confirmResult.Error!.Message);
      return Result.Failure<ConfirmPaymentResponse>(confirmResult.Error!);
    }

    var markResult = payment.MarkSucceeded(_timeProvider.GetUtcNow());
    if (markResult.IsFailure)
    {
      _logger.LogWarning("Cannot mark Payment succeeded for Order {OrderId}: {Message}", command.OrderId, markResult.Error!.Message);
      return Result.Failure<ConfirmPaymentResponse>(markResult.Error!);
    }

    async Task<Result<ConfirmPaymentResponse>> PersistAsync()
    {
      var updateOrderResult = await _orderRepo.UpdateAsync(order);
      if (updateOrderResult.IsFailure)
      {
        _logger.LogWarning("Failed to update Order {OrderId}: {Message}", command.OrderId, updateOrderResult.Error!.Message);
        return Result.Failure<ConfirmPaymentResponse>(updateOrderResult.Error!);
      }

      var updatePaymentResult = await _paymentRepo.UpdateAsync(payment);
      if (updatePaymentResult.IsFailure)
      {
        _logger.LogWarning("Failed to update Payment for Order {OrderId}: {Message}", command.OrderId, updatePaymentResult.Error!.Message);
        return Result.Failure<ConfirmPaymentResponse>(updatePaymentResult.Error!);
      }

      return Result.Success(new ConfirmPaymentResponse(order.Id, order.Status, payment.Status));
    }

    var persistenceResult = _unitOfWork is null
        ? await PersistAsync()
        : await _unitOfWork.ExecuteAsync(PersistAsync);
    if (persistenceResult.IsFailure)
    {
      return persistenceResult;
    }

    _logger.LogInformation("Confirmed payment for Order {OrderId}: now {Status}", command.OrderId, order.Status);
    return persistenceResult;
  }
}
