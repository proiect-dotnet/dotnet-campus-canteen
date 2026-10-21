using dotnet_campus_canteen.Domain.DailyMenus;
using dotnet_campus_canteen.Infrastructure;
using Microsoft.AspNetCore.Http.HttpResults;

namespace dotnet_campus_canteen.Features.DailyMenus.RemoveMenuItemFromDailyMenu;

public class RemoveMenuItemFromDailyMenuEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapDelete("/{id:guid}/menuitems/{menuItemId:guid}", Handle);
  }

  private static Results<NoContent, NotFound<string>> Handle(
      Guid id,
      Guid menuItemId,
      IDailyMenuRepository repo,
      ILogger<RemoveMenuItemFromDailyMenuEndpoint> logger
      )
  {
    logger.LogInformation("Removing MenuItem {MenuItemId} from DailyMenu {DailyMenuId}", menuItemId, id);

    var dailyMenu = repo.GetById(id);
    if (dailyMenu is null)
    {
      logger.LogWarning("DailyMenu with ID {Id} not found", id);
      return TypedResults.NotFound($"DailyMenu with ID {id} not found");
    }

    try
    {
      dailyMenu.RemoveMenuItem(menuItemId);
    }
    catch (MenuItemNotFoundException ex)
    {
      logger.LogWarning("MenuItem {MenuItemId} not found in DailyMenu {DailyMenuId}", menuItemId, id);
      return TypedResults.NotFound(ex.Message);
    }

    repo.Update(dailyMenu);
    logger.LogInformation("Successfully removed MenuItem {MenuItemId} from DailyMenu {DailyMenuId}", menuItemId, id);
    return TypedResults.NoContent();
  }
}
