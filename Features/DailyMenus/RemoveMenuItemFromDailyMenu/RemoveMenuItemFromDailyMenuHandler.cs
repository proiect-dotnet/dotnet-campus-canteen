using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.DailyMenus;
using dotnet_campus_canteen.Features.Common;

namespace dotnet_campus_canteen.Features.DailyMenus.RemoveMenuItemFromDailyMenu;

public class RemoveMenuItemFromDailyMenuHandler : ICommandHandler<RemoveMenuItemFromDailyMenuCommand>
{
  private readonly IDailyMenuRepository _repo;
  private readonly ILogger<RemoveMenuItemFromDailyMenuHandler> _logger;

  public RemoveMenuItemFromDailyMenuHandler(IDailyMenuRepository repo, ILogger<RemoveMenuItemFromDailyMenuHandler> logger)
  {
    _repo = repo;
    _logger = logger;
  }

  public async Task<Result> HandleAsync(RemoveMenuItemFromDailyMenuCommand command)
  {
    _logger.LogInformation("Removing MenuItem {MenuItemId} from DailyMenu {DailyMenuId}", command.MenuItemId, command.Id);

    var dailyMenu = await _repo.GetByIdAsync(command.Id);
    if (dailyMenu is null)
    {
      var error = new Error("DailyMenuNotFound", $"DailyMenu with ID {command.Id} not found");
      _logger.LogWarning("DailyMenu with ID {Id} not found: {Message}", command.Id, error.Message);
      return Result.Failure(error);
    }

    var removeResult = dailyMenu.RemoveMenuItem(command.MenuItemId);
    if (removeResult.IsFailure)
    {
      _logger.LogWarning("MenuItem {MenuItemId} not found in DailyMenu {DailyMenuId}: {Message}", command.MenuItemId, command.Id, removeResult.Error!.Message);
      return Result.Failure(removeResult.Error!);
    }

    var updateResult = await _repo.UpdateAsync(dailyMenu);
    if (updateResult.IsFailure)
    {
      _logger.LogWarning("Failed to update DailyMenu with ID {Id}: {Message}", command.Id, updateResult.Error!.Message);
      return Result.Failure(updateResult.Error!);
    }

    _logger.LogInformation("Successfully removed MenuItem {MenuItemId} from DailyMenu {DailyMenuId}", command.MenuItemId, command.Id);
    return Result.Success();
  }
}
