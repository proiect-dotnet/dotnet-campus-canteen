using dotnet_campus_canteen.Domain.DailyMenus;
using dotnet_campus_canteen.Domain.MenuItems;
using Microsoft.AspNetCore.Http.HttpResults;

namespace dotnet_campus_canteen.Features.MenuItems.DeleteMenuItem;

public class DeleteMenuItemEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapDelete("/{id:guid}", Handle);
  }

  private static async Task<Results<NoContent, NotFound>> Handle(
      Guid id,
      IMenuItemRepository menuItemRepo,
      IDailyMenuRepository dailyMenuRepo,
      ILogger<DeleteMenuItemEndpoint> logger
      )
  {
    logger.LogInformation("Deleting MenuItem with ID {Id}", id);
    var deleteResult = await menuItemRepo.DeleteAsync(id);
    if (deleteResult.IsFailure)
    {
      logger.LogWarning("MenuItem with ID {Id} not found", id);
      return TypedResults.NotFound();
    }

    // Cascade: remove this menu item from all daily menus that reference it
    var dailyMenus = await dailyMenuRepo.GetAllAsync();
    foreach (var dailyMenu in dailyMenus)
    {
      var removeResult = dailyMenu.RemoveMenuItem(id);
      if (removeResult.IsSuccess)
      {
        await dailyMenuRepo.UpdateAsync(dailyMenu);
        logger.LogInformation("Removed deleted MenuItem {MenuItemId} from DailyMenu {DailyMenuId}", id, dailyMenu.Id);
      }
    }

    logger.LogInformation("Successfully deleted MenuItem with ID {Id}", id);
    return TypedResults.NoContent();
  }
}
