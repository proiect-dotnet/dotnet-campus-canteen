using Microsoft.AspNetCore.Mvc;
using dotnet_campus_canteen.Features.Common;
using Microsoft.AspNetCore.Http.HttpResults;

namespace dotnet_campus_canteen.Features.Students.RemoveOrderFromStudent;

public class RemoveOrderFromStudentEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapDelete("/{id:guid}/orders/{orderId:guid}", Handle);
  }

  private static async Task<Results<NoContent, BadRequest<string>, NotFound<string>, Conflict<string>>> Handle(
      Guid id,
      Guid orderId,
      [FromServices] ICommandHandler<RemoveOrderFromStudentCommand> handler
      )
  {
    var result = await handler.HandleAsync(new RemoveOrderFromStudentCommand(id, orderId));
    if (result.IsFailure)
    {
      return result.Error!.ToHttpResult<NoContent>();
    }

    return TypedResults.NoContent();
  }
}
