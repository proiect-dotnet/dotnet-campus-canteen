using dotnet_campus_canteen.Domain.DailyMenus;
using dotnet_campus_canteen.Domain.MenuItems;
using Microsoft.AspNetCore.Http.HttpResults;

namespace dotnet_campus_canteen.Features.DailyMenus.AddMenuItemToDailyMenu;

public class AddMenuItemToDailyMenuEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapPost("/{id:guid}/menuitems", Handle);
  }

  private static async Task<Results<Ok<AddMenuItemToDailyMenuResponse>, NotFound<string>, Conflict<string>, BadRequest<string>>> Handle(
      Guid id,
      AddMenuItemToDailyMenuRequest request,
      IDailyMenuRepository dailyMenuRepo,
      IMenuItemRepository menuItemRepo,
      ILogger<AddMenuItemToDailyMenuEndpoint> logger
      )
  {
    logger.LogInformation("Adding MenuItem {MenuItemId} to DailyMenu {DailyMenuId}", request.MenuItemId, id);

    var dailyMenu = await dailyMenuRepo.GetByIdAsync(id);
    if (dailyMenu is null)
    {
      var message = $"DailyMenu with ID {id} not found";
      logger.LogWarning("DailyMenu with ID {Id} not found: {Message}", id, message);
      return TypedResults.NotFound(message);
    }

    var menuItem = await menuItemRepo.GetByIdAsync(request.MenuItemId);
    if (menuItem is null)
    {
      var message = $"MenuItem with ID {request.MenuItemId} not found";
      logger.LogWarning("MenuItem with ID {MenuItemId} not found: {Message}", request.MenuItemId, message);
      return TypedResults.NotFound(message);
    }

    var addResult = dailyMenu.AddMenuItem(request.MenuItemId);
    if (addResult.IsFailure)
    {
      logger.LogWarning("MenuItem {MenuItemId} is already in DailyMenu {DailyMenuId}: {Message}", request.MenuItemId, id, addResult.Error!.Message);
      return TypedResults.Conflict(addResult.Error!.Message);
    }

    var updateResult = await dailyMenuRepo.UpdateAsync(dailyMenu);
    if (updateResult.IsFailure)
    {
      logger.LogWarning("Failed to update DailyMenu with ID {Id}: {Message}", id, updateResult.Error!.Message);
      return TypedResults.BadRequest(updateResult.Error!.Message);
    }

    logger.LogInformation("Successfully added MenuItem {MenuItemId} to DailyMenu {DailyMenuId}", request.MenuItemId, id);
    var response = new AddMenuItemToDailyMenuResponse(id, request.MenuItemId);
    return TypedResults.Ok(response);
  }
}
