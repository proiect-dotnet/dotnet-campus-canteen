using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.MenuItems;
using dotnet_campus_canteen.Features.Common;

namespace dotnet_campus_canteen.Features.MenuItems.UpdateMenuItem;

public class UpdateMenuItemHandler : ICommandHandler<UpdateMenuItemCommand, UpdateMenuItemResponse>
{
  private readonly IMenuItemRepository _repo;
  private readonly ILogger<UpdateMenuItemHandler> _logger;

  public UpdateMenuItemHandler(IMenuItemRepository repo, ILogger<UpdateMenuItemHandler> logger)
  {
    _repo = repo;
    _logger = logger;
  }

  public async Task<Result<UpdateMenuItemResponse>> HandleAsync(UpdateMenuItemCommand command)
  {
    _logger.LogInformation("Updating MenuItem with ID {Id}", command.Id);
    var item = await _repo.GetByIdAsync(command.Id);
    if (item is null)
    {
      var notFoundError = new Error("MenuItemNotFound", $"MenuItem with ID {command.Id} was not found");
      _logger.LogWarning("MenuItem with ID {Id} not found: {Message}", command.Id, notFoundError.Message);
      return Result.Failure<UpdateMenuItemResponse>(notFoundError);
    }

    if (command.Currency.HasValue && !Enum.IsDefined(command.Currency.Value))
    {
      var currencyError = new Error("InvalidCurrency", "Invalid currency value.");
      _logger.LogWarning("Failed to update MenuItem with ID {Id} due to validation error: {Message}", command.Id, currencyError.Message);
      return Result.Failure<UpdateMenuItemResponse>(currencyError);
    }

    var currency = command.Currency ?? item.Price.Currency;
    var price = new Price(command.Price, currency);

    var ingredients = command.Ingredients;
    if ((ingredients is null || ingredients.Count == 0) && command.IngredientCounts is not null)
    {
      ingredients = MenuItem.ExpandIngredientCounts(command.IngredientCounts);
    }

    var updateResult = item.UpdateDetails(
      command.Name,
      price,
      command.Description,
      command.ImgUrl,
      ingredients,
      command.ExplicitAllergens,
      command.CustomAllergens,
      command.DietaryTags);
    if (updateResult.IsFailure)
    {
      _logger.LogWarning("Failed to update MenuItem with ID {Id} due to validation error: {Message}", command.Id, updateResult.Error!.Message);
      return Result.Failure<UpdateMenuItemResponse>(updateResult.Error!);
    }

    var updateRepoResult = await _repo.UpdateAsync(item);
    if (updateRepoResult.IsFailure)
    {
      _logger.LogWarning("Failed to update MenuItem with ID {Id} in database: {Message}", command.Id, updateRepoResult.Error!.Message);
      return Result.Failure<UpdateMenuItemResponse>(updateRepoResult.Error!);
    }

    _logger.LogInformation("Successfully updated MenuItem with ID {Id}", command.Id);

    var response = new UpdateMenuItemResponse(
        item.Id,
        item.Price.Value,
        item.Price.Currency,
        item.Name,
        item.ImgUrl,
        item.Description,
        item.Ingredients,
        item.IngredientCounts,
        item.ExplicitAllergens,
        item.CustomAllergens,
        item.DietaryTags);

    return Result.Success(response);
  }
}
