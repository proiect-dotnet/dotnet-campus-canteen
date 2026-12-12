using Microsoft.AspNetCore.Mvc;
using dotnet_campus_canteen.Features.Common;
using Microsoft.AspNetCore.Http.HttpResults;

namespace dotnet_campus_canteen.Features.DailyMenus.GetDailyMenus;

public class GetDailyMenusEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapGet("/", Handle);
  }

  private static async Task<Results<Ok<IReadOnlyList<GetDailyMenusResponse>>, BadRequest<string>, NotFound<string>, Conflict<string>>> Handle(
      [FromServices] IQueryHandler<GetDailyMenusQuery, IReadOnlyList<GetDailyMenusResponse>> handler
      )
  {
    var result = await handler.HandleAsync(new GetDailyMenusQuery());
    if (result.IsFailure)
    {
      return result.Error!.ToHttpResult<Ok<IReadOnlyList<GetDailyMenusResponse>>>();
    }

    return TypedResults.Ok(result.Value);
  }
}
