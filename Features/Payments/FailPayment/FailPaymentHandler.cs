using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.MenuItems;
using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Domain.Payments;
using dotnet_campus_canteen.Domain.Stocks;
using dotnet_campus_canteen.Features.Common;

namespace dotnet_campus_canteen.Features.Payments.FailPayment;

/// <summary>
/// The failure/expiry path for a card payment. For an AwaitingPayment order it cancels the
/// order (Order.Cancel()), restocks the exact ingredients CreateOrder reserved, and marks the
/// payment Failed (or Canceled on expiry) — all in one transaction so the order, stock, and
/// payment row never drift apart.
/// <para>
/// A background expiry sweep (not built here) would find AwaitingPayment orders past a
/// deadline and invoke this command with <c>Expired = true</c> for each. For now the command
/// is callable directly by the caller/tests (and, in Task 2.2, by the Stripe webhook on
/// <c>payment_failed</c>).
/// </para>
/// </summary>
public class FailPaymentHandler : ICommandHandler<FailPaymentCommand, FailPaymentResponse>
{
  private readonly IOrderRepository _orderRepo;
  private readonly IPaymentRepository _paymentRepo;
  private readonly IMenuItemRepository _menuItemRepo;
  private readonly IStockRepository _stockRepo;
  private readonly TimeProvider _timeProvider;
  private readonly ILogger<FailPaymentHandler> _logger;
  private readonly IUnitOfWork? _unitOfWork;

  public FailPaymentHandler(
      IOrderRepository orderRepo,
      IPaymentRepository paymentRepo,
      IMenuItemRepository menuItemRepo,
      IStockRepository stockRepo,
      TimeProvider timeProvider,
      ILogger<FailPaymentHandler> logger,
      IUnitOfWork? unitOfWork = null)
  {
    _orderRepo = orderRepo;
    _paymentRepo = paymentRepo;
    _menuItemRepo = menuItemRepo;
    _stockRepo = stockRepo;
    _timeProvider = timeProvider;
    _logger = logger;
    _unitOfWork = unitOfWork;
  }

  public async Task<Result<FailPaymentResponse>> HandleAsync(FailPaymentCommand command)
  {
    _logger.LogInformation("Failing payment for Order {OrderId} (expired: {Expired})", command.OrderId, command.Expired);

    var order = await _orderRepo.GetByIdAsync(command.OrderId);
    if (order is null)
    {
      var error = new Error("OrderNotFound", $"Order with ID {command.OrderId} was not found");
      _logger.LogWarning("Order with ID {OrderId} not found: {Message}", command.OrderId, error.Message);
      return Result.Failure<FailPaymentResponse>(error);
    }

    var payment = await _paymentRepo.GetByOrderIdAsync(command.OrderId);
    if (payment is null)
    {
      var error = new Error("PaymentNotFound", $"No Payment was found for Order {command.OrderId}");
      _logger.LogWarning("Payment for Order {OrderId} not found: {Message}", command.OrderId, error.Message);
      return Result.Failure<FailPaymentResponse>(error);
    }

    if (command.ProviderReference is not null && payment.ProviderReference != command.ProviderReference)
    {
      var error = new Error("PaymentReferenceMismatch", $"The provided payment reference does not match the payment for Order {command.OrderId}");
      _logger.LogWarning("Payment reference mismatch for Order {OrderId}: {Message}", command.OrderId, error.Message);
      return Result.Failure<FailPaymentResponse>(error);
    }

    // Cancel() is allowed from AwaitingPayment (and Placed); it rejects a cooking/ready order,
    // which guards against restocking food that is already being made.
    var cancelResult = order.Cancel();
    if (cancelResult.IsFailure)
    {
      _logger.LogWarning("Cannot cancel Order {OrderId} on payment failure: {Message}", command.OrderId, cancelResult.Error!.Message);
      return Result.Failure<FailPaymentResponse>(cancelResult.Error!);
    }

    var now = _timeProvider.GetUtcNow();
    var markResult = command.Expired ? payment.MarkCanceled(now) : payment.MarkFailed(now);
    if (markResult.IsFailure)
    {
      _logger.LogWarning("Cannot mark Payment failed for Order {OrderId}: {Message}", command.OrderId, markResult.Error!.Message);
      return Result.Failure<FailPaymentResponse>(markResult.Error!);
    }

    // Restock the exact set CreateOrder deducted: remaining ingredients per line * quantity.
    var menuItemIds = order.Lines.Select(l => l.MenuItemId).Distinct().ToList();
    var menuItems = menuItemIds.Count > 0 ? await _menuItemRepo.GetByIdsAsync(menuItemIds) : [];
    var menuItemsMap = menuItems.ToDictionary(m => m.Id);
    var restock = OrderIngredientUsage.Compute(order, menuItemsMap);

    async Task<Result<FailPaymentResponse>> PersistAsync()
    {
      foreach (var (ingredient, quantity) in restock)
      {
        await _stockRepo.AddStockAsync(ingredient, quantity);
      }

      var updateOrderResult = await _orderRepo.UpdateAsync(order);
      if (updateOrderResult.IsFailure)
      {
        _logger.LogWarning("Failed to update cancelled Order {OrderId}: {Message}", command.OrderId, updateOrderResult.Error!.Message);
        return Result.Failure<FailPaymentResponse>(updateOrderResult.Error!);
      }

      var updatePaymentResult = await _paymentRepo.UpdateAsync(payment);
      if (updatePaymentResult.IsFailure)
      {
        _logger.LogWarning("Failed to update Payment for Order {OrderId}: {Message}", command.OrderId, updatePaymentResult.Error!.Message);
        return Result.Failure<FailPaymentResponse>(updatePaymentResult.Error!);
      }

      return Result.Success(new FailPaymentResponse(order.Id, order.Status, payment.Status));
    }

    var persistenceResult = _unitOfWork is null
        ? await PersistAsync()
        : await _unitOfWork.ExecuteAsync(PersistAsync);
    if (persistenceResult.IsFailure)
    {
      return persistenceResult;
    }

    _logger.LogInformation("Failed payment for Order {OrderId}: cancelled and restocked {Count} ingredients", command.OrderId, restock.Count);
    return persistenceResult;
  }
}
