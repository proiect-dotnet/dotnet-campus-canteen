using Microsoft.AspNetCore.Mvc;
using dotnet_campus_canteen.Features.Common;
using Microsoft.AspNetCore.Http.HttpResults;

namespace dotnet_campus_canteen.Features.Students.CreateStudent;

public class CreateStudentEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapPost("/", Handle);
  }

  private static async Task<Results<Created<CreateStudentResponse>, BadRequest<string>, NotFound<string>, Conflict<string>>> Handle(
      CreateStudentRequest request,
      [FromServices] ICommandHandler<CreateStudentCommand, CreateStudentResponse> handler
      )
  {
    var result = await handler.HandleAsync(new CreateStudentCommand(request.FirstName, request.LastName, request.PhoneNumber, request.Allergies, request.CustomAllergies));
    if (result.IsFailure)
    {
      return result.Error!.ToHttpResult<Created<CreateStudentResponse>>();
    }

    return TypedResults.Created($"/api/v1/student/{result.Value.Id}", result.Value);
  }
}
