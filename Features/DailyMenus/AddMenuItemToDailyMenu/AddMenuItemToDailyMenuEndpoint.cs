using dotnet_campus_canteen.Domain.DailyMenus;
using dotnet_campus_canteen.Domain.MenuItems;
using dotnet_campus_canteen.Infrastructure;
using Microsoft.AspNetCore.Http.HttpResults;

namespace dotnet_campus_canteen.Features.DailyMenus.AddMenuItemToDailyMenu;

public class AddMenuItemToDailyMenuEndpoint
{
  public static void Map(RouteGroupBuilder group)
  {
    group.MapPost("/{id:guid}/menuitems", Handle);
  }

  private static Results<Ok<AddMenuItemToDailyMenuResponse>, NotFound<string>, BadRequest<string>> Handle(
      Guid id,
      AddMenuItemToDailyMenuRequest request,
      IDailyMenuRepository dailyMenuRepo,
      IMenuItemRepository menuItemRepo,
      ILogger<AddMenuItemToDailyMenuEndpoint> logger
      )
  {
    logger.LogInformation("Adding MenuItem {MenuItemId} to DailyMenu {DailyMenuId}", request.MenuItemId, id);

    var dailyMenu = dailyMenuRepo.GetById(id);
    if (dailyMenu is null)
    {
      logger.LogWarning("DailyMenu with ID {Id} not found", id);
      return TypedResults.NotFound($"DailyMenu with ID {id} not found");
    }

    var menuItem = menuItemRepo.GetById(request.MenuItemId);
    if (menuItem is null)
    {
      logger.LogWarning("MenuItem with ID {Id} not found", request.MenuItemId);
      return TypedResults.NotFound($"MenuItem with ID {request.MenuItemId} not found");
    }

    try
    {
      dailyMenu.AddMenuItem(request.MenuItemId);
    }
    catch (DuplicateMenuItemException ex)
    {
      logger.LogWarning("MenuItem {MenuItemId} is already in DailyMenu {DailyMenuId}", request.MenuItemId, id);
      return TypedResults.BadRequest(ex.Message);
    }

    dailyMenuRepo.Update(dailyMenu);
    logger.LogInformation("Successfully added MenuItem {MenuItemId} to DailyMenu {DailyMenuId}", request.MenuItemId, id);
    var response = new AddMenuItemToDailyMenuResponse(id, request.MenuItemId);
    return TypedResults.Ok(response);
  }
}
