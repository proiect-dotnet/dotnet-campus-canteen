using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.MenuItems;
using dotnet_campus_canteen.Features.Common;

namespace dotnet_campus_canteen.Features.MenuItems.UpdateMenuItemImgUrl;

public class UpdateMenuItemImgUrlHandler : ICommandHandler<UpdateMenuItemImgUrlCommand, UpdateMenuItemImgUrlResponse>
{
  private readonly IMenuItemRepository _repo;
  private readonly ILogger<UpdateMenuItemImgUrlHandler> _logger;

  public UpdateMenuItemImgUrlHandler(IMenuItemRepository repo, ILogger<UpdateMenuItemImgUrlHandler> logger)
  {
    _repo = repo;
    _logger = logger;
  }

  public async Task<Result<UpdateMenuItemImgUrlResponse>> HandleAsync(UpdateMenuItemImgUrlCommand command)
  {
    _logger.LogInformation("Updating ImgUrl for MenuItem with ID {Id}", command.Id);
    var item = await _repo.GetByIdAsync(command.Id);
    if (item is null)
    {
      var error = new Error("MenuItemNotFound", $"MenuItem with ID {command.Id} was not found");
      _logger.LogWarning("MenuItem with ID {Id} not found: {Message}", command.Id, error.Message);
      return Result.Failure<UpdateMenuItemImgUrlResponse>(error);
    }

    var result = item.SetImgUrl(command.ImgUrl);
    if (result.IsFailure)
    {
      _logger.LogWarning("Failed to update ImgUrl for MenuItem with ID {Id} due to validation error: {Message}", command.Id, result.Error!.Message);
      return Result.Failure<UpdateMenuItemImgUrlResponse>(result.Error!);
    }

    var updateRepoResult = await _repo.UpdateAsync(item);
    if (updateRepoResult.IsFailure)
    {
      _logger.LogWarning("Failed to update ImgUrl for MenuItem with ID {Id} in database: {Message}", command.Id, updateRepoResult.Error!.Message);
      return Result.Failure<UpdateMenuItemImgUrlResponse>(updateRepoResult.Error!);
    }

    _logger.LogInformation("Successfully updated ImgUrl for MenuItem with ID {Id}", command.Id);
    return Result.Success(new UpdateMenuItemImgUrlResponse(item.Id, item.ImgUrl));
  }
}
