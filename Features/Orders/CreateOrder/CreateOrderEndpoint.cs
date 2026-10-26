using dotnet_campus_canteen.Domain.MenuItems;
using dotnet_campus_canteen.Domain.Orders;
using dotnet_campus_canteen.Domain.Students;
using Microsoft.AspNetCore.Http.HttpResults;

namespace dotnet_campus_canteen.Features.Orders.CreateOrder;

public class CreateOrderEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapPost("/", Handle);
  }

  private static async Task<Results<Created<CreateOrderResponse>, NotFound<string>, BadRequest<string>>> Handle(
      CreateOrderRequest request,
      IOrderRepository orderRepo,
      IStudentRepository studentRepo,
      IMenuItemRepository menuItemRepo,
      ILogger<CreateOrderEndpoint> logger
      )
  {
    logger.LogInformation("Creating new Order for Student {StudentId}", request.StudentId);

    // Consistency decision: return 404 NotFound when a referenced entity does not exist
    var student = await studentRepo.GetByIdAsync(request.StudentId);
    if (student is null)
    {
      logger.LogWarning("Student with ID {StudentId} not found", request.StudentId);
      return TypedResults.NotFound($"Student with ID {request.StudentId} not found");
    }

    var start = request.PickupWindow?.Start ?? request.Start ?? default;
    var end = request.PickupWindow?.End ?? request.End ?? default;
    var pickupWindowResult = PickupWindow.Create(start, end);
    if (pickupWindowResult.IsFailure)
    {
      logger.LogWarning("Invalid PickupWindow for Order: {Message}", pickupWindowResult.Error!.Message);
      return TypedResults.BadRequest(pickupWindowResult.Error!.Message);
    }

    var orderLines = new List<OrderLine>();
    if (request.Lines is not null)
    {
      foreach (var line in request.Lines)
      {
        var menuItem = await menuItemRepo.GetByIdAsync(line.MenuItemId);
        if (menuItem is null)
        {
          logger.LogWarning("MenuItem with ID {MenuItemId} not found", line.MenuItemId);
          return TypedResults.NotFound($"MenuItem with ID {line.MenuItemId} not found");
        }

        var lineResult = OrderLine.Create(Guid.NewGuid(), line.MenuItemId, line.Quantity, menuItem.Price);
        if (lineResult.IsFailure)
        {
          logger.LogWarning("Invalid OrderLine: {Message}", lineResult.Error!.Message);
          return TypedResults.BadRequest(lineResult.Error!.Message);
        }

        orderLines.Add(lineResult.Value);
      }
    }

    var newId = Guid.NewGuid();
    var orderResult = Order.Create(newId, request.StudentId, pickupWindowResult.Value, orderLines);
    if (orderResult.IsFailure)
    {
      logger.LogWarning("Failed to create Order: {Message}", orderResult.Error!.Message);
      return TypedResults.BadRequest(orderResult.Error!.Message);
    }

    var order = orderResult.Value;
    var addResult = await orderRepo.AddAsync(order);
    if (addResult.IsFailure)
    {
      logger.LogWarning("Failed to create Order with ID {OrderId}: {Message}", order.Id, addResult.Error!.Message);
      return TypedResults.BadRequest(addResult.Error!.Message);
    }

    logger.LogInformation("Successfully created Order with ID {OrderId}", order.Id);

    var response = MapToResponse(order);
    return TypedResults.Created($"/api/v1/orders/{order.Id}", response);
  }

  private static CreateOrderResponse MapToResponse(Order order)
  {
    var pickupDto = new OrderPickupWindowDto(order.PickupWindow.Start, order.PickupWindow.End);
    var lineDtos = order.Lines.Select(l => new OrderLineDto(l.MenuItemId, l.Quantity, l.UnitPrice.Value, l.UnitPrice.Currency)).ToList();
    var totalDto = new OrderPriceDto(order.Total.Value, order.Total.Currency);
    return new CreateOrderResponse(order.Id, order.StudentId, pickupDto, order.Status, lineDtos, totalDto);
  }
}
