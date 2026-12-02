using System.Security.Claims;
using dotnet_campus_canteen.Features.Common;
using dotnet_campus_canteen.Features.Students.GetStudentPenaltyStatus;
using Microsoft.AspNetCore.Http.HttpResults;

namespace dotnet_campus_canteen.Features.Me.GetMyPenaltyStatus;

public class GetMyPenaltyStatusEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapGet("/penalty-status", Handle);
  }

  private static async Task<Results<Ok<GetStudentPenaltyStatusResponse>, BadRequest<string>, NotFound<string>, Conflict<string>>> Handle(
      ClaimsPrincipal user,
      IQueryHandler<GetMyPenaltyStatusQuery, GetStudentPenaltyStatusResponse> handler)
  {
    var result = await handler.HandleAsync(new GetMyPenaltyStatusQuery(user.GetUserId()));
    if (result.IsFailure)
    {
      return result.Error!.ToHttpResult<Ok<GetStudentPenaltyStatusResponse>>();
    }

    return TypedResults.Ok(result.Value);
  }
}
