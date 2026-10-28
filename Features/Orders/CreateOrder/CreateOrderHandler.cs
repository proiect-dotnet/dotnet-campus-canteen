using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.MenuItems;
using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Domain.Students;
using dotnet_campus_canteen.Features.Common;

namespace dotnet_campus_canteen.Features.Orders.CreateOrder;

public class CreateOrderHandler : ICommandHandler<CreateOrderCommand, CreateOrderResponse>
{
  private readonly IOrderRepository _orderRepo;
  private readonly IStudentRepository _studentRepo;
  private readonly IMenuItemRepository _menuItemRepo;
  private readonly ILogger<CreateOrderHandler> _logger;

  public CreateOrderHandler(
      IOrderRepository orderRepo,
      IStudentRepository studentRepo,
      IMenuItemRepository menuItemRepo,
      ILogger<CreateOrderHandler> logger)
  {
    _orderRepo = orderRepo;
    _studentRepo = studentRepo;
    _menuItemRepo = menuItemRepo;
    _logger = logger;
  }

  public async Task<Result<CreateOrderResponse>> HandleAsync(CreateOrderCommand command)
  {
    _logger.LogInformation("Creating new Order for Student {StudentId}", command.StudentId);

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

        var lineResult = OrderLine.Create(Guid.NewGuid(), line.MenuItemId, line.Quantity, menuItem.Price);
        if (lineResult.IsFailure)
        {
          _logger.LogWarning("Invalid OrderLine: {Message}", lineResult.Error!.Message);
          return Result.Failure<CreateOrderResponse>(lineResult.Error!);
        }

        orderLines.Add(lineResult.Value);
      }
    }

    var newId = Guid.NewGuid();
    var orderResult = Order.Create(newId, command.StudentId, pickupWindowResult.Value, orderLines);
    if (orderResult.IsFailure)
    {
      _logger.LogWarning("Failed to create Order: {Message}", orderResult.Error!.Message);
      return Result.Failure<CreateOrderResponse>(orderResult.Error!);
    }

    var order = orderResult.Value;
    var addResult = await _orderRepo.AddAsync(order);
    if (addResult.IsFailure)
    {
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
    var lineDtos = order.Lines.Select(l => new OrderLineDto(l.MenuItemId, l.Quantity, l.UnitPrice.Value, l.UnitPrice.Currency)).ToList();
    var totalDto = new OrderPriceDto(order.Total.Value, order.Total.Currency);
    return new CreateOrderResponse(order.Id, order.StudentId, pickupDto, order.Status, lineDtos, totalDto);
  }
}
