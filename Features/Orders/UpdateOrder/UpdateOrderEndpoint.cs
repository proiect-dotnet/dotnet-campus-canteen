using Microsoft.AspNetCore.Mvc;
using dotnet_campus_canteen.Features.Common;
using Microsoft.AspNetCore.Http.HttpResults;

namespace dotnet_campus_canteen.Features.Orders.UpdateOrder;

public class UpdateOrderEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapPut("/{id:guid}", Handle);
  }

  private static async Task<Results<Ok<UpdateOrderResponse>, BadRequest<string>, NotFound<string>, Conflict<string>>> Handle(
      Guid id,
      UpdateOrderRequest request,
      [FromServices] ICommandHandler<UpdateOrderCommand, UpdateOrderResponse> handler
      )
  {
    var command = new UpdateOrderCommand(id, request.Status);
    var result = await handler.HandleAsync(command);
    if (result.IsFailure)
    {
      return result.Error!.ToHttpResult<Ok<UpdateOrderResponse>>();
    }

    return TypedResults.Ok(result.Value);
  }
}
