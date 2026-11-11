using Microsoft.AspNetCore.Mvc;
using dotnet_campus_canteen.Features.Common;
using Microsoft.AspNetCore.Http.HttpResults;

namespace dotnet_campus_canteen.Features.Forecasting.GetMenuItemForecast;

public class GetMenuItemForecastEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapGet("/menuitems", Handle);
  }

  private static async Task<Results<Ok<IReadOnlyList<GetMenuItemForecastResponse>>, BadRequest<string>, NotFound<string>, Conflict<string>>> Handle(
      int? days,
      Guid? menuItemId,
      [FromServices] IQueryHandler<GetMenuItemForecastQuery, IReadOnlyList<GetMenuItemForecastResponse>> handler
      )
  {
    var result = await handler.HandleAsync(new GetMenuItemForecastQuery(days, menuItemId));
    if (result.IsFailure)
    {
      return result.Error!.ToHttpResult<Ok<IReadOnlyList<GetMenuItemForecastResponse>>>();
    }

    return TypedResults.Ok(result.Value);
  }
}
