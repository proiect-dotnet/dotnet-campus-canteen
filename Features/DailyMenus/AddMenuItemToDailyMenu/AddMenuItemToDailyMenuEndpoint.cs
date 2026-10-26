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

  private static async Task<Results<Ok<AddMenuItemToDailyMenuResponse>, NotFound<string>, BadRequest<string>>> Handle(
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
      logger.LogWarning("DailyMenu with ID {Id} not found", id);
      return TypedResults.NotFound($"DailyMenu with ID {id} not found");
    }

    var menuItem = await menuItemRepo.GetByIdAsync(request.MenuItemId);
    if (menuItem is null)
    {
      logger.LogWarning("MenuItem with ID {Id} not found", request.MenuItemId);
      return TypedResults.NotFound($"MenuItem with ID {request.MenuItemId} not found");
    }

    var addResult = dailyMenu.AddMenuItem(request.MenuItemId);
    if (addResult.IsFailure)
    {
      logger.LogWarning("MenuItem {MenuItemId} is already in DailyMenu {DailyMenuId}", request.MenuItemId, id);
      return TypedResults.BadRequest(addResult.Error!.Message);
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
