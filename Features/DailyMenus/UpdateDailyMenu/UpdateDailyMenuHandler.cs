using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.DailyMenus;
using dotnet_campus_canteen.Features.Common;

namespace dotnet_campus_canteen.Features.DailyMenus.UpdateDailyMenu;

public class UpdateDailyMenuHandler : ICommandHandler<UpdateDailyMenuCommand, UpdateDailyMenuResponse>
{
  private readonly IDailyMenuRepository _repo;
  private readonly ILogger<UpdateDailyMenuHandler> _logger;
  private readonly ICanteenClock _clock;

  public UpdateDailyMenuHandler(IDailyMenuRepository repo, ILogger<UpdateDailyMenuHandler> logger, ICanteenClock clock)
  {
    _repo = repo;
    _logger = logger;
    _clock = clock;
  }

  public async Task<Result<UpdateDailyMenuResponse>> HandleAsync(UpdateDailyMenuCommand command)
  {
    _logger.LogInformation("Updating DailyMenu with ID {Id}", command.Id);
    var dailyMenu = await _repo.GetByIdAsync(command.Id);
    if (dailyMenu is null)
    {
      var notFoundError = new Error("DailyMenuNotFound", $"DailyMenu with ID {command.Id} was not found");
      _logger.LogWarning("DailyMenu with ID {Id} not found: {Message}", command.Id, notFoundError.Message);
      return Result.Failure<UpdateDailyMenuResponse>(notFoundError);
    }

    var dateToSet = command.MenuDate != default ? command.MenuDate : command.Date;
    var today = _clock.Today();
    var result = dailyMenu.SetMenuDate(dateToSet, today);
    if (result.IsFailure)
    {
      _logger.LogWarning("Failed to update DailyMenu with ID {Id} due to validation error: {Message}", command.Id, result.Error!.Message);
      return Result.Failure<UpdateDailyMenuResponse>(result.Error!);
    }

    var updateRepoResult = await _repo.UpdateAsync(dailyMenu);
    if (updateRepoResult.IsFailure)
    {
      _logger.LogWarning("Failed to update DailyMenu with ID {Id} in database: {Message}", command.Id, updateRepoResult.Error!.Message);
      return Result.Failure<UpdateDailyMenuResponse>(updateRepoResult.Error!);
    }

    _logger.LogInformation("Successfully updated DailyMenu with ID {Id}", command.Id);

    var response = new UpdateDailyMenuResponse(dailyMenu.Id, dailyMenu.MenuDate, dailyMenu.MenuItemIds);
    return Result.Success(response);
  }
}
