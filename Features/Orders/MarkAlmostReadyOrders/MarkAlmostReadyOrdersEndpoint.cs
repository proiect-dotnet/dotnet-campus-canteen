using Microsoft.AspNetCore.Mvc;
using dotnet_campus_canteen.Features.Common;
using Microsoft.AspNetCore.Http.HttpResults;

namespace dotnet_campus_canteen.Features.Orders.MarkAlmostReadyOrders;

public class MarkAlmostReadyOrdersEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapPost("/almost-ready/check", Handle);
  }

  private static async Task<Results<Ok<MarkAlmostReadyOrdersResponse>, BadRequest<string>, NotFound<string>, Conflict<string>>> Handle(
      [FromServices] ICommandHandler<MarkAlmostReadyOrdersCommand, MarkAlmostReadyOrdersResponse> handler)
  {
    var result = await handler.HandleAsync(new MarkAlmostReadyOrdersCommand());
    if (result.IsFailure)
    {
      return result.Error!.ToHttpResult<Ok<MarkAlmostReadyOrdersResponse>>();
    }

    return TypedResults.Ok(result.Value);
  }
}
