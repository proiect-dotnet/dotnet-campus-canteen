using Microsoft.AspNetCore.Mvc;
using dotnet_campus_canteen.Features.Common;
using Microsoft.AspNetCore.Http.HttpResults;

namespace dotnet_campus_canteen.Features.Orders.CancelOrder;

public class CancelOrderEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapPost("/{id:guid}/cancel", Handle);
  }

  public static async Task<Results<Ok<CancelOrderResponse>, BadRequest<string>, NotFound<string>, Conflict<string>>> Handle(
      Guid id,
      [FromServices] ICommandHandler<CancelOrderCommand, CancelOrderResponse> handler)
  {
    var command = new CancelOrderCommand(id);
    var result = await handler.HandleAsync(command);
    if (result.IsFailure)
    {
      return result.Error!.ToHttpResult<Ok<CancelOrderResponse>>();
    }

    return TypedResults.Ok(result.Value);
  }
}
