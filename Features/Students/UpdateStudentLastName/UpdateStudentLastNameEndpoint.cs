using Microsoft.AspNetCore.Mvc;
using dotnet_campus_canteen.Features.Common;
using Microsoft.AspNetCore.Http.HttpResults;

namespace dotnet_campus_canteen.Features.Students.UpdateStudentLastName;

public class UpdateStudentLastNameEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapPatch("/{id:guid}/lastname", Handle);
  }

  private static async Task<Results<Ok<UpdateStudentLastNameResponse>, BadRequest<string>, NotFound<string>, Conflict<string>>> Handle(
      Guid id,
      UpdateStudentLastNameRequest request,
      [FromServices] ICommandHandler<UpdateStudentLastNameCommand, UpdateStudentLastNameResponse> handler
      )
  {
    var result = await handler.HandleAsync(new UpdateStudentLastNameCommand(id, request.LastName));
    if (result.IsFailure)
    {
      return result.Error!.ToHttpResult<Ok<UpdateStudentLastNameResponse>>();
    }

    return TypedResults.Ok(result.Value);
  }
}
