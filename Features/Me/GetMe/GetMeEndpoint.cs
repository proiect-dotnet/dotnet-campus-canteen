using System.Security.Claims;
using dotnet_campus_canteen.Features.Common;
using Microsoft.AspNetCore.Http.HttpResults;

namespace dotnet_campus_canteen.Features.Me.GetMe;

public class GetMeEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapGet("/", Handle);
  }

  private static async Task<Results<Ok<GetMeResponse>, BadRequest<string>, NotFound<string>, Conflict<string>>> Handle(
      ClaimsPrincipal user,
      IQueryHandler<GetMeQuery, GetMeResponse> handler)
  {
    var result = await handler.HandleAsync(new GetMeQuery(user.GetUserId(), user.GetUsername(), user.GetFirstName(), user.GetLastName(), user.GetRoles()));
    if (result.IsFailure)
    {
      return result.Error!.ToHttpResult<Ok<GetMeResponse>>();
    }

    return TypedResults.Ok(result.Value);
  }
}
