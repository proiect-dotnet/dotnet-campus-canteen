using dotnet_campus_canteen.Domain.DailyMenus;
using Microsoft.AspNetCore.Http.HttpResults;

namespace dotnet_campus_canteen.Features.DailyMenus.RemoveMenuItemFromDailyMenu;

public class RemoveMenuItemFromDailyMenuEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapDelete("/{id:guid}/menuitems/{menuItemId:guid}", Handle);
  }

  private static async Task<Results<NoContent, NotFound<string>, BadRequest<string>>> Handle(
      Guid id,
      Guid menuItemId,
      IDailyMenuRepository repo,
      ILogger<RemoveMenuItemFromDailyMenuEndpoint> logger
      )
  {
    logger.LogInformation("Removing MenuItem {MenuItemId} from DailyMenu {DailyMenuId}", menuItemId, id);

    var dailyMenu = await repo.GetByIdAsync(id);
    if (dailyMenu is null)
    {
      var message = $"DailyMenu with ID {id} not found";
      logger.LogWarning("DailyMenu with ID {Id} not found: {Message}", id, message);
      return TypedResults.NotFound(message);
    }

    var removeResult = dailyMenu.RemoveMenuItem(menuItemId);
    if (removeResult.IsFailure)
    {
      logger.LogWarning("MenuItem {MenuItemId} not found in DailyMenu {DailyMenuId}: {Message}", menuItemId, id, removeResult.Error!.Message);
      return TypedResults.NotFound(removeResult.Error!.Message);
    }

    var updateResult = await repo.UpdateAsync(dailyMenu);
    if (updateResult.IsFailure)
    {
      logger.LogWarning("Failed to update DailyMenu with ID {Id}: {Message}", id, updateResult.Error!.Message);
      return TypedResults.BadRequest(updateResult.Error!.Message);
    }

    logger.LogInformation("Successfully removed MenuItem {MenuItemId} from DailyMenu {DailyMenuId}", menuItemId, id);
    return TypedResults.NoContent();
  }
}
