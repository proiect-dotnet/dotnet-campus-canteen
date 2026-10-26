using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.Orders;
using Microsoft.AspNetCore.Http.HttpResults;

namespace dotnet_campus_canteen.Features.Orders.UpdateOrder;

public class UpdateOrderEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapPut("/{id:guid}", Handle);
  }

  private static async Task<Results<Ok<UpdateOrderResponse>, NotFound, BadRequest<string>>> Handle(
      Guid id,
      UpdateOrderRequest request,
      IOrderRepository repo,
      ILogger<UpdateOrderEndpoint> logger
      )
  {
    logger.LogInformation("Updating Order with ID {Id} to Status {Status}", id, request.Status);
    var order = await repo.GetByIdAsync(id);
    if (order is null)
    {
      logger.LogWarning("Order with ID {Id} not found", id);
      return TypedResults.NotFound();
    }

    Result transitionResult = request.Status switch
    {
      OrderStatus.Cancelled => order.Cancel(),
      OrderStatus.PickedUp => order.MarkPickedUp(),
      OrderStatus.NoShow => order.MarkNoShow(),
      _ => Result.Failure(new Error("InvalidOrderStatusTransition", $"Invalid order status transition to {request.Status}"))
    };

    if (transitionResult.IsFailure)
    {
      logger.LogWarning("Invalid order status transition for Order {Id}: {Message}", id, transitionResult.Error!.Message);
      return TypedResults.BadRequest(transitionResult.Error!.Message);
    }

    var updateResult = await repo.UpdateAsync(order);
    if (updateResult.IsFailure)
    {
      logger.LogWarning("Failed to update Order with ID {Id} in database: {Message}", id, updateResult.Error!.Message);
      return TypedResults.BadRequest(updateResult.Error!.Message);
    }

    logger.LogInformation("Successfully updated Order with ID {Id}", id);

    var response = MapToResponse(order);
    return TypedResults.Ok(response);
  }

  private static UpdateOrderResponse MapToResponse(Order order)
  {
    var pickupDto = new OrderPickupWindowDto(order.PickupWindow.Start, order.PickupWindow.End);
    var lineDtos = order.Lines.Select(l => new OrderLineDto(l.MenuItemId, l.Quantity, l.UnitPrice.Value, l.UnitPrice.Currency)).ToList();
    var totalDto = new OrderPriceDto(order.Total.Value, order.Total.Currency);
    return new UpdateOrderResponse(order.Id, order.StudentId, pickupDto, order.Status, lineDtos, totalDto);
  }
}
