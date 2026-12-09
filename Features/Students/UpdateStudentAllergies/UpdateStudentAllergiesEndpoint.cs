using Microsoft.AspNetCore.Mvc;
using dotnet_campus_canteen.Features.Common;
using Microsoft.AspNetCore.Http.HttpResults;

namespace dotnet_campus_canteen.Features.Students.UpdateStudentAllergies;

public class UpdateStudentAllergiesEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapPatch("/{id:guid}/allergies", Handle);
  }

  private static async Task<Results<Ok<UpdateStudentAllergiesResponse>, BadRequest<string>, NotFound<string>, Conflict<string>>> Handle(
      Guid id,
      UpdateStudentAllergiesRequest request,
      [FromServices] ICommandHandler<UpdateStudentAllergiesCommand, UpdateStudentAllergiesResponse> handler)
  {
    var result = await handler.HandleAsync(new UpdateStudentAllergiesCommand(id, request.Allergies, request.CustomAllergies));
    if (result.IsFailure)
    {
      return result.Error!.ToHttpResult<Ok<UpdateStudentAllergiesResponse>>();
    }

    return TypedResults.Ok(result.Value);
  }
}
