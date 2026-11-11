using Microsoft.AspNetCore.Mvc;
using dotnet_campus_canteen.Features.Common;
using Microsoft.AspNetCore.Http.HttpResults;

namespace dotnet_campus_canteen.Features.Orders.ConfirmOrder;

public class ConfirmOrderEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapPost("/{id:guid}/confirm", Handle);
  }

  private static async Task<Results<Ok<ConfirmOrderResponse>, BadRequest<string>, NotFound<string>, Conflict<string>>> Handle(
      Guid id,
      [FromServices] ICommandHandler<ConfirmOrderCommand, ConfirmOrderResponse> handler)
  {
    var result = await handler.HandleAsync(new ConfirmOrderCommand(id));
    if (result.IsFailure)
    {
      return result.Error!.ToHttpResult<Ok<ConfirmOrderResponse>>();
    }

    return TypedResults.Ok(result.Value);
  }
}
