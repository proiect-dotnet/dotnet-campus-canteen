using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.MenuItems;
using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Domain.Stocks;
using dotnet_campus_canteen.Features.Common;

namespace dotnet_campus_canteen.Features.Orders.CancelOrder;

public class CancelOrderHandler : ICommandHandler<CancelOrderCommand, CancelOrderResponse>
{
  private readonly IOrderRepository _orderRepo;
  private readonly IMenuItemRepository _menuItemRepo;
  private readonly IStockRepository _stockRepo;
  private readonly ILogger<CancelOrderHandler> _logger;

  public CancelOrderHandler(
      IOrderRepository orderRepo,
      IMenuItemRepository menuItemRepo,
      IStockRepository stockRepo,
      ILogger<CancelOrderHandler> logger)
  {
    _orderRepo = orderRepo;
    _menuItemRepo = menuItemRepo;
    _stockRepo = stockRepo;
    _logger = logger;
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

    var cancelResult = order.Cancel();
    if (cancelResult.IsFailure)
    {
      _logger.LogWarning("Failed to cancel Order with ID {Id}: {Message}", command.Id, cancelResult.Error!.Message);
      return Result.Failure<CancelOrderResponse>(cancelResult.Error!);
    }

    // Restock ingredients back into inventory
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

    var updateResult = await _orderRepo.UpdateAsync(order);
    if (updateResult.IsFailure)
    {
      _logger.LogWarning("Failed to update Order with ID {Id} in database: {Message}", command.Id, updateResult.Error!.Message);
      return Result.Failure<CancelOrderResponse>(updateResult.Error!);
    }

    _logger.LogInformation("Successfully cancelled Order with ID {Id}", command.Id);
    return Result.Success(MapToResponse(order));
  }

  private static CancelOrderResponse MapToResponse(Order order)
  {
    var pickupDto = new OrderPickupWindowDto(order.PickupWindow.Start, order.PickupWindow.End);
    var lineDtos = order.Lines.Select(l => new OrderLineDto(l.MenuItemId, l.Quantity, l.UnitPrice.Value, l.UnitPrice.Currency)).ToList();
    var totalDto = new OrderPriceDto(order.Total.Value, order.Total.Currency);
    return new CancelOrderResponse(order.Id, order.StudentId, pickupDto, order.Status, lineDtos, totalDto);
  }
}
