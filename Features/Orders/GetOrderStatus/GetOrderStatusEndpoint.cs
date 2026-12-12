using Microsoft.AspNetCore.Mvc;
using dotnet_campus_canteen.Features.Common;
using Microsoft.AspNetCore.Http.HttpResults;

namespace dotnet_campus_canteen.Features.Orders.GetOrderStatus;

public class GetOrderStatusEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapGet("/{id:guid}/status", Handle);
  }

  private static async Task<Results<Ok<GetOrderStatusResponse>, BadRequest<string>, NotFound<string>, Conflict<string>>> Handle(
      Guid id,
      [FromServices] IQueryHandler<GetOrderStatusQuery, GetOrderStatusResponse> handler)
  {
    var result = await handler.HandleAsync(new GetOrderStatusQuery(id));
    if (result.IsFailure)
    {
      return result.Error!.ToHttpResult<Ok<GetOrderStatusResponse>>();
    }

    return TypedResults.Ok(result.Value);
  }
}
