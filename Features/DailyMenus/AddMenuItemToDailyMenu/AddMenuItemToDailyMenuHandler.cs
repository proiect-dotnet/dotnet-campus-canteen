using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.DailyMenus;
using dotnet_campus_canteen.Domain.MenuItems;
using dotnet_campus_canteen.Features.Common;

namespace dotnet_campus_canteen.Features.DailyMenus.AddMenuItemToDailyMenu;

public class AddMenuItemToDailyMenuHandler : ICommandHandler<AddMenuItemToDailyMenuCommand, AddMenuItemToDailyMenuResponse>
{
  private readonly IDailyMenuRepository _dailyMenuRepo;
  private readonly IMenuItemRepository _menuItemRepo;
  private readonly ILogger<AddMenuItemToDailyMenuHandler> _logger;

  public AddMenuItemToDailyMenuHandler(
      IDailyMenuRepository dailyMenuRepo,
      IMenuItemRepository menuItemRepo,
      ILogger<AddMenuItemToDailyMenuHandler> logger)
  {
    _dailyMenuRepo = dailyMenuRepo;
    _menuItemRepo = menuItemRepo;
    _logger = logger;
  }

  public async Task<Result<AddMenuItemToDailyMenuResponse>> HandleAsync(AddMenuItemToDailyMenuCommand command)
  {
    _logger.LogInformation("Adding MenuItem {MenuItemId} to DailyMenu {DailyMenuId}", command.MenuItemId, command.Id);

    var dailyMenu = await _dailyMenuRepo.GetByIdAsync(command.Id);
    if (dailyMenu is null)
    {
      var error = new Error("DailyMenuNotFound", $"DailyMenu with ID {command.Id} not found");
      _logger.LogWarning("DailyMenu with ID {Id} not found: {Message}", command.Id, error.Message);
      return Result.Failure<AddMenuItemToDailyMenuResponse>(error);
    }

    var menuItem = await _menuItemRepo.GetByIdAsync(command.MenuItemId);
    if (menuItem is null)
    {
      var error = new Error("MenuItemNotFound", $"MenuItem with ID {command.MenuItemId} not found");
      _logger.LogWarning("MenuItem with ID {MenuItemId} not found: {Message}", command.MenuItemId, error.Message);
      return Result.Failure<AddMenuItemToDailyMenuResponse>(error);
    }

    var addResult = dailyMenu.AddMenuItem(command.MenuItemId);
    if (addResult.IsFailure)
    {
      _logger.LogWarning("MenuItem {MenuItemId} is already in DailyMenu {DailyMenuId}: {Message}", command.MenuItemId, command.Id, addResult.Error!.Message);
      return Result.Failure<AddMenuItemToDailyMenuResponse>(addResult.Error!);
    }

    var updateResult = await _dailyMenuRepo.UpdateAsync(dailyMenu);
    if (updateResult.IsFailure)
    {
      _logger.LogWarning("Failed to update DailyMenu with ID {Id}: {Message}", command.Id, updateResult.Error!.Message);
      return Result.Failure<AddMenuItemToDailyMenuResponse>(updateResult.Error!);
    }

    _logger.LogInformation("Successfully added MenuItem {MenuItemId} to DailyMenu {DailyMenuId}", command.MenuItemId, command.Id);
    return Result.Success(new AddMenuItemToDailyMenuResponse(command.Id, command.MenuItemId));
  }
}
