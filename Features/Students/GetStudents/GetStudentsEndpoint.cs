using Microsoft.AspNetCore.Mvc;
using dotnet_campus_canteen.Features.Common;
using Microsoft.AspNetCore.Http.HttpResults;

namespace dotnet_campus_canteen.Features.Students.GetStudents;

public class GetStudentsEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapGet("/", Handle);
  }

  private static async Task<Results<Ok<IReadOnlyList<GetStudentsResponse>>, BadRequest<string>, NotFound<string>, Conflict<string>>> Handle(
      [FromServices] IQueryHandler<GetStudentsQuery, IReadOnlyList<GetStudentsResponse>> handler
      )
  {
    var result = await handler.HandleAsync(new GetStudentsQuery());
    if (result.IsFailure)
    {
      return result.Error!.ToHttpResult<Ok<IReadOnlyList<GetStudentsResponse>>>();
    }

    return TypedResults.Ok(result.Value);
  }
}
