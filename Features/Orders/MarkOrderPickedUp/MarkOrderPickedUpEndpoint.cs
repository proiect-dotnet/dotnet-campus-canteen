using Microsoft.AspNetCore.Mvc;
using dotnet_campus_canteen.Features.Common;
using Microsoft.AspNetCore.Http.HttpResults;

namespace dotnet_campus_canteen.Features.Orders.MarkOrderPickedUp;

public class MarkOrderPickedUpEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapPost("/{id:guid}/picked-up", Handle);
  }

  private static async Task<Results<Ok<MarkOrderPickedUpResponse>, BadRequest<string>, NotFound<string>, Conflict<string>>> Handle(
      Guid id,
      [FromServices] ICommandHandler<MarkOrderPickedUpCommand, MarkOrderPickedUpResponse> handler)
  {
    var result = await handler.HandleAsync(new MarkOrderPickedUpCommand(id));
    if (result.IsFailure)
    {
      return result.Error!.ToHttpResult<Ok<MarkOrderPickedUpResponse>>();
    }

    return TypedResults.Ok(result.Value);
  }
}
