using Microsoft.AspNetCore.Mvc;
using dotnet_campus_canteen.Features.Common;
using Microsoft.AspNetCore.Http.HttpResults;

namespace dotnet_campus_canteen.Features.Students.GetStudentsByLastName;

public class GetStudentsByLastNameEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapGet("/lastname/{lastName}", Handle);
  }

  private static async Task<Results<Ok<IReadOnlyList<GetStudentsByLastNameResponse>>, BadRequest<string>, NotFound<string>, Conflict<string>>> Handle(
      string lastName,
      [FromServices] IQueryHandler<GetStudentsByLastNameQuery, IReadOnlyList<GetStudentsByLastNameResponse>> handler
      )
  {
    var result = await handler.HandleAsync(new GetStudentsByLastNameQuery(lastName));
    if (result.IsFailure)
    {
      return result.Error!.ToHttpResult<Ok<IReadOnlyList<GetStudentsByLastNameResponse>>>();
    }

    return TypedResults.Ok(result.Value);
  }
}
