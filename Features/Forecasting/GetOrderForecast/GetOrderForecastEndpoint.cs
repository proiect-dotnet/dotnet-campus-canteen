using Microsoft.AspNetCore.Mvc;
using dotnet_campus_canteen.Features.Common;
using Microsoft.AspNetCore.Http.HttpResults;

namespace dotnet_campus_canteen.Features.Forecasting.GetOrderForecast;

public class GetOrderForecastEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapGet("/orders", Handle);
  }

  private static async Task<Results<Ok<IReadOnlyList<GetOrderForecastResponse>>, BadRequest<string>, NotFound<string>, Conflict<string>>> Handle(
      int? days,
      [FromServices] IQueryHandler<GetOrderForecastQuery, IReadOnlyList<GetOrderForecastResponse>> handler
      )
  {
    var result = await handler.HandleAsync(new GetOrderForecastQuery(days));
    if (result.IsFailure)
    {
      return result.Error!.ToHttpResult<Ok<IReadOnlyList<GetOrderForecastResponse>>>();
    }

    return TypedResults.Ok(result.Value);
  }
}
