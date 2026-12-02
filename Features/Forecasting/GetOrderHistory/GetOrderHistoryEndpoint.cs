using dotnet_campus_canteen.Features.Common;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace dotnet_campus_canteen.Features.Forecasting.GetOrderHistory;

public class GetOrderHistoryEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapGet("/orders/history", Handle);
  }

  private static async Task<Results<Ok<IReadOnlyList<GetOrderHistoryResponse>>, BadRequest<string>, NotFound<string>, Conflict<string>>> Handle(
      int? days,
      [FromServices] IQueryHandler<GetOrderHistoryQuery, IReadOnlyList<GetOrderHistoryResponse>> handler
      )
  {
    var result = await handler.HandleAsync(new GetOrderHistoryQuery(days));
    if (result.IsFailure)
    {
      return result.Error!.ToHttpResult<Ok<IReadOnlyList<GetOrderHistoryResponse>>>();
    }

    return TypedResults.Ok(result.Value);
  }
}
