using Microsoft.AspNetCore.Mvc;
using dotnet_campus_canteen.Features.Common;
using Microsoft.AspNetCore.Http.HttpResults;

namespace dotnet_campus_canteen.Features.Students.GetStudentById;

public class GetStudentByIdEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapGet("/{id:guid}", Handle);
  }

  private static async Task<Results<Ok<GetStudentByIdResponse>, BadRequest<string>, NotFound<string>, Conflict<string>>> Handle(
      Guid id,
      [FromServices] IQueryHandler<GetStudentByIdQuery, GetStudentByIdResponse> handler
      )
  {
    var result = await handler.HandleAsync(new GetStudentByIdQuery(id));
    if (result.IsFailure)
    {
      return result.Error!.ToHttpResult<Ok<GetStudentByIdResponse>>();
    }

    return TypedResults.Ok(result.Value);
  }
}
