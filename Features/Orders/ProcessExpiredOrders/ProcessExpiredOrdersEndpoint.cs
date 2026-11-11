using Microsoft.AspNetCore.Mvc;
using dotnet_campus_canteen.Features.Common;
using Microsoft.AspNetCore.Http.HttpResults;

namespace dotnet_campus_canteen.Features.Orders.ProcessExpiredOrders;

public class ProcessExpiredOrdersEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapPost("/process-expired", Handle);
  }

  private static async Task<Results<Ok<ProcessExpiredOrdersResponse>, BadRequest<string>, NotFound<string>, Conflict<string>>> Handle(
      [FromServices] ICommandHandler<ProcessExpiredOrdersCommand, ProcessExpiredOrdersResponse> handler)
  {
    var result = await handler.HandleAsync(new ProcessExpiredOrdersCommand());
    if (result.IsFailure)
    {
      return result.Error!.ToHttpResult<Ok<ProcessExpiredOrdersResponse>>();
    }

    return TypedResults.Ok(result.Value);
  }
}
