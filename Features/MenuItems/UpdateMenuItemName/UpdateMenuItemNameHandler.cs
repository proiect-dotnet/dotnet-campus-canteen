using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.MenuItems;
using dotnet_campus_canteen.Features.Common;

namespace dotnet_campus_canteen.Features.MenuItems.UpdateMenuItemName;

public class UpdateMenuItemNameHandler : ICommandHandler<UpdateMenuItemNameCommand, UpdateMenuItemNameResponse>
{
  private readonly IMenuItemRepository _repo;
  private readonly ILogger<UpdateMenuItemNameHandler> _logger;

  public UpdateMenuItemNameHandler(IMenuItemRepository repo, ILogger<UpdateMenuItemNameHandler> logger)
  {
    _repo = repo;
    _logger = logger;
  }

  public async Task<Result<UpdateMenuItemNameResponse>> HandleAsync(UpdateMenuItemNameCommand command)
  {
    _logger.LogInformation("Updating Name for MenuItem with ID {Id}", command.Id);
    var item = await _repo.GetByIdAsync(command.Id);
    if (item is null)
    {
      var error = new Error("MenuItemNotFound", $"MenuItem with ID {command.Id} was not found");
      _logger.LogWarning("MenuItem with ID {Id} not found: {Message}", command.Id, error.Message);
      return Result.Failure<UpdateMenuItemNameResponse>(error);
    }

    var result = item.SetName(command.Name);
    if (result.IsFailure)
    {
      _logger.LogWarning("Failed to update Name for MenuItem with ID {Id} due to validation error: {Message}", command.Id, result.Error!.Message);
      return Result.Failure<UpdateMenuItemNameResponse>(result.Error!);
    }

    var updateRepoResult = await _repo.UpdateAsync(item);
    if (updateRepoResult.IsFailure)
    {
      _logger.LogWarning("Failed to update Name for MenuItem with ID {Id} in database: {Message}", command.Id, updateRepoResult.Error!.Message);
      return Result.Failure<UpdateMenuItemNameResponse>(updateRepoResult.Error!);
    }

    _logger.LogInformation("Successfully updated Name for MenuItem with ID {Id}", command.Id);
    return Result.Success(new UpdateMenuItemNameResponse(item.Id, item.Name));
  }
}
