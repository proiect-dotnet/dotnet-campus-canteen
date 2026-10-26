using dotnet_campus_canteen.Domain.DailyMenus;
using Microsoft.AspNetCore.Http.HttpResults;

namespace dotnet_campus_canteen.Features.DailyMenus.GetDailyMenus;

public class GetDailyMenusEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapGet("/", Handle);
  }

  private static async Task<Ok<List<GetDailyMenusResponse>>> Handle(
      IDailyMenuRepository repo,
      ILogger<GetDailyMenusEndpoint> logger
      )
  {
    logger.LogInformation("Fetching all DailyMenus");
    var items = await repo.GetAllAsync();
    var response = items.Select(MapToResponse).ToList();
    return TypedResults.Ok(response);
  }

  private static GetDailyMenusResponse MapToResponse(DailyMenu menu)
  {
    return new GetDailyMenusResponse(menu.Id, menu.MenuDate, menu.MenuItemIds);
  }
}
