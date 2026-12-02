using System.Security.Claims;
using dotnet_campus_canteen.Features.Common;
using dotnet_campus_canteen.Features.Orders.CancelOrder;
using Microsoft.AspNetCore.Http.HttpResults;

namespace dotnet_campus_canteen.Features.Me.CancelMyOrder;

public class CancelMyOrderEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapPost("/orders/{id:guid}/cancel", Handle);
  }

  private static async Task<Results<Ok<CancelOrderResponse>, BadRequest<string>, NotFound<string>, Conflict<string>>> Handle(
      Guid id,
      ClaimsPrincipal user,
      ICommandHandler<CancelMyOrderCommand, CancelOrderResponse> handler)
  {
    var result = await handler.HandleAsync(new CancelMyOrderCommand(user.GetUserId(), id));
    if (result.IsFailure)
    {
      return result.Error!.ToHttpResult<Ok<CancelOrderResponse>>();
    }

    return TypedResults.Ok(result.Value);
  }
}
