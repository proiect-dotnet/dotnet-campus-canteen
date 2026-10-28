using dotnet_campus_canteen.Domain.Orders;
using Microsoft.AspNetCore.Http.HttpResults;

namespace dotnet_campus_canteen.Features.Orders.GetOrderById;

public class GetOrderByIdEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapGet("/{id:guid}", Handle);
  }

  private static async Task<Results<Ok<GetOrderByIdResponse>, NotFound<string>>> Handle(
      Guid id,
      IOrderRepository repo,
      ILogger<GetOrderByIdEndpoint> logger
      )
  {
    logger.LogInformation("Fetching Order with ID {Id}", id);
    var order = await repo.GetByIdAsync(id);
    if (order is null)
    {
      var message = $"Order with ID {id} was not found";
      logger.LogWarning("Order with ID {Id} not found: {Message}", id, message);
      return TypedResults.NotFound(message);
    }

    var response = MapToResponse(order);
    return TypedResults.Ok(response);
  }

  private static GetOrderByIdResponse MapToResponse(Order order)
  {
    var pickupDto = new OrderPickupWindowDto(order.PickupWindow.Start, order.PickupWindow.End);
    var lineDtos = order.Lines.Select(l => new OrderLineDto(l.MenuItemId, l.Quantity, l.UnitPrice.Value, l.UnitPrice.Currency)).ToList();
    var totalDto = new OrderPriceDto(order.Total.Value, order.Total.Currency);
    return new GetOrderByIdResponse(order.Id, order.StudentId, pickupDto, order.Status, lineDtos, totalDto);
  }
}
