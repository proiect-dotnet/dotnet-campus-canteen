using System.Security.Claims;
using dotnet_campus_canteen.Features.Common;
using dotnet_campus_canteen.Features.Orders.GetOrderReadyTime;
using Microsoft.AspNetCore.Http.HttpResults;

namespace dotnet_campus_canteen.Features.Me.GetMyOrderReadyTime;

public class GetMyOrderReadyTimeEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapGet("/orders/{id:guid}/ready-time", Handle);
  }

  private static async Task<Results<Ok<GetOrderReadyTimeResponse>, BadRequest<string>, NotFound<string>, Conflict<string>>> Handle(
      Guid id,
      ClaimsPrincipal user,
      IQueryHandler<GetMyOrderReadyTimeQuery, GetOrderReadyTimeResponse> handler)
  {
    var result = await handler.HandleAsync(new GetMyOrderReadyTimeQuery(user.GetUserId(), id));
    if (result.IsFailure)
    {
      return result.Error!.ToHttpResult<Ok<GetOrderReadyTimeResponse>>();
    }

    return TypedResults.Ok(result.Value);
  }
}
