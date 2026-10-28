using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.DailyMenus;
using dotnet_campus_canteen.Features.Common;

namespace dotnet_campus_canteen.Features.DailyMenus.DeleteDailyMenu;

public class DeleteDailyMenuHandler : ICommandHandler<DeleteDailyMenuCommand>
{
  private readonly IDailyMenuRepository _repo;
  private readonly ILogger<DeleteDailyMenuHandler> _logger;

  public DeleteDailyMenuHandler(IDailyMenuRepository repo, ILogger<DeleteDailyMenuHandler> logger)
  {
    _repo = repo;
    _logger = logger;
  }

  public async Task<Result> HandleAsync(DeleteDailyMenuCommand command)
  {
    _logger.LogInformation("Deleting DailyMenu with ID {Id}", command.Id);
    var deleteResult = await _repo.DeleteAsync(command.Id);
    if (deleteResult.IsFailure)
    {
      _logger.LogWarning("DailyMenu with ID {Id} not found: {Message}", command.Id, deleteResult.Error!.Message);
      return deleteResult;
    }

    _logger.LogInformation("Successfully deleted DailyMenu with ID {Id}", command.Id);
    return Result.Success();
  }
}
