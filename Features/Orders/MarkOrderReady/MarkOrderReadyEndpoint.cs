using Microsoft.AspNetCore.Mvc;
using dotnet_campus_canteen.Features.Common;
using Microsoft.AspNetCore.Http.HttpResults;

namespace dotnet_campus_canteen.Features.Orders.MarkOrderReady;

public class MarkOrderReadyEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapPost("/{id:guid}/ready", Handle);
  }

  private static async Task<Results<Ok<MarkOrderReadyResponse>, BadRequest<string>, NotFound<string>, Conflict<string>>> Handle(
      Guid id,
      [FromServices] ICommandHandler<MarkOrderReadyCommand, MarkOrderReadyResponse> handler)
  {
    var result = await handler.HandleAsync(new MarkOrderReadyCommand(id));
    if (result.IsFailure)
    {
      return result.Error!.ToHttpResult<Ok<MarkOrderReadyResponse>>();
    }

    return TypedResults.Ok(result.Value);
  }
}
