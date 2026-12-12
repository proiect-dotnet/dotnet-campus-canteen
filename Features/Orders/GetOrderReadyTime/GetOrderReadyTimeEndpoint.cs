using Microsoft.AspNetCore.Mvc;
using dotnet_campus_canteen.Features.Common;
using Microsoft.AspNetCore.Http.HttpResults;

namespace dotnet_campus_canteen.Features.Orders.GetOrderReadyTime;

public class GetOrderReadyTimeEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapGet("/{id:guid}/ready-time", Handle);
  }

  private static async Task<Results<Ok<GetOrderReadyTimeResponse>, BadRequest<string>, NotFound<string>, Conflict<string>>> Handle(
      Guid id,
      [FromServices] IQueryHandler<GetOrderReadyTimeQuery, GetOrderReadyTimeResponse> handler)
  {
    var result = await handler.HandleAsync(new GetOrderReadyTimeQuery(id));
    if (result.IsFailure)
    {
      return result.Error!.ToHttpResult<Ok<GetOrderReadyTimeResponse>>();
    }

    return TypedResults.Ok(result.Value);
  }
}
