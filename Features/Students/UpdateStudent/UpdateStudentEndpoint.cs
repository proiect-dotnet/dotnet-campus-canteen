using Microsoft.AspNetCore.Mvc;
using dotnet_campus_canteen.Features.Common;
using Microsoft.AspNetCore.Http.HttpResults;

namespace dotnet_campus_canteen.Features.Students.UpdateStudent;

public class UpdateStudentEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapPut("/{id:guid}", Handle);
  }

  private static async Task<Results<Ok<UpdateStudentResponse>, BadRequest<string>, NotFound<string>, Conflict<string>>> Handle(
      Guid id,
      UpdateStudentRequest request,
      [FromServices] ICommandHandler<UpdateStudentCommand, UpdateStudentResponse> handler
      )
  {
    var result = await handler.HandleAsync(new UpdateStudentCommand(id, request.FirstName, request.LastName, request.PhoneNumber));
    if (result.IsFailure)
    {
      return result.Error!.ToHttpResult<Ok<UpdateStudentResponse>>();
    }

    return TypedResults.Ok(result.Value);
  }
}
