using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.Ingredients;
using dotnet_campus_canteen.Domain.MenuItems;
using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Domain.Stocks;
using dotnet_campus_canteen.Domain.Students;
using dotnet_campus_canteen.Features.Common;
using Microsoft.Extensions.Options;

namespace dotnet_campus_canteen.Features.Orders.CreateOrder;

public class CreateOrderHandler : ICommandHandler<CreateOrderCommand, CreateOrderResponse>
{
  private readonly IOrderRepository _orderRepo;
  private readonly IStudentRepository _studentRepo;
  private readonly IMenuItemRepository _menuItemRepo;
  private readonly IStockRepository _stockRepo;
  private readonly ILogger<CreateOrderHandler> _logger;
  private readonly int _maxOrdersPerWindow;
  private readonly TimeProvider _timeProvider;

  public static readonly TimeOnly OrderCutoff = new(10, 0);

  public CreateOrderHandler(
      IOrderRepository orderRepo,
      IStudentRepository studentRepo,
      IMenuItemRepository menuItemRepo,
      IStockRepository stockRepo,
      ILogger<CreateOrderHandler> logger,
      TimeProvider timeProvider,
      IOptions<PickupWindowOptions>? options = null)
  {
    _orderRepo = orderRepo;
    _studentRepo = studentRepo;
    _menuItemRepo = menuItemRepo;
    _stockRepo = stockRepo;
    _logger = logger;
    _timeProvider = timeProvider;
    var configuredLimit = options?.Value?.MaxOrdersPerWindow;
    _maxOrdersPerWindow = configuredLimit is >= 15 and <= 25
        ? configuredLimit.Value
        : PickupWindowAvailabilityService.DefaultMaxOrdersPerWindow;
  }

  public async Task<Result<CreateOrderResponse>> HandleAsync(CreateOrderCommand command)
  {
    _logger.LogInformation("Creating new Order for Student {StudentId}", command.StudentId);

    // Orders close at 10:00 on the same day
    var now = _timeProvider.GetLocalNow();
    if (TimeOnly.FromTimeSpan(now.TimeOfDay) >= OrderCutoff)
    {
      var error = new Error(
        "OrdersClosedForToday",
        $"Orders close at {OrderCutoff} each day. Current time: {now:HH:mm}");
      _logger.LogWarning("Cannot place order after {Cutoff}: {Message}", OrderCutoff, error.Message);
      return Result.Failure<CreateOrderResponse>(error);
    }

    var student = await _studentRepo.GetByIdAsync(command.StudentId);
    if (student is null)
    {
      var error = new Error("StudentNotFound", $"Student with ID {command.StudentId} was not found");
      _logger.LogWarning("Student with ID {StudentId} not found: {Message}", command.StudentId, error.Message);
      return Result.Failure<CreateOrderResponse>(error);
    }

    var start = command.PickupWindow?.Start ?? command.Start ?? default;
    var end = command.PickupWindow?.End ?? command.End ?? default;
    var pickupWindowResult = PickupWindow.Create(start, end);
    if (pickupWindowResult.IsFailure)
    {
      _logger.LogWarning("Invalid PickupWindow for Order: {Message}", pickupWindowResult.Error!.Message);
      return Result.Failure<CreateOrderResponse>(pickupWindowResult.Error!);
    }

    var pickupWindow = pickupWindowResult.Value;

    var existingOrders = await _orderRepo.GetAllAsync();
    if (PickupWindowAvailabilityService.IsWindowCrowded(pickupWindow, existingOrders, _maxOrdersPerWindow))
    {
      var closestWindow = PickupWindowAvailabilityService.FindClosestAvailableWindow(
          pickupWindow, existingOrders, _maxOrdersPerWindow, DateTime.UtcNow);

      var error = closestWindow is not null
          ? new Error("PickupWindowCrowded", $"Pickup window is too crowded. Closest available pickup window is {closestWindow.Start:s} - {closestWindow.End:s} | Provided Start: {pickupWindow.Start:s}, End: {pickupWindow.End:s}")
          : new Error("PickupWindowCrowded", $"Pickup window is too crowded | Provided Start: {pickupWindow.Start:s}, End: {pickupWindow.End:s}");

      _logger.LogWarning("PickupWindow {PickupWindow} is too crowded for Order: {Message}", pickupWindow, error.Message);
      return Result.Failure<CreateOrderResponse>(error);
    }

    var requestedMenuItemIds = command.Lines?.Select(l => l.MenuItemId).Distinct().ToList() ?? [];
    var allMenuItems = await _menuItemRepo.GetAllAsync();
    var menuItemsMap = allMenuItems.Where(m => requestedMenuItemIds.Contains(m.Id)).ToDictionary(m => m.Id);

    var orderLines = new List<OrderLine>();
    if (command.Lines is not null)
    {
      foreach (var line in command.Lines)
      {
        if (!menuItemsMap.TryGetValue(line.MenuItemId, out var menuItem))
        {
          var notFoundError = new Error("MenuItemNotFound", $"MenuItem with ID {line.MenuItemId} was not found");
          _logger.LogWarning("MenuItem with ID {MenuItemId} not found: {Message}", line.MenuItemId, notFoundError.Message);
          return Result.Failure<CreateOrderResponse>(notFoundError);
        }

        if (line.RemovedIngredients is not null && line.RemovedIngredients.Count > 0)
        {
          var availableIngredients = menuItem.Ingredients.ToList();
          foreach (var removed in line.RemovedIngredients)
          {
            if (!availableIngredients.Remove(removed))
            {
              var error = new Error("InvalidRemovedIngredient", $"Cannot remove ingredient '{removed}' because it is not part of MenuItem '{menuItem.Name}'");
              _logger.LogWarning("Invalid removed ingredient for MenuItem {MenuItemId}: {Message}", line.MenuItemId, error.Message);
              return Result.Failure<CreateOrderResponse>(error);
            }
          }
        }

        var lineResult = OrderLine.Create(Guid.NewGuid(), line.MenuItemId, line.Quantity, menuItem.Price, line.RemovedIngredients);
        if (lineResult.IsFailure)
        {
          _logger.LogWarning("Invalid OrderLine: {Message}", lineResult.Error!.Message);
          return Result.Failure<CreateOrderResponse>(lineResult.Error!);
        }

        orderLines.Add(lineResult.Value);
      }
    }

    // Calculate required stocks for remaining ingredients
    var requiredStocks = new Dictionary<Ingredient, int>();
    if (command.Lines is not null)
    {
      foreach (var line in command.Lines)
      {
        var menuItem = menuItemsMap[line.MenuItemId];
        var remainingIngredients = menuItem.Ingredients.ToList();
        if (line.RemovedIngredients is not null)
        {
          foreach (var removed in line.RemovedIngredients)
          {
            remainingIngredients.Remove(removed);
          }
        }

        foreach (var ing in remainingIngredients)
        {
          requiredStocks[ing] = requiredStocks.GetValueOrDefault(ing, 0) + line.Quantity;
        }
      }
    }

    // Deduct stock atomically
    if (!_stockRepo.TryDeductStocks(requiredStocks, out var missingIngredient, out var availableQty))
    {
      var error = new Error("InsufficientStock", $"Not enough stock for ingredient '{missingIngredient}'. Required: {requiredStocks[missingIngredient]}, Available: {availableQty}");
      _logger.LogWarning("Insufficient stock for Order creation: {Message}", error.Message);
      return Result.Failure<CreateOrderResponse>(error);
    }

    var newId = Guid.NewGuid();
    var orderResult = Order.Create(newId, command.StudentId, pickupWindow, orderLines);
    if (orderResult.IsFailure)
    {
      // Rollback deducted stock
      foreach (var (ing, needed) in requiredStocks)
      {
        _stockRepo.AddStock(ing, needed);
      }
      _logger.LogWarning("Failed to create Order: {Message}", orderResult.Error!.Message);
      return Result.Failure<CreateOrderResponse>(orderResult.Error!);
    }

    var order = orderResult.Value;
    var addResult = await _orderRepo.AddAsync(order);
    if (addResult.IsFailure)
    {
      // Rollback deducted stock
      foreach (var (ing, needed) in requiredStocks)
      {
        _stockRepo.AddStock(ing, needed);
      }
      _logger.LogWarning("Failed to create Order with ID {OrderId}: {Message}", order.Id, addResult.Error!.Message);
      return Result.Failure<CreateOrderResponse>(addResult.Error!);
    }

    _logger.LogInformation("Successfully created Order with ID {OrderId}", order.Id);

    var response = MapToResponse(order);
    return Result.Success(response);
  }

  private static CreateOrderResponse MapToResponse(Order order)
  {
    var pickupDto = new OrderPickupWindowDto(order.PickupWindow.Start, order.PickupWindow.End);
    var lineDtos = order.Lines.Select(l => new OrderLineDto(l.MenuItemId, l.Quantity, l.UnitPrice.Value, l.UnitPrice.Currency, l.RemovedIngredients)).ToList();
    var totalDto = new OrderPriceDto(order.Total.Value, order.Total.Currency);
    return new CreateOrderResponse(order.Id, order.StudentId, pickupDto, order.Status, lineDtos, totalDto);
  }
}
