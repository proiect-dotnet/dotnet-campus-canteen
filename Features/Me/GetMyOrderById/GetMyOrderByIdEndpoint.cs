using System.Security.Claims;
using dotnet_campus_canteen.Features.Common;
using dotnet_campus_canteen.Features.Orders.GetOrderById;
using Microsoft.AspNetCore.Http.HttpResults;

namespace dotnet_campus_canteen.Features.Me.GetMyOrderById;

public class GetMyOrderByIdEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapGet("/orders/{id:guid}", Handle);
  }

  private static async Task<Results<Ok<GetOrderByIdResponse>, BadRequest<string>, NotFound<string>, Conflict<string>>> Handle(
      Guid id,
      ClaimsPrincipal user,
      IQueryHandler<GetMyOrderByIdQuery, GetOrderByIdResponse> handler)
  {
    var result = await handler.HandleAsync(new GetMyOrderByIdQuery(user.GetUserId(), id));
    if (result.IsFailure)
    {
      return result.Error!.ToHttpResult<Ok<GetOrderByIdResponse>>();
    }

    return TypedResults.Ok(result.Value);
  }
}
