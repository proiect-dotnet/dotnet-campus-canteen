using Microsoft.AspNetCore.Mvc;
using dotnet_campus_canteen.Features.Common;
using Microsoft.AspNetCore.Http.HttpResults;

namespace dotnet_campus_canteen.Features.Orders.GetOrderById;

public class GetOrderByIdEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapGet("/{id:guid}", Handle);
  }

  private static async Task<Results<Ok<GetOrderByIdResponse>, BadRequest<string>, NotFound<string>, Conflict<string>>> Handle(
      Guid id,
      [FromServices] IQueryHandler<GetOrderByIdQuery, GetOrderByIdResponse> handler)
  {
    var result = await handler.HandleAsync(new GetOrderByIdQuery(id));
    if (result.IsFailure)
    {
      return result.Error!.ToHttpResult<Ok<GetOrderByIdResponse>>();
    }

    return TypedResults.Ok(result.Value);
  }
}
