using dotnet_campus_canteen.Domain.DailyMenus;
using Microsoft.AspNetCore.Http.HttpResults;

namespace dotnet_campus_canteen.Features.DailyMenus.GetDailyMenuByDate;

public class GetDailyMenuByDateEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapGet("/date/{date}", Handle);
  }

  private static async Task<Results<Ok<GetDailyMenuByDateResponse>, NotFound<string>>> Handle(
      DateOnly date,
      IDailyMenuRepository repo,
      ILogger<GetDailyMenuByDateEndpoint> logger
      )
  {
    logger.LogInformation("Fetching DailyMenu for date {Date}", date);
    var menu = await repo.GetByDateAsync(date);
    if (menu is null)
    {
      var message = $"DailyMenu for date {date} was not found";
      logger.LogWarning("DailyMenu for date {Date} not found: {Message}", date, message);
      return TypedResults.NotFound(message);
    }

    var response = new GetDailyMenuByDateResponse(menu.Id, menu.MenuDate, menu.MenuItemIds);
    return TypedResults.Ok(response);
  }
}
