using Microsoft.AspNetCore.Mvc;
using dotnet_campus_canteen.Features.Common;
using Microsoft.AspNetCore.Http.HttpResults;

namespace dotnet_campus_canteen.Features.Forecasting.GetStockNeeds;

public class GetStockNeedsEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapGet("/stock-needs", Handle);
  }

  private static async Task<Results<Ok<GetStockNeedsResponse>, BadRequest<string>, NotFound<string>, Conflict<string>>> Handle(
      int? days,
      [FromServices] IQueryHandler<GetStockNeedsQuery, GetStockNeedsResponse> handler
      )
  {
    var result = await handler.HandleAsync(new GetStockNeedsQuery(days));
    if (result.IsFailure)
    {
      return result.Error!.ToHttpResult<Ok<GetStockNeedsResponse>>();
    }

    return TypedResults.Ok(result.Value);
  }
}
