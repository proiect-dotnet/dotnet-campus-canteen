using Microsoft.AspNetCore.Mvc;
using dotnet_campus_canteen.Features.Common;
using Microsoft.AspNetCore.Http.HttpResults;

namespace dotnet_campus_canteen.Features.Students.UpdateStudentFirstName;

public class UpdateStudentFirstNameEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapPatch("/{id:guid}/firstname", Handle);
  }

  private static async Task<Results<Ok<UpdateStudentFirstNameResponse>, BadRequest<string>, NotFound<string>, Conflict<string>>> Handle(
      Guid id,
      UpdateStudentFirstNameRequest request,
      [FromServices] ICommandHandler<UpdateStudentFirstNameCommand, UpdateStudentFirstNameResponse> handler
      )
  {
    var result = await handler.HandleAsync(new UpdateStudentFirstNameCommand(id, request.FirstName));
    if (result.IsFailure)
    {
      return result.Error!.ToHttpResult<Ok<UpdateStudentFirstNameResponse>>();
    }

    return TypedResults.Ok(result.Value);
  }
}
