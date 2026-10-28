using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.DailyMenus;
using dotnet_campus_canteen.Domain.MenuItems;
using dotnet_campus_canteen.Features.Common;

namespace dotnet_campus_canteen.Features.MenuItems.DeleteMenuItem;

public class DeleteMenuItemHandler : ICommandHandler<DeleteMenuItemCommand>
{
  private readonly IMenuItemRepository _menuItemRepo;
  private readonly IDailyMenuRepository _dailyMenuRepo;
  private readonly ILogger<DeleteMenuItemHandler> _logger;

  public DeleteMenuItemHandler(IMenuItemRepository menuItemRepo, IDailyMenuRepository dailyMenuRepo, ILogger<DeleteMenuItemHandler> logger)
  {
    _menuItemRepo = menuItemRepo;
    _dailyMenuRepo = dailyMenuRepo;
    _logger = logger;
  }

  public async Task<Result> HandleAsync(DeleteMenuItemCommand command)
  {
    _logger.LogInformation("Deleting MenuItem with ID {Id}", command.Id);
    var deleteResult = await _menuItemRepo.DeleteAsync(command.Id);
    if (deleteResult.IsFailure)
    {
      _logger.LogWarning("MenuItem with ID {Id} not found: {Message}", command.Id, deleteResult.Error!.Message);
      return deleteResult;
    }

    // Cascade: remove this menu item from all daily menus that reference it
    var dailyMenus = await _dailyMenuRepo.GetAllAsync();
    foreach (var dailyMenu in dailyMenus)
    {
      var removeResult = dailyMenu.RemoveMenuItem(command.Id);
      if (removeResult.IsSuccess)
      {
        await _dailyMenuRepo.UpdateAsync(dailyMenu);
        _logger.LogInformation("Removed deleted MenuItem {MenuItemId} from DailyMenu {DailyMenuId}", command.Id, dailyMenu.Id);
      }
    }

    _logger.LogInformation("Successfully deleted MenuItem with ID {Id}", command.Id);
    return Result.Success();
  }
}
