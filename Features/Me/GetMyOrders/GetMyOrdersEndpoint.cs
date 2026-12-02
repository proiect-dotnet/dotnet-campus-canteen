using System.Security.Claims;
using dotnet_campus_canteen.Features.Common;
using dotnet_campus_canteen.Features.Orders.GetOrders;
using Microsoft.AspNetCore.Http.HttpResults;

namespace dotnet_campus_canteen.Features.Me.GetMyOrders;

public class GetMyOrdersEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapGet("/orders", Handle);
  }

  private static async Task<Results<Ok<IReadOnlyList<GetOrdersResponse>>, BadRequest<string>, NotFound<string>, Conflict<string>>> Handle(
      ClaimsPrincipal user,
      IQueryHandler<GetMyOrdersQuery, IReadOnlyList<GetOrdersResponse>> handler)
  {
    var result = await handler.HandleAsync(new GetMyOrdersQuery(user.GetUserId()));
    if (result.IsFailure)
    {
      return result.Error!.ToHttpResult<Ok<IReadOnlyList<GetOrdersResponse>>>();
    }

    return TypedResults.Ok(result.Value);
  }
}
