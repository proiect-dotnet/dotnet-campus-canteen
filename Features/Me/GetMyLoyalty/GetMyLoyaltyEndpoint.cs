using System.Security.Claims;
using dotnet_campus_canteen.Features.Common;
using Microsoft.AspNetCore.Http.HttpResults;

namespace dotnet_campus_canteen.Features.Me.GetMyLoyalty;

public class GetMyLoyaltyEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapGet("/loyalty", Handle);
  }

  private static async Task<Results<Ok<GetMyLoyaltyResponse>, BadRequest<string>, NotFound<string>, Conflict<string>>> Handle(
      ClaimsPrincipal user,
      IQueryHandler<GetMyLoyaltyQuery, GetMyLoyaltyResponse> handler)
  {
    var result = await handler.HandleAsync(new GetMyLoyaltyQuery(user.GetUserId()));
    if (result.IsFailure)
    {
      return result.Error!.ToHttpResult<Ok<GetMyLoyaltyResponse>>();
    }

    return TypedResults.Ok(result.Value);
  }
}
