using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.Ingredients;
using dotnet_campus_canteen.Domain.MenuItems;
using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Domain.Stocks;
using dotnet_campus_canteen.Features.Common;

namespace dotnet_campus_canteen.Features.Orders.RemoveIngredientFromOrder;

public class RemoveIngredientFromOrderHandler : ICommandHandler<RemoveIngredientFromOrderCommand, RemoveIngredientFromOrderResponse>
{
  private readonly IOrderRepository _orderRepo;
  private readonly IMenuItemRepository _menuItemRepo;
  private readonly IStockRepository _stockRepo;
  private readonly ILogger<RemoveIngredientFromOrderHandler> _logger;

  public RemoveIngredientFromOrderHandler(
      IOrderRepository orderRepo,
      IMenuItemRepository menuItemRepo,
      IStockRepository stockRepo,
      ILogger<RemoveIngredientFromOrderHandler> logger)
  {
    _orderRepo = orderRepo;
    _menuItemRepo = menuItemRepo;
    _stockRepo = stockRepo;
    _logger = logger;
  }

  public async Task<Result<RemoveIngredientFromOrderResponse>> HandleAsync(RemoveIngredientFromOrderCommand command)
  {
    _logger.LogInformation("Removing ingredient {Ingredient} from MenuItem {MenuItemId} in Order {OrderId}", command.Ingredient, command.MenuItemId, command.OrderId);

    var order = await _orderRepo.GetByIdAsync(command.OrderId);
    if (order is null)
    {
      var error = new Error("OrderNotFound", $"Order with ID {command.OrderId} was not found");
      _logger.LogWarning("Order with ID {OrderId} not found: {Message}", command.OrderId, error.Message);
      return Result.Failure<RemoveIngredientFromOrderResponse>(error);
    }

    var line = order.Lines.FirstOrDefault(l => l.MenuItemId == command.MenuItemId || l.Id == command.MenuItemId);
    if (line is null)
    {
      var error = new Error("OrderLineNotFound", $"MenuItem with ID {command.MenuItemId} was not found in Order {command.OrderId}");
      _logger.LogWarning("Order line for MenuItem {MenuItemId} not found in Order {OrderId}: {Message}", command.MenuItemId, command.OrderId, error.Message);
      return Result.Failure<RemoveIngredientFromOrderResponse>(error);
    }

    var menuItem = await _menuItemRepo.GetByIdAsync(line.MenuItemId);
    if (menuItem is null)
    {
      var error = new Error("MenuItemNotFound", $"MenuItem with ID {line.MenuItemId} was not found");
      _logger.LogWarning("MenuItem with ID {MenuItemId} not found: {Message}", line.MenuItemId, error.Message);
      return Result.Failure<RemoveIngredientFromOrderResponse>(error);
    }

    var removeResult = order.RemoveIngredientFromLine(line.MenuItemId, command.Ingredient, menuItem);
    if (removeResult.IsFailure)
    {
      _logger.LogWarning("Failed to remove ingredient {Ingredient} from MenuItem {MenuItemId} in Order {OrderId}: {Message}",
        command.Ingredient, command.MenuItemId, command.OrderId, removeResult.Error!.Message);
      return Result.Failure<RemoveIngredientFromOrderResponse>(removeResult.Error!);
    }

    var updateResult = await _orderRepo.UpdateAsync(order);
    if (updateResult.IsFailure)
    {
      _logger.LogWarning("Failed to update Order with ID {OrderId} in database: {Message}", command.OrderId, updateResult.Error!.Message);
      return Result.Failure<RemoveIngredientFromOrderResponse>(updateResult.Error!);
    }

    // Refund deducted stock since ingredient is no longer needed
    _stockRepo.AddStock(command.Ingredient, line.Quantity);

    _logger.LogInformation("Successfully removed ingredient {Ingredient} from MenuItem {MenuItemId} in Order {OrderId}", command.Ingredient, command.MenuItemId, command.OrderId);

    return Result.Success(new RemoveIngredientFromOrderResponse(order.Id, line.MenuItemId, command.Ingredient, line.RemovedIngredients));
  }
}
