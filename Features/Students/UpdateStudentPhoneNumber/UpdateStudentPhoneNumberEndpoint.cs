using Microsoft.AspNetCore.Mvc;
using dotnet_campus_canteen.Features.Common;
using Microsoft.AspNetCore.Http.HttpResults;

namespace dotnet_campus_canteen.Features.Students.UpdateStudentPhoneNumber;

public class UpdateStudentPhoneNumberEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapPatch("/{id:guid}/phonenumber", Handle);
  }

  private static async Task<Results<Ok<UpdateStudentPhoneNumberResponse>, BadRequest<string>, NotFound<string>, Conflict<string>>> Handle(
      Guid id,
      UpdateStudentPhoneNumberRequest request,
      [FromServices] ICommandHandler<UpdateStudentPhoneNumberCommand, UpdateStudentPhoneNumberResponse> handler
      )
  {
    var result = await handler.HandleAsync(new UpdateStudentPhoneNumberCommand(id, request.PhoneNumber));
    if (result.IsFailure)
    {
      return result.Error!.ToHttpResult<Ok<UpdateStudentPhoneNumberResponse>>();
    }

    return TypedResults.Ok(result.Value);
  }
}
