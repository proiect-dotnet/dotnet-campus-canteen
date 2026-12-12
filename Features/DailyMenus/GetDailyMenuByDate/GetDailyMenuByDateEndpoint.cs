using Microsoft.AspNetCore.Mvc;
using dotnet_campus_canteen.Features.Common;
using Microsoft.AspNetCore.Http.HttpResults;

namespace dotnet_campus_canteen.Features.DailyMenus.GetDailyMenuByDate;

public class GetDailyMenuByDateEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapGet("/date/{date}", Handle);
  }

  public static void MapAsMenuRoot(RouteGroupBuilder group)
  {
    group.MapGet("/{date}", Handle);
  }

  private static async Task<Results<Ok<GetDailyMenuByDateResponse>, BadRequest<string>, NotFound<string>, Conflict<string>>> Handle(
      DateOnly date,
      [FromServices] IQueryHandler<GetDailyMenuByDateQuery, GetDailyMenuByDateResponse> handler)
  {
    var result = await handler.HandleAsync(new GetDailyMenuByDateQuery(date));
    if (result.IsFailure)
    {
      return result.Error!.ToHttpResult<Ok<GetDailyMenuByDateResponse>>();
    }

    return TypedResults.Ok(result.Value);
  }
}
