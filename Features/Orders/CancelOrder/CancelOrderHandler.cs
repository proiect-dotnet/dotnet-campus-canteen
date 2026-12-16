using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.MenuItems;
using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Domain.Stocks;
using dotnet_campus_canteen.Features.Common;
using dotnet_campus_canteen.Features.Loyalty;
using dotnet_campus_canteen.Features.Orders.CreateOrder;
using dotnet_campus_canteen.Infrastructure.Time;

namespace dotnet_campus_canteen.Features.Orders.CancelOrder;

public class CancelOrderHandler : ICommandHandler<CancelOrderCommand, CancelOrderResponse>
{
  private readonly IOrderRepository _orderRepo;
  private readonly IMenuItemRepository _menuItemRepo;
  private readonly IStockRepository _stockRepo;
  private readonly ILogger<CancelOrderHandler> _logger;
  private readonly ICanteenClock _clock;
  private readonly IUnitOfWork? _unitOfWork;
  private readonly LoyaltyService? _loyaltyService;

  public CancelOrderHandler(
      IOrderRepository orderRepo,
      IMenuItemRepository menuItemRepo,
      IStockRepository stockRepo,
      ILogger<CancelOrderHandler> logger,
      TimeProvider timeProvider,
      IUnitOfWork? unitOfWork = null,
      LoyaltyService? loyaltyService = null,
      ICanteenClock? clock = null)
  {
    _orderRepo = orderRepo;
    _menuItemRepo = menuItemRepo;
    _stockRepo = stockRepo;
    _logger = logger;
    _clock = clock ?? CanteenClock.Default(timeProvider);
    _unitOfWork = unitOfWork;
    _loyaltyService = loyaltyService;
  }

  public async Task<Result<CancelOrderResponse>> HandleAsync(CancelOrderCommand command)
  {
    _logger.LogInformation("Cancelling Order with ID {Id}", command.Id);

    var order = await _orderRepo.GetByIdAsync(command.Id);
    if (order is null)
    {
      var error = new Error("OrderNotFound", $"Order with ID {command.Id} was not found");
      _logger.LogWarning("Order with ID {Id} not found: {Message}", command.Id, error.Message);
      return Result.Failure<CancelOrderResponse>(error);
    }

    // Cancelling is allowed only until the cutoff on the same day, in the canteen's
    // local time zone (not the server's, which is UTC in production).
    var now = _clock.Now();
    var pickupDate = DateOnly.FromDateTime(order.PickupWindow.Start.Date);
    var currentDate = DateOnly.FromDateTime(now.Date);
    if (pickupDate == currentDate && TimeOnly.FromTimeSpan(now.TimeOfDay) >= CreateOrderHandler.OrderCutoff)
    {
      var error = new Error(
        "CancellationClosedForToday",
        $"Order cancellation is only allowed before {CreateOrderHandler.OrderCutoff}. Current time: {now:HH:mm}");
      _logger.LogWarning("Cannot cancel order after {Cutoff}: {Message}", CreateOrderHandler.OrderCutoff, error.Message);
      return Result.Failure<CancelOrderResponse>(error);
    }

    var cancelResult = order.Cancel();
    if (cancelResult.IsFailure)
    {
      _logger.LogWarning("Failed to cancel Order with ID {Id}: {Message}", command.Id, cancelResult.Error!.Message);
      return Result.Failure<CancelOrderResponse>(cancelResult.Error!);
    }

    async Task<Result<CancelOrderResponse>> PersistAsync()
    {
      var menuItems = await _menuItemRepo.GetAllAsync();
      var menuItemsMap = menuItems.ToDictionary(m => m.Id);

      foreach (var line in order.Lines)
      {
        if (menuItemsMap.TryGetValue(line.MenuItemId, out var menuItem))
        {
          var remaining = menuItem.Ingredients.ToList();
          foreach (var removed in line.RemovedIngredients)
          {
            remaining.Remove(removed);
          }

          foreach (var ing in remaining)
          {
            await _stockRepo.AddStockAsync(ing, line.Quantity);
          }
        }
      }

      // Refund any loyalty points the order redeemed, in this same transaction (idempotent via the
      // ledger unique index). Staged before UpdateAsync so its SaveChanges writes the restock, the
      // order status change, and the refund account/ledger entries together.
      if (_loyaltyService is not null)
      {
        var refund = await _loyaltyService.RefundAsync(order);
        if (refund.IsFailure)
        {
          _logger.LogWarning("Failed to refund loyalty points for cancelled Order {Id}: {Message}", command.Id, refund.Error!.Message);
          return Result.Failure<CancelOrderResponse>(refund.Error!);
        }
      }

      var updateResult = await _orderRepo.UpdateAsync(order);
      if (updateResult.IsFailure)
      {
        _logger.LogWarning("Failed to update Order with ID {Id} in database: {Message}", command.Id, updateResult.Error!.Message);
        return Result.Failure<CancelOrderResponse>(updateResult.Error!);
      }

      return Result.Success(MapToResponse(order));
    }

    var persistenceResult = _unitOfWork is null
        ? await PersistAsync()
        : await _unitOfWork.ExecuteAsync(PersistAsync);
    if (persistenceResult.IsFailure)
    {
      return persistenceResult;
    }

    _logger.LogInformation("Successfully cancelled Order with ID {Id}", command.Id);
    return persistenceResult;
  }

  private static CancelOrderResponse MapToResponse(Order order)
  {
    var pickupDto = new OrderPickupWindowDto(order.PickupWindow.Start, order.PickupWindow.End);
    var lineDtos = order.Lines.Select(l => new OrderLineDto(l.MenuItemId, l.Quantity, l.UnitPrice.Value, l.UnitPrice.Currency)).ToList();
    var totalDto = new OrderPriceDto(order.Total.Value, order.Total.Currency);
    return new CancelOrderResponse(order.Id, order.StudentId, pickupDto, order.Status, lineDtos, totalDto);
  }
}
