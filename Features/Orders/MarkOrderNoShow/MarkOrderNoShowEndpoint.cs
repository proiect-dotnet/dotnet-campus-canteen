using Microsoft.AspNetCore.Mvc;
using dotnet_campus_canteen.Features.Common;
using Microsoft.AspNetCore.Http.HttpResults;

namespace dotnet_campus_canteen.Features.Orders.MarkOrderNoShow;

public class MarkOrderNoShowEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapPost("/{id:guid}/no-show", Handle);
  }

  private static async Task<Results<Ok<MarkOrderNoShowResponse>, BadRequest<string>, NotFound<string>, Conflict<string>>> Handle(
      Guid id,
      [FromServices] ICommandHandler<MarkOrderNoShowCommand, MarkOrderNoShowResponse> handler)
  {
    var result = await handler.HandleAsync(new MarkOrderNoShowCommand(id));
    if (result.IsFailure)
    {
      return result.Error!.ToHttpResult<Ok<MarkOrderNoShowResponse>>();
    }

    return TypedResults.Ok(result.Value);
  }
}
