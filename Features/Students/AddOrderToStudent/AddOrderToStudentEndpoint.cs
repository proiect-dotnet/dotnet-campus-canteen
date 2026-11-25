using Microsoft.AspNetCore.Mvc;
using dotnet_campus_canteen.Features.Common;
using Microsoft.AspNetCore.Http.HttpResults;

namespace dotnet_campus_canteen.Features.Students.AddOrderToStudent;

public class AddOrderToStudentEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapPost("/{id:guid}/orders", Handle);
  }

  private static async Task<Results<Ok<AddOrderToStudentResponse>, BadRequest<string>, NotFound<string>, Conflict<string>>> Handle(
      Guid id,
      AddOrderToStudentRequest request,
      [FromServices] ICommandHandler<AddOrderToStudentCommand, AddOrderToStudentResponse> handler
      )
  {
    var result = await handler.HandleAsync(new AddOrderToStudentCommand(id, request.OrderId));
    if (result.IsFailure)
    {
      return result.Error!.ToHttpResult<Ok<AddOrderToStudentResponse>>();
    }

    return TypedResults.Ok(result.Value);
  }
}
