using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.MenuItems;
using dotnet_campus_canteen.Features.Common;

namespace dotnet_campus_canteen.Features.MenuItems.UpdateMenuItemPrice;

public class UpdateMenuItemPriceHandler : ICommandHandler<UpdateMenuItemPriceCommand, UpdateMenuItemPriceResponse>
{
  private readonly IMenuItemRepository _repo;
  private readonly ILogger<UpdateMenuItemPriceHandler> _logger;

  public UpdateMenuItemPriceHandler(IMenuItemRepository repo, ILogger<UpdateMenuItemPriceHandler> logger)
  {
    _repo = repo;
    _logger = logger;
  }

  public async Task<Result<UpdateMenuItemPriceResponse>> HandleAsync(UpdateMenuItemPriceCommand command)
  {
    _logger.LogInformation("Updating Price for MenuItem with ID {Id}", command.Id);
    var item = await _repo.GetByIdAsync(command.Id);
    if (item is null)
    {
      var notFoundError = new Error("MenuItemNotFound", $"MenuItem with ID {command.Id} was not found");
      _logger.LogWarning("MenuItem with ID {Id} not found: {Message}", command.Id, notFoundError.Message);
      return Result.Failure<UpdateMenuItemPriceResponse>(notFoundError);
    }

    var price = new Price(command.Price, command.Currency);
    var result = item.SetPrice(price);
    if (result.IsFailure)
    {
      _logger.LogWarning("Failed to update Price for MenuItem with ID {Id} due to validation error: {Message}", command.Id, result.Error!.Message);
      return Result.Failure<UpdateMenuItemPriceResponse>(result.Error!);
    }

    var updateRepoResult = await _repo.UpdateAsync(item);
    if (updateRepoResult.IsFailure)
    {
      _logger.LogWarning("Failed to update Price for MenuItem with ID {Id} in database: {Message}", command.Id, updateRepoResult.Error!.Message);
      return Result.Failure<UpdateMenuItemPriceResponse>(updateRepoResult.Error!);
    }

    _logger.LogInformation("Successfully updated Price for MenuItem with ID {Id}", command.Id);
    var response = new UpdateMenuItemPriceResponse(item.Id, item.Price.Value, item.Price.Currency);
    return Result.Success(response);
  }
}
