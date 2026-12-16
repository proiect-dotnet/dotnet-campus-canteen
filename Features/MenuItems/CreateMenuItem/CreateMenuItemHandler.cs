using dotnet_campus_canteen.Domain.Common;
using dotnet_campus_canteen.Domain.MenuItems;
using dotnet_campus_canteen.Features.Common;

namespace dotnet_campus_canteen.Features.MenuItems.CreateMenuItem;

public class CreateMenuItemHandler : ICommandHandler<CreateMenuItemCommand, CreateMenuItemResponse>
{
  private readonly IMenuItemRepository _repo;
  private readonly ILogger<CreateMenuItemHandler> _logger;

  public CreateMenuItemHandler(IMenuItemRepository repo, ILogger<CreateMenuItemHandler> logger)
  {
    _repo = repo;
    _logger = logger;
  }

  public async Task<Result<CreateMenuItemResponse>> HandleAsync(CreateMenuItemCommand command)
  {
    // RON is the canteen's canonical default currency; use it when the caller omits one.
    var currency = command.Currency ?? Currency.RON;
    _logger.LogInformation("Creating new MenuItem with Name: {ItemName} and Price: {Price} {Currency}", command.Name, command.Price, currency);
    var newId = Guid.NewGuid();
    var price = new Price(command.Price, currency);
    var ingredients = command.Ingredients;
    if ((ingredients is null || ingredients.Count == 0) && command.IngredientCounts is not null)
    {
      ingredients = MenuItem.ExpandIngredientCounts(command.IngredientCounts);
    }
    var menuItemResult = MenuItem.Create(
      newId,
      price,
      command.Name,
      command.ImgUrl,
      command.Description,
      ingredients,
      command.ExplicitAllergens,
      command.CustomAllergens,
      command.DietaryTags);
    if (menuItemResult.IsFailure)
    {
      _logger.LogWarning("Failed to create MenuItem with Name {name} due to validation error: {Message}", command.Name, menuItemResult.Error!.Message);
      return Result.Failure<CreateMenuItemResponse>(menuItemResult.Error!);
    }

    var menuItem = menuItemResult.Value;
    var addResult = await _repo.AddAsync(menuItem);
    if (addResult.IsFailure)
    {
      _logger.LogWarning("Failed to create MenuItem with Name {Name}: {Message}", command.Name, addResult.Error!.Message);
      return Result.Failure<CreateMenuItemResponse>(addResult.Error!);
    }

    _logger.LogInformation("Successfully created MenuItem with ID {Id} and Name {Name}", menuItem.Id, menuItem.Name);
    var response = new CreateMenuItemResponse(newId);
    return Result.Success(response);
  }
}
