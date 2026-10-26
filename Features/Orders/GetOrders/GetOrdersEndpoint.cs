using dotnet_campus_canteen.Domain.Orders;
using Microsoft.AspNetCore.Http.HttpResults;

namespace dotnet_campus_canteen.Features.Orders.GetOrders;

public class GetOrdersEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapGet("/", Handle);
  }

  private static async Task<Ok<List<GetOrdersResponse>>> Handle(
      Guid? studentId,
      IOrderRepository repo,
      ILogger<GetOrdersEndpoint> logger
      )
  {
    logger.LogInformation("Fetching Orders, filter studentId: {StudentId}", studentId);
    var orders = studentId.HasValue
      ? await repo.GetByStudentIdAsync(studentId.Value)
      : await repo.GetAllAsync();

    var response = orders.Select(MapToResponse).ToList();
    return TypedResults.Ok(response);
  }

  private static GetOrdersResponse MapToResponse(Order order)
  {
    var pickupDto = new OrderPickupWindowDto(order.PickupWindow.Start, order.PickupWindow.End);
    var lineDtos = order.Lines.Select(l => new OrderLineDto(l.MenuItemId, l.Quantity, l.UnitPrice.Value, l.UnitPrice.Currency)).ToList();
    var totalDto = new OrderPriceDto(order.Total.Value, order.Total.Currency);
    return new GetOrdersResponse(order.Id, order.StudentId, pickupDto, order.Status, lineDtos, totalDto);
  }
}
