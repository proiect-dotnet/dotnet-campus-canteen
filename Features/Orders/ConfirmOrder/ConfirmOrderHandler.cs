using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.MenuItems;
using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Domain.ReadyTimes;
using dotnet_campus_canteen.Features.Common;

namespace dotnet_campus_canteen.Features.Orders.ConfirmOrder;

public class ConfirmOrderHandler : ICommandHandler<ConfirmOrderCommand, ConfirmOrderResponse>
{
  private readonly IOrderRepository _orderRepo;
  private readonly IMenuItemRepository _menuItemRepo;
  private readonly IReadyTimeEstimator _estimator;
  private readonly TimeProvider _timeProvider;
  private readonly ICanteenClock _clock;
  private readonly ILogger<ConfirmOrderHandler> _logger;
  private readonly IUnitOfWork? _unitOfWork;

  public ConfirmOrderHandler(
      IOrderRepository orderRepo,
      IMenuItemRepository menuItemRepo,
      IReadyTimeEstimator estimator,
      TimeProvider timeProvider,
      ILogger<ConfirmOrderHandler> logger,
      IUnitOfWork? unitOfWork = null,
      ICanteenClock? clock = null)
  {
    _orderRepo = orderRepo;
    _menuItemRepo = menuItemRepo;
    _estimator = estimator;
    _timeProvider = timeProvider;
    _clock = clock ?? dotnet_campus_canteen.Infrastructure.Time.CanteenClock.Default(timeProvider);
    _logger = logger;
    _unitOfWork = unitOfWork;
  }

  public async Task<Result<ConfirmOrderResponse>> HandleAsync(ConfirmOrderCommand command)
  {
    _logger.LogInformation("Confirming Order with ID {Id}", command.Id);
    var order = await _orderRepo.GetByIdAsync(command.Id);
    if (order is null)
    {
      var error = new Error("OrderNotFound", $"Order with ID {command.Id} was not found");
      _logger.LogWarning("Order with ID {Id} not found: {Message}", command.Id, error.Message);
      return Result.Failure<ConfirmOrderResponse>(error);
    }

    var allOrders = await _orderRepo.GetByStatusesAsync([OrderStatus.Cooking, OrderStatus.AlmostReady]);
    var ordersInQueue = allOrders.Count(o => o.Id != order.Id && (o.Status == OrderStatus.Cooking || o.Status == OrderStatus.AlmostReady));

    var menuItemIds = order.Lines.Select(line => line.MenuItemId).Distinct().ToList();
    var menuItems = await _menuItemRepo.GetByIdsAsync(menuItemIds);
    var menuItemsMap = menuItems.ToDictionary(m => m.Id);

    var now = _timeProvider.GetUtcNow();
    // Hour-of-day for the ready-time model is the canteen's local hour (the model was
    // trained on local hours), not the server's UTC hour.
    var input = ReadyTimeInput.FromOrder(order, menuItemsMap, ordersInQueue, _clock.Now().Hour);
    var estimate = _estimator.Estimate(input);

    var confirmResult = order.Confirm(now, estimate);
    if (confirmResult.IsFailure)
    {
      _logger.LogWarning("Failed to confirm Order with ID {Id}: {Message}", command.Id, confirmResult.Error!.Message);
      return Result.Failure<ConfirmOrderResponse>(confirmResult.Error!);
    }

    async Task<Result<ConfirmOrderResponse>> PersistAsync()
    {
      var updateResult = await _orderRepo.UpdateAsync(order);
      if (updateResult.IsFailure)
      {
        _logger.LogWarning("Failed to update Order with ID {Id} in database: {Message}", command.Id, updateResult.Error!.Message);
        return Result.Failure<ConfirmOrderResponse>(updateResult.Error!);
      }

      return Result.Success(new ConfirmOrderResponse(order.Id, order.Status, order.ConfirmedAt, order.EstimatedReadyFrom, order.EstimatedReadyTo));
    }

    var persistenceResult = _unitOfWork is null
        ? await PersistAsync()
        : await _unitOfWork.ExecuteAsync(PersistAsync);
    if (persistenceResult.IsFailure)
    {
      return persistenceResult;
    }

    _logger.LogInformation("Successfully confirmed Order with ID {Id}, estimated ready between {From} and {To} minutes (queue: {Queue})",
      command.Id, estimate.FromMinutes, estimate.ToMinutes, ordersInQueue);
    return persistenceResult;
  }
}
