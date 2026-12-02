using dotnet_campus_canteen.Features.Common;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace dotnet_campus_canteen.Features.Students.GetStudentPenaltyStatus;

public class GetStudentPenaltyStatusEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapGet("/{id:guid}/penalty-status", Handle);
  }

  private static async Task<Results<Ok<GetStudentPenaltyStatusResponse>, BadRequest<string>, NotFound<string>, Conflict<string>>> Handle(
    Guid id,
    [FromServices] IQueryHandler<GetStudentPenaltyStatusQuery, GetStudentPenaltyStatusResponse> handler)
  {
    var result = await handler.HandleAsync(new GetStudentPenaltyStatusQuery(id));
    if (result.IsFailure)
    {
      return result.Error!.ToHttpResult<Ok<GetStudentPenaltyStatusResponse>>();
    }

    return TypedResults.Ok(result.Value);
  }
}
