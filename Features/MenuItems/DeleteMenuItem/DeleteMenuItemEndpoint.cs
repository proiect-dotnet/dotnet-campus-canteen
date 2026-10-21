using dotnet_campus_canteen.Domain.DailyMenus;
using dotnet_campus_canteen.Domain.MenuItems;
using dotnet_campus_canteen.Infrastructure;
using Microsoft.AspNetCore.Http.HttpResults;

namespace dotnet_campus_canteen.Features.MenuItems.DeleteMenuItem;

public class DeleteMenuItemEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapDelete("/{id:guid}", Handle);
  }

  private static Results<NoContent, NotFound> Handle(
      Guid id,
      IMenuItemRepository menuItemRepo,
      IDailyMenuRepository dailyMenuRepo,
      ILogger<DeleteMenuItemEndpoint> logger
      )
  {
    logger.LogInformation("Deleting MenuItem with ID {Id}", id);
    var deleted = menuItemRepo.Delete(id);
    if (!deleted)
    {
      logger.LogWarning("MenuItem with ID {Id} not found", id);
      return TypedResults.NotFound();
    }

    // Cascade: remove this menu item from all daily menus that reference it
    var dailyMenus = dailyMenuRepo.GetAll();
    foreach (var dailyMenu in dailyMenus)
    {
      try
      {
        dailyMenu.RemoveMenuItem(id);
        dailyMenuRepo.Update(dailyMenu);
        logger.LogInformation("Removed deleted MenuItem {MenuItemId} from DailyMenu {DailyMenuId}", id, dailyMenu.Id);
      }
      catch (MenuItemNotFoundException)
      {
        // MenuItem was not in this DailyMenu, nothing to remove
      }
    }

    logger.LogInformation("Successfully deleted MenuItem with ID {Id}", id);
    return TypedResults.NoContent();
  }
}
